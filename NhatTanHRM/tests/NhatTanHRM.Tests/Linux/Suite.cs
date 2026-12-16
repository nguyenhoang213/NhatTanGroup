using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.ISUP.Worker;
using NhatTanHRM.Services;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace NhatTanHRM.Tests.Linux;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("Run these checks on Linux.");
if (args.Length == 2 && args[0].StartsWith("--service-probe-", StringComparison.Ordinal))
{
    await LinuxServiceChecks.RunMode(args[0], Path.GetFullPath(args[1]));
    return;
}
if(args.Length==2&&args[0]=="--biometric-lease-child")
{
    try{using var lease=BiometricWorkerLease.Acquire(new(){LinuxDeviceTrial=true,LinuxBiometricTrial=true,AlarmSpoolDirectory=args[1]});Environment.ExitCode=0;}
    catch(InvalidOperationException){Environment.ExitCode=2;}
    return;
}
var count = 0;
void Check(bool passed, string name)
{
    if (!passed) throw new Exception(name);
    Console.WriteLine("PASS " + name);
    count++;
}
LinuxServiceChecks.CheckProductionOptions(Check);
try
{
    IsupSecretProtection.AddSharedKeyRing(new ServiceCollection());
    throw new Exception("Missing Linux configuration was accepted.");
}
catch (InvalidOperationException) { Check(true, "Linux requires explicit key protection configuration"); }
var root = Path.Combine(Path.GetTempPath(), "hrm-linux-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
using var rsa = RSA.Create(2048);
var request = new CertificateRequest("CN=HRM isolated compatibility check", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddDays(1));
var certificatePath = Path.Combine(root, "protection.pfx");
var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
File.WriteAllBytes(certificatePath, certificate.Export(X509ContentType.Pfx, password));
File.SetUnixFileMode(certificatePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
IConfiguration Config(string directory) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Isup:KeyProtection:Directory"] = directory,
    ["Isup:KeyProtection:CertificatePath"] = certificatePath,
    ["Isup:KeyProtection:CertificatePassword"] = password
}).Build();
try
{
    IsupSecretProtection.AddSharedKeyRing(new ServiceCollection(), Config("relative-keys"));
    throw new Exception("Relative key path was accepted.");
}
catch (InvalidOperationException) { Check(true, "Relative Linux key directory is rejected"); }
var keyPath = Path.Combine(root, "keys");
ServiceProvider Provider()
{
    var services = new ServiceCollection();
    services.AddLogging();
    IsupSecretProtection.AddSharedKeyRing(services, Config(keyPath));
    return services.BuildServiceProvider();
}
string ciphertext;
using (var provider = Provider())
{
    var protector = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(IsupSecretProtection.Purpose);
    ciphertext = protector.Protect("isolated-test-value");
    Check(protector.Unprotect(ciphertext) == "isolated-test-value", "Certificate protected key ring roundtrip");
}
using (var provider = Provider())
{
    var protector = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(IsupSecretProtection.Purpose);
    Check(protector.Unprotect(ciphertext) == "isolated-test-value", "Second service provider reads the persisted key ring");
    try
    {
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("wrong-purpose").Unprotect(ciphertext);
        throw new Exception("Wrong protection purpose was accepted.");
    }
    catch (CryptographicException) { Check(true, "Purpose isolation is preserved"); }
}
var keys = Directory.GetFiles(keyPath, "key-*.xml");
Check(keys.Length > 0 && keys.All(file => File.ReadAllText(file).Contains("encryptedSecret")), "Persisted master keys are encrypted at rest");
Check(File.GetUnixFileMode(keyPath) == (UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute),
    "Key directory permissions are owner only");
var sdkPath = Environment.GetEnvironmentVariable("Isup__SdkPath") ?? throw new Exception("Missing SDK path");
try
{
    NativeSdkLoader.LoadCms(sdkPath);
    throw new Exception("Linux native loading without trial opt-in was accepted.");
}
catch (PlatformNotSupportedException) { Check(true, "Native SDK still requires explicit Linux trial opt-in"); }
foreach (var module in new[] { "CMS", "Alarm" })
{
    var library = module == "CMS" ? NativeSdkLoader.LoadCms(sdkPath, true) : NativeSdkLoader.LoadAlarm(sdkPath, true);
    try
    {
        var symbol = module == "CMS" ? "NET_ECMS_Init" : "NET_EALARM_Init";
        Check(NativeLibrary.TryGetExport(library, symbol, out _), "C# native loader resolves Linux " + module);
    }
    finally { NativeLibrary.Free(library); }
}
Console.WriteLine($"PASS {count} Linux compatibility checks; no SQL connection or device session.");
if (Environment.GetEnvironmentVariable("ISUP_LINUX_ABI_PROBE") is { Length: > 0 } abiProbe)
    NativeAbiChecks.Run(abiProbe, Check);
await LinuxDeviceTrialChecks.RunAsync(Check);
await LinuxBiometricChecks.RunAsync(root,Provider,Check);
Console.WriteLine($"PASS {count} Linux checks including native ABI/callbacks when configured.");

    }
}

