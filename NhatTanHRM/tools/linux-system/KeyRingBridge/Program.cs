using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NhatTanHRM.Services;

// Pipe-only key-ring portability using ASP.NET Core's existing key descriptor,
// repository and platform XML encryptor. No database access or biometric export.
if(args.Length!=1||args[0] is not ("export" or "import")||!Console.IsOutputRedirected)
    throw new InvalidOperationException("Use the private pipe orchestrator.");
var config=new ConfigurationBuilder().AddEnvironmentVariables().Build();
var services=new ServiceCollection();services.AddLogging();IsupSecretProtection.AddSharedKeyRing(services,config);
using var provider=services.BuildServiceProvider();
var manager=provider.GetRequiredService<IKeyManager>();
var existing=manager.GetAllKeys().ToDictionary(x=>x.KeyId);
if(existing.Count==0)throw new InvalidOperationException("Existing key ring is required; do not generate a replacement.");
var protector=provider.GetRequiredService<IDataProtectionProvider>().CreateProtector("LinuxWindowsKeyCompatibility.v1");
if(args[0]=="export")
{
    var rows=existing.Values.Where(x=>!x.IsRevoked).Select(key=>
    {
        var descriptor=key.Descriptor.ExportToXml();
        return new XElement("key",new XAttribute("id",key.KeyId),new XAttribute("version",1),
            new XElement("creationDate",key.CreationDate.ToString("O")),new XElement("activationDate",key.ActivationDate.ToString("O")),
            new XElement("expirationDate",key.ExpirationDate.ToString("O")),
            new XElement("descriptor",new XAttribute("deserializerType",descriptor.DeserializerType.AssemblyQualifiedName!),descriptor.SerializedDescriptorElement)).ToString(SaveOptions.DisableFormatting);
    }).ToArray();
    Console.Write(JsonSerializer.Serialize(new Transfer(rows,protector.Protect("shared-key-check"))));
    return;
}
var transfer=JsonSerializer.Deserialize<Transfer>(await Console.In.ReadToEndAsync())??throw new InvalidOperationException("Missing key transfer.");
var options=provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
var repository=options.XmlRepository??throw new InvalidOperationException("Explicit existing key repository required.");
var encryptor=options.XmlEncryptor??throw new InvalidOperationException("Platform key encryption is required.");
var added=0;
foreach(var row in transfer.Keys)
{
    var key=XElement.Parse(row,LoadOptions.PreserveWhitespace);
    if(key.Name!="key"||!Guid.TryParse((string?)key.Attribute("id"),out var id))throw new InvalidOperationException("Invalid key descriptor.");
    if(existing.ContainsKey(id))continue;
    var secrets=key.Descendants().Where(x=>x.Attributes().Any(a=>a.Name.LocalName=="requiresEncryption"&&a.Value=="true")).ToArray();
    if(secrets.Length!=1)throw new InvalidOperationException("Expected one ASP.NET Core master-key descriptor.");
    foreach(var secret in secrets)
    {
        var encrypted=encryptor.Encrypt(new XElement(secret));
        secret.ReplaceWith(new XElement(XNamespace.Get("http://schemas.asp.net/2015/03/dataProtection")+"encryptedSecret",new XAttribute("decryptorType",encrypted.DecryptorType.AssemblyQualifiedName!),encrypted.EncryptedElement));
    }
    repository.StoreElement(key,"key-"+id.ToString("D"));
    added++;
}
if(protector.Unprotect(transfer.Probe)!="shared-key-check")throw new InvalidOperationException("Cross-platform protection check failed.");
Console.Write(JsonSerializer.Serialize(new{Imported=added,Verified=true}));
internal sealed record Transfer(string[] Keys,string Probe);
