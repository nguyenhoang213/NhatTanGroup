using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Services;
using System.Text.Json;

// Pipe-only, selected-device read. Never starts the Web/Worker or changes HRM_DB/key ciphertext.
var verifyLinux=args.FirstOrDefault()=="--verify-linux";
var verifyTemplates=args.FirstOrDefault()=="--verify-template-keys";
if (verifyLinux) args=args.Skip(1).ToArray();
if ((!verifyTemplates&&(verifyLinux ? !OperatingSystem.IsLinux() : !OperatingSystem.IsWindows())) || !Console.IsOutputRedirected || args.Length is < 1 or > 16)
    throw new InvalidOperationException("Run on Windows through the private selected-device transfer tool.");
var configuration=new ConfigurationBuilder().AddEnvironmentVariables().Build();
var services = new ServiceCollection(); services.AddLogging(); IsupSecretProtection.AddSharedKeyRing(services,configuration);
using var provider = services.BuildServiceProvider();
var protector = provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(IsupSecretProtection.Purpose);
var keys = new Dictionary<string, string>(); var sources = new Dictionary<string, string>();
var missing = new List<string>(); var errors = new Dictionary<string, string>();
await using var connection = new SqlConnection(OperatingSystem.IsLinux() ? configuration.GetConnectionString("DefaultConnection") : "Server=localhost;Database=HRM_DB;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Application Name=HRM Selected Linux Device Key Transfer");
await connection.OpenAsync();
if(verifyTemplates)
{
    await using var command=connection.CreateCommand();command.CommandText="SELECT EmployeeId,FingerSlot,EncryptedTemplate FROM dbo.EmployeeBiometricTemplates WHERE IsDeleted=0";
    await using var reader=await command.ExecuteReaderAsync();var total=0;var readable=0;
    var templateProtector=new NhatTanHRM.Services.Biometrics.BiometricTemplateProtector(provider.GetRequiredService<IDataProtectionProvider>());
    while(await reader.ReadAsync())
    {
        total++;
        try{var bytes=templateProtector.Unprotect(reader.GetInt32(0),reader.GetInt32(1),(byte[])reader.GetValue(2));System.Security.Cryptography.CryptographicOperations.ZeroMemory(bytes);readable++;}
        catch(System.Security.Cryptography.CryptographicException){}
    }
    Console.Write(JsonSerializer.Serialize(new{Total=total,Readable=readable,Failed=total-readable}));Environment.ExitCode=total==readable?0:2;return;
}
foreach (var id in args.Distinct(StringComparer.Ordinal))
{
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT IsupKeyCiphertext FROM dbo.AttendanceDevices WHERE IsupDeviceId=@id AND IsActive=1";
    command.Parameters.AddWithValue("@id", id);
    var value = await command.ExecuteScalarAsync();
    if (value is not string ciphertext || string.IsNullOrWhiteSpace(ciphertext)) { missing.Add(id); continue; }
    try { var key=protector.Unprotect(ciphertext); if(!verifyLinux) { keys[id] = key; sources[id] = ciphertext; } }
    catch (System.Security.Cryptography.CryptographicException) { errors[id] = "Existing key cannot be decrypted by the current Windows account."; }
}
Console.Write(JsonSerializer.Serialize(new { Devices = keys, Sources = sources, Missing = missing, Errors = errors }));
