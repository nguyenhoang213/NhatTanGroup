using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AdministrativeAddress;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "NhatTanHRM.slnx"))) root = Directory.GetParent(root)?.FullName ?? throw new Exception("Repository missing");
var directory = Path.Combine(root, "src", "NhatTanHRM.Web", "Data", "AdministrativeAddress");
var memoryBefore = GC.GetTotalMemory(true);
using var process = Process.GetCurrentProcess();
var workingSetBefore = process.WorkingSet64;
var service = new AdministrativeAddressService(directory, NullLogger<AdministrativeAddressService>.Instance);
var retainedBytes = GC.GetTotalMemory(true) - memoryBefore;
process.Refresh(); var workingSetDelta = process.WorkingSet64 - workingSetBefore;
int checks = 0;
void Check(bool condition, string description) { if (!condition) throw new Exception(description); checks++; }
Check(service.NewCatalogAvailable && service.ConversionAvailable, "Both catalogs must load");
Check(service.Provinces.Count == 34 && service.OldProvinces.Count == 63 && service.Metadata!.Counts["old-districts"] == 696, "Verified totals");
Check(service.Ward("00004")?.ProvinceCode == "01" && service.ValidOld("01", "001", "00004"), "Leading zeros and old hierarchy");
Check(!service.ValidOld("04", "001", "00004") && !service.ValidNew("04", "00004"), "Reject invalid parent");
Check(service.District("471")?.ProvinceCode == "45", "Con Co's old province is Quang Tri 45, not the reused new province code 44");
Check(AdministrativeAddressService.Search(service.Provinces, "ha noi").Single().Code == "01", "Accentless search");
Check(AdministrativeAddressService.Search(service.Provinces, "Hà Nội").Single().Code == "01", "Accented search");
foreach (var pair in new[] { ("00553", "Xã Cổ Bi"), ("01615", "Xã Hồng Quang"), ("02485", "Xã Công Đa") })
{
    var old = service.Ward(pair.Item1, true)!;
    var result = service.Convert(old.ProvinceCode, old.DistrictCode, old.Code);
    Check(old.FullName == pair.Item2 && !result.CanAutoFill && result.Candidates.All(x => x.Mapping.MappingType == AddressMappingType.Incomplete),
        "Disputed source name never silently replaces canonical name or enables automatic mapping: " + pair.Item1);
}
foreach (var code in new[] { "01651", "02482" })
{
    var old = service.Ward(code, true)!;
    Check(service.Convert(old.ProvinceCode, old.DistrictCode, code) is { Status: "Missing", CanAutoFill: false }, "Verified old catalogue entry without a safe mapping requires manual choice: " + code);
}
var mappings = JsonSerializer.Deserialize<AddressMapping[]>(File.ReadAllText(Path.Combine(directory, "address-mapping.json")),
    new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } })!;
foreach (var group in mappings.GroupBy(x => x.OldWardCode))
{
    var edge = group.First(); var result = service.Convert(edge.OldProvinceCode, edge.OldDistrictCode, edge.OldWardCode);
    Check(result.Candidates.Count == group.Count(), "Never discard candidates: " + edge.OldWardCode);
    var safe = group.Count() == 1 && edge.MappingType is AddressMappingType.Unchanged or AddressMappingType.Renamed or AddressMappingType.FullMerger;
    Check(result.CanAutoFill == safe, "Only unique complete mapping may auto-fill: " + edge.OldWardCode);
}
Check(service.Convert("01", "001", "99999").Status == "Invalid", "Invalid legacy code");
var persistence = new AdministrativeAddressPersistence(service);
const string detail = "  12/3, Đường giữ nguyên, tổ 7  ";
var state = new ModelStateDictionary();
var snapshotJson = persistence.Build("01", "00004", detail,
    new() { Mode = "old", OldProvinceCode = "01", OldDistrictCode = "001", OldWardCode = "00004", Confirmed = true }, state, "Address");
var snapshot = AdministrativeAddressSnapshot.Read(snapshotJson)!;
Check(state.IsValid && snapshot.AddressDetail == detail && snapshot.OriginalAddress?.AddressDetail == detail, "Preserve detail and original exactly");
Check(snapshot.ProvinceName == "Thành phố Hà Nội" && snapshot.OriginalAddress?.WardName == "Phường Trúc Bạch", "Persist names from backend");
state = new(); persistence.Build("01", "00004", detail, new() { Mode = "old", OldProvinceCode = "01", OldDistrictCode = "001", OldWardCode = "00004" }, state, "Address");
Check(!state.IsValid, "Old mode requires explicit confirmation");
state = new(); persistence.Build("04", "00004", detail, new(), state, "Address"); Check(!state.IsValid, "Server rejects arbitrary relationship");
state = new(); persistence.Build("01", "00004", new string('x', 256), new(), state, "Address"); Check(!state.IsValid, "Address limit enforced even in profile change proposals");
var timer = Stopwatch.StartNew();
for (var n = 0; n < 100000; n++) _ = service.Ward("00004");
timer.Stop();
var lookupMicroseconds = timer.Elapsed.TotalMicroseconds / 100000;
Parallel.For(0, 10000, n => { if (!service.ValidNew("01", "00004")) throw new Exception("Concurrent lookup"); });
Check(true, "Concurrent lookups");
// Missing/broken conversion files do not disable the independent current catalog or crash the app.
var temp = Path.Combine(root, "artifacts", "administrative-address", "failure-fixtures", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
foreach (var file in Directory.GetFiles(directory, "*.json")) File.Copy(file, Path.Combine(temp, Path.GetFileName(file)));
File.WriteAllText(Path.Combine(temp, "address-mapping.json"), "invalid json");
var bad = new AdministrativeAddressService(temp, NullLogger<AdministrativeAddressService>.Instance);
Check(bad.NewCatalogAvailable && !bad.ConversionAvailable && bad.Convert("01", "001", "00004").Status == "Unavailable", "Graceful mapping error");
File.WriteAllText(Path.Combine(temp, "new-wards.json"), "[]");
bad = new(temp, NullLogger<AdministrativeAddressService>.Instance);
Check(!bad.NewCatalogAvailable && snapshot.FullAddress.Contains("Hà Nội"), "Bad new data does not affect stored snapshot display");
state = new(); new AdministrativeAddressPersistence(bad).Build("01", "00004", "changed", new(), state, "Address");
Check(!state.IsValid, "Bad new data blocks unverified saves");
state = new(); var preserved = new AdministrativeAddressPersistence(bad).Build("01", "00004", detail, new(), state, "Address", snapshotJson);
Check(state.IsValid && preserved == snapshotJson, "Unchanged saved snapshot works without catalogs");
void Restore()
{
    foreach (var file in Directory.GetFiles(directory, "*.json")) File.Copy(file, Path.Combine(temp, Path.GetFileName(file)), true);
}
Restore();
var cached = new AdministrativeAddressService(temp, NullLogger<AdministrativeAddressService>.Instance);
File.WriteAllText(Path.Combine(temp, "new-wards.json"), "invalid after startup");
Check(cached.ValidNew("01", "00004") && cached.Convert("01", "001", "00004").CanAutoFill, "No file reread during lookup/conversion");
Restore();
File.Delete(Path.Combine(temp, "old-districts.json"));
bad = new(temp, NullLogger<AdministrativeAddressService>.Instance);
Check(bad.NewCatalogAvailable && !bad.ConversionAvailable, "Missing legacy file disables conversion only");
Restore();
var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
var tampered = mappings.ToArray(); tampered[0] = tampered[0] with { NewWardCode = "99999" };
File.WriteAllText(Path.Combine(temp, "address-mapping.json"), JsonSerializer.Serialize(tampered, options));
bad = new(temp, NullLogger<AdministrativeAddressService>.Instance);
Check(bad.NewCatalogAvailable && !bad.ConversionAvailable, "Unknown mapping target disables conversion only");
Restore();
var nodes = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(temp, "new-wards.json")))!.AsArray();
nodes[1] = nodes[0]!.DeepClone();
File.WriteAllText(Path.Combine(temp, "new-wards.json"), nodes.ToJsonString());
bad = new(temp, NullLogger<AdministrativeAddressService>.Instance);
Check(!bad.NewCatalogAvailable, "Duplicate administrative code rejected");
Restore();
var metadata = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(temp, "metadata.json")))!;
metadata["version"] = "";
File.WriteAllText(Path.Combine(temp, "metadata.json"), metadata.ToJsonString());
bad = new(temp, NullLogger<AdministrativeAddressService>.Instance);
Check(!bad.NewCatalogAvailable, "Missing version rejected");
Restore();
var removed = mappings.Where(x => x.OldWardCode != "00004").ToArray();
File.WriteAllText(Path.Combine(temp, "address-mapping.json"), JsonSerializer.Serialize(removed, options));
metadata = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(temp, "metadata.json")))!;
metadata["counts"]!["address-mapping"] = removed.Length;
File.WriteAllText(Path.Combine(temp, "metadata.json"), metadata.ToJsonString());
bad = new(temp, NullLogger<AdministrativeAddressService>.Instance);
Check(bad.ConversionAvailable && bad.Convert("01", "001", "00004") is { Status: "Missing", CanAutoFill: false }, "Missing edge never guesses; manual new address remains available");
checks += VillageChecks.Run(root);
var report = new { Checks = checks, service.Version, service.InitializationMilliseconds, service.InitializationAllocatedBytes, RetainedManagedBytes = retainedBytes, WorkingSetDeltaIncludingJitBytes = workingSetDelta,
    LookupMicroseconds = lookupMicroseconds, ConcurrentRequests = 10000, Note = "Offline catalogs; no SQL queries, network or employee data." };
var json = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
File.WriteAllText(Path.Combine(root, "artifacts", "administrative-address", "service-tests.json"), json);
Console.WriteLine(json);
if (args.Contains("--sql-inventory") || args.Contains("--migrate-isolated")) await SqlMigrationChecks.Run(root);
if (args.Contains("--http-tests") || args.Contains("--serve-address")) await HttpAddressChecks.Run(root, args.Contains("--serve-address"));

    }
}

