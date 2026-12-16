using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NhatTanHRM.Services;

if(args.Length is <2 or >3||args[0] is not ("export" or "verify")||args.Length==3&&args[0]!="export")throw new ArgumentException("export <new-private-directory> [existing-Windows-key-directory] | verify <probe-file>");
var config=new ConfigurationBuilder().AddEnvironmentVariables().Build();
var services=new ServiceCollection();services.AddLogging();
var sourceDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NhatTanHRM","IsupKeys");
if(args.Length==3)
{
    if(!OperatingSystem.IsWindows()||!Directory.Exists(args[2]))throw new ArgumentException("An existing Windows DPAPI key directory is required.");
    sourceDirectory=Path.GetFullPath(args[2]);
    services.AddDataProtection().SetApplicationName("QuanLyNhanSu.ISUP").PersistKeysToFileSystem(new DirectoryInfo(sourceDirectory)).ProtectKeysWithDpapi();
}
else IsupSecretProtection.AddSharedKeyRing(services,config);
services.AddDataProtection().DisableAutomaticKeyGeneration();
using var source=services.BuildServiceProvider();
const string purpose="NhatTanHRM.PortableKeyTransfer.v1";
if(args[0]=="verify")
{
    if(source.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Unprotect(File.ReadAllText(args[1]))!="existing-master-keys")
        throw new CryptographicException("Imported keys do not match the source.");
    Console.WriteLine("Existing master keys verified; no database or device operation performed.");return;
}
if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Export must run under the Windows account that can decrypt the original DPAPI keys.");
var target=Path.GetFullPath(args[1]);
if(Directory.Exists(target))throw new IOException("Export target must be a new private directory.");
var keys=source.GetRequiredService<IKeyManager>().GetAllKeys();
if(keys.Count==0)throw new CryptographicException("Existing source key ring is empty. Refusing to generate replacement master keys.");
var password=Environment.GetEnvironmentVariable("HRM_TRANSFER_PFX_PASSWORD");
if(string.IsNullOrEmpty(password)||password.Length<16)throw new ArgumentException("Set a private transfer certificate password of at least 16 characters through the export wrapper.");
using var rsa=RSA.Create(3072);
var request=new CertificateRequest("CN=NhatTanHRM Data Protection",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
using var certificate=request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(10));
Directory.CreateDirectory(Path.Combine(target,"keys"));
File.WriteAllBytes(Path.Combine(target,"key-protection.pfx"),certificate.Export(X509ContentType.Pfx,password));
var destinationServices=new ServiceCollection();destinationServices.AddLogging();
destinationServices.AddDataProtection().SetApplicationName("QuanLyNhanSu.ISUP")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(target,"keys"))).ProtectKeysWithCertificate(certificate);
using var destination=destinationServices.BuildServiceProvider();
var options=destination.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
foreach(var key in keys)
{
    var descriptor=key.Descriptor.ExportToXml();
    var xml=new XElement("key",new XAttribute("id",key.KeyId),new XAttribute("version",1),
        new XElement("creationDate",key.CreationDate.ToString("O")),new XElement("activationDate",key.ActivationDate.ToString("O")),new XElement("expirationDate",key.ExpirationDate.ToString("O")),
        new XElement("descriptor",new XAttribute("deserializerType",descriptor.DeserializerType.AssemblyQualifiedName!),descriptor.SerializedDescriptorElement));
    var secrets=xml.Descendants().Where(x=>x.Attributes().Any(a=>a.Name.LocalName=="requiresEncryption"&&a.Value=="true")).ToArray();
    if(secrets.Length!=1)throw new CryptographicException("Unexpected ASP.NET key descriptor.");
    var encrypted=options.XmlEncryptor!.Encrypt(new XElement(secrets[0]));
    secrets[0].ReplaceWith(new XElement(XNamespace.Get("http://schemas.asp.net/2015/03/dataProtection")+"encryptedSecret",
        new XAttribute("decryptorType",encrypted.DecryptorType.AssemblyQualifiedName!),encrypted.EncryptedElement));
    options.XmlRepository!.StoreElement(xml,"key-"+key.KeyId.ToString("D"));
}
foreach(var file in Directory.EnumerateFiles(sourceDirectory,"revocation-*.xml"))File.Copy(file,Path.Combine(target,"keys",Path.GetFileName(file)));
var probe=source.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Protect("existing-master-keys");
if(destination.GetRequiredService<IDataProtectionProvider>().CreateProtector(purpose).Unprotect(probe)!="existing-master-keys")throw new CryptographicException("Portable key check failed.");
File.WriteAllText(Path.Combine(target,"key-transfer-probe.txt"),probe);
Console.WriteLine($"Exported {keys.Count} existing keys, certificate-encrypted; IDs, dates and revocations preserved. Source unchanged.");
