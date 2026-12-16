using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NhatTanHRM.Data;
using NhatTanHRM.ISUP.Worker;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Tests.Linux;

// Rehearses the existing production classes under two real systemd processes.
// The database is EF InMemory; the only operation is already Completed, so no
// native biometric mutation can be dispatched. Native listeners bind loopback.
[System.Runtime.Versioning.SupportedOSPlatform("linux")]
internal static class LinuxServiceChecks
{
    private static readonly Guid OperationId = Guid.Parse("4014eb76-ce2b-4115-9ea1-0ca105381f29");
    private const string Actor = "linux-systemd-fixture";
    public static void CheckProductionOptions(Action<bool,string> check)
    {
        var config = new IsupOptions { LinuxProductionEnabled = true, SdkPath = "/opt/sdk", AlarmSpoolDirectory = "/var/lib/hrm/spool",
            ListenAddress = "0.0.0.0", AdvertisedAddress = "203.0.113.10", BiometricsEnabled = true };
        check(config.IsValidLinuxProduction(true,true), "Linux Production accepts explicit opt-in with fixed ports and absolute storage");
        check(!config.IsValidLinuxProduction(true,false) && !config.IsValidLinuxProduction(false,true), "Linux Production is rejected in Development or Windows");
        config.LinuxDeviceTrial = true;
        check(!config.IsValidLinuxProduction(true,true), "Production cannot reuse Development device trial"); config.LinuxDeviceTrial = false;
        config.LinuxBiometricTrial = true;
        check(!config.IsValidLinuxProduction(true,true), "Production cannot reuse biometric trial"); config.LinuxBiometricTrial = false;
        config.LinuxSdkTrial = true;
        check(!config.IsValidLinuxProduction(true,true), "Production cannot reuse SDK trial"); config.LinuxSdkTrial = false;
        config.AdvertisedAddress = "isup.nhattangroup.vn";
        check(!config.IsValidLinuxProduction(true,true), "Native callback address requires IPv4 rather than a DNS label"); config.AdvertisedAddress = "203.0.113.10";
        config.AlarmSpoolDirectory = "relative";
        check(!config.IsValidLinuxProduction(true,true), "Production rejects relative spool paths"); config.AlarmSpoolDirectory = "/var/lib/hrm/spool";
        config.CmsPort = 17660;
        check(!config.IsValidLinuxProduction(true,true), "Production uses CMS 7660 instead of trial port"); config.CmsPort = 7660;
        config.LinuxDeviceKeySources["fixture"] = "fixture";
        check(!config.IsValidLinuxProduction(true,true), "Production rejects copied Development key fallback"); config.LinuxDeviceKeySources.Clear();
        config.LinuxProductionEnabled = false;
        check(config.IsValidLinuxProduction(false,false), "Ordinary Windows/Development configuration is unaffected");
    }
    private static IConfiguration ProtectionConfiguration(string root) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
    {
        ["Isup:KeyProtection:Directory"] = Path.Combine(root,"keys"),
        ["Isup:KeyProtection:CertificatePath"] = Path.Combine(root,"probe.pfx"),
        ["Isup:KeyProtection:CertificatePassword"] = File.ReadAllText(Path.Combine(root,"password"))
    }).Build();
    public static async Task RunMode(string mode, string root)
    {
        if (mode == "--service-probe-prepare")
        {
            Directory.CreateDirectory(root);
            File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            // Synthetic one-day certificate; never overwrites any real key ring.
            if (File.Exists(Path.Combine(root,"probe.pfx"))) throw new InvalidOperationException("Use a new fixture root.");
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=HRM WSL isolated systemd probe",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1),DateTimeOffset.UtcNow.AddDays(1));
            var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            File.WriteAllText(Path.Combine(root,"password"),password);
            File.WriteAllBytes(Path.Combine(root,"probe.pfx"),certificate.Export(X509ContentType.Pfx,password));
            File.SetUnixFileMode(Path.Combine(root,"password"),UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.SetUnixFileMode(Path.Combine(root,"probe.pfx"),UnixFileMode.UserRead | UnixFileMode.UserWrite);
            return;
        }
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders(); builder.Logging.AddSimpleConsole();
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore",LogLevel.Warning);
        IsupSecretProtection.AddSharedKeyRing(builder.Services,ProtectionConfiguration(root));
        if (mode == "--service-probe-server")
        {
            if (Environment.UserName != "quanlynhansu" || !builder.Environment.IsProduction()) throw new InvalidOperationException("Probe must run as the non-root Production service user.");
            var config = new IsupOptions { LinuxProductionEnabled = true, BiometricsEnabled = true,
                SdkPath = Environment.GetEnvironmentVariable("Isup__SdkPath")!, AlarmSpoolDirectory = Path.Combine(root,"spool"),
                ListenAddress = "127.0.0.1", AdvertisedAddress = "203.0.113.10" };
            if (!config.IsValidLinuxProduction(true,true)) throw new InvalidOperationException("Invalid isolated Production probe options.");
            builder.Services.AddSingleton<IOptions<IsupOptions>>(Options.Create(config));
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddDbContext<ApplicationDbContext>(o=>o.UseInMemoryDatabase("systemd-probe"));
            builder.Services.AddSingleton<DeviceSessionManager>(); builder.Services.AddSingleton<IsupStateQueue>();
            builder.Services.AddSingleton<AttendanceAlarmQueue>(); builder.Services.AddSingleton<AttendanceAlarmSpool>();
            builder.Services.AddSingleton<IsupAlarmWorker>(); builder.Services.AddHostedService(s=>s.GetRequiredService<IsupAlarmWorker>());
            builder.Services.AddSingleton<CmsWorker>(); builder.Services.AddHostedService(s=>s.GetRequiredService<CmsWorker>());
            builder.Services.AddSingleton<BiometricDeviceTransport>();
            builder.Services.AddHostedService<BiometricCommandWorker>();
            using var host = builder.Build();
            using (var scope = host.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.BiometricOperations.Add(new BiometricOperation { Id = OperationId, ActorUserId = Actor, State = "Completed" });
                await db.SaveChangesAsync();
            }
            var spool = host.Services.GetRequiredService<AttendanceAlarmSpool>();
            spool.Append([new RawAttendanceAlarm(13,"fixture","{\"eventType\":\"OFFLINE_FIXTURE\"}",DateTimeOffset.UtcNow)]);
            if (spool.ReadPending().Count != 1) throw new Exception("Persistent spool roundtrip failed.");
            foreach (var item in spool.ReadPending()) spool.Remove(item.Path);
            var sample = new BiometricTemplateProtector(host.Services.GetRequiredService<IDataProtectionProvider>()).Protect(42,10,[1,2,3,4]);
            File.WriteAllBytes(Path.Combine(root,"sample"),sample);
            await host.RunAsync();
            return;
        }
        using var provider = builder.Services.BuildServiceProvider();
        var protection = provider.GetRequiredService<IDataProtectionProvider>();
        var client = new BiometricPipeClient(protection);
        if (mode == "--service-probe-denied")
        {
            var accepted = false;
            try { accepted = await client.Notify(OperationId,Actor,default); }
            catch (UnauthorizedAccessException) { }
            if (accepted) throw new Exception("Cross-user IPC was accepted.");
            Console.WriteLine("PASS: different Linux UID cannot authenticate the production named pipe"); return;
        }
        if (mode != "--service-probe-client" || Environment.UserName != "quanlynhansu") throw new InvalidOperationException("Unknown probe mode/user.");
        if (!await client.Notify(OperationId,Actor,default)) throw new Exception("Cross-process production IPC failed.");
        Console.WriteLine("PASS: two systemd processes use the existing CurrentUserOnly named pipe with encrypted nonce reply");
        if (await client.Notify(OperationId,"wrong-actor",default)) throw new Exception("Wrong actor accepted.");
        Console.WriteLine("PASS: production Worker rejects an operation with the wrong actor");
        var decoded = new BiometricTemplateProtector(protection).Unprotect(42,10,File.ReadAllBytes(Path.Combine(root,"sample")));
        if (!decoded.SequenceEqual(new byte[]{1,2,3,4})) throw new Exception("Shared service key ring failed.");
        Console.WriteLine("PASS: web-side process decrypts the sample from the Worker-side process using the shared certificate key ring");
        var sdk = Environment.GetEnvironmentVariable("Isup__SdkPath")!;
        try { File.WriteAllText(Path.Combine(sdk,"service-probe-write"),"fixture"); File.Delete(Path.Combine(sdk,"service-probe-write")); throw new Exception("Service user can modify native SDK."); }
        catch (UnauthorizedAccessException) { Console.WriteLine("PASS: native SDK is readable but not writable by the service user"); }
        Directory.CreateDirectory(Path.Combine(root,"attachments"));
        File.WriteAllText(Path.Combine(root,"attachments","probe"),"fixture");
        Console.WriteLine("PASS: persistent private attachments are writable by the non-root service user");
    }
}
