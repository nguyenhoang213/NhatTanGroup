using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AdministrativeAddress;

internal static class VillageChecks
{
    // Fictional fixtures stay under artifacts, never in runtime catalogs or business SQL.
    public static int Run(string root)
    {
        var directory = Path.Combine(root, "artifacts", "administrative-address", "village-fixtures", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        foreach (var file in Directory.GetFiles(Path.Combine(root, "src", "NhatTanHRM.Web", "Data", "AdministrativeAddress"), "*.json"))
            File.Copy(file, Path.Combine(directory, Path.GetFileName(file)));
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        void Write<T>(string file, T rows) => File.WriteAllText(Path.Combine(directory, file + ".json"), JsonSerializer.Serialize(rows, json));
        AdministrativeAddressService Load() => new(directory, NullLogger<AdministrativeAddressService>.Instance);
        var count = 0;
        void Check(bool condition, string reason) { if (!condition) throw new Exception("Village: " + reason); count++; }
        var service = Load();
        Check(!service.VillageCatalogAvailable && !service.VillageConversionAvailable && service.OldVillageCount == 0 && service.NewVillageCount == 0, "Absent data means manual only");
        Check(!service.Convert("01", "001", "00016").CanAutoFill, "Ward split stays ambiguous without village data");
        var persistence = new AdministrativeAddressPersistence(service);
        var state = new ModelStateDictionary();
        var manual = AdministrativeAddressSnapshot.Read(persistence.Build("01", "00004", "  house  ", new() { VillageName = "  TEST manual village  " }, state, "Address"))!;
        Check(state.IsValid && manual.Village is { IsManual: true, Code: null, Verified: false } && manual.Village.Name == "  TEST manual village  " && manual.AddressDetail == "  house  ", "Manual text preserved exactly");
        Check(manual.FullAddress.Contains("TEST manual village"), "Server formats manual village");
        state = new(); persistence.Build("01", null, "", new() { VillageName = "TEST" }, state, "Address"); Check(!state.IsValid, "Village requires valid ward");
        state = new(); persistence.Build("01", "00004", "", new() { VillageCode = "TEST-UNKNOWN" }, state, "Address"); Check(!state.IsValid, "Reject invented code");
        state = new(); persistence.Build("01", "00004", "", new() { VillageName = new string('x', 151) }, state, "Address"); Check(!state.IsValid, "Length checked without MVC");
        AdministrativeVillage[] old = [new("TEST-OLD-1", "00016", "TEST same name", "test", "https://example.org/test-only", true), new("TEST-OLD-2", "00016", "TEST same name", "test", "https://example.org/test-only", true)];
        AdministrativeVillage[] current = [new("TEST-NEW-1", "00004", "TEST same name", "test", "https://example.org/test-only", true), new("TEST-NEW-2", "00008", "TEST same name", "test", "https://example.org/test-only", true)];
        VillageMapping[] edges = [new("00016", "TEST-OLD-1", "00008", "TEST-NEW-2", AddressMappingType.FullMerger, true, true, "TEST reference", new(2025, 7, 1), "https://example.org/test-only")];
        var metadata = new VillageDataMetadata("TEST-only-v1", new(2026, 12, 6), [new("TEST fixture", "https://example.org/test-only", "TEST-only")], new Dictionary<string, int> { ["old-villages"] = 2, ["new-villages"] = 2, ["village-mapping"] = 1 }, true, "TEST never deploy", "TEST coverage only");
        void Restore() { Write("old-villages", old); Write("new-villages", current); Write("village-mapping", edges); Write("villages-metadata", metadata); }
        Restore(); service = Load(); persistence = new(service);
        Check(service.VillageCatalogAvailable && service.VillageConversionAvailable && service.VillageMappingCount == 1, "Explicit dataset loads");
        Check(service.Villages("00016", true).Count == 2 && service.Villages("00004").Count == 1 && service.Villages(null).Count == 0, "Ward grouping");
        Check(service.Village("00004", "TEST-NEW-2") is null, "Codes cannot move between wards");
        var result = service.Convert("01", "001", "00016", "TEST-OLD-1");
        Check(result is { Status: "VillageUnique", CanAutoFill: true } && result.Candidates.Single().Ward.Code == "00008", "Verified village resolves split ward");
        Check(service.Convert("01", "001", "00016", "TEST-OLD-2") is { Status: "VillageMissing", CanAutoFill: false }, "Same name cannot invent mapping");
        Check(service.Convert("01", "001", "00004", "TEST-OLD-1").Status == "InvalidVillage", "Old parent checked");
        Check(AdministrativeAddressService.SearchVillages(service.Villages("00016", true), "same name").Count() == 2, "Search");
        state = new(); var mapped = AdministrativeAddressSnapshot.Read(persistence.Build("01", "00008", "  detail  ", new() { Mode = "old", OldProvinceCode = "01", OldDistrictCode = "001", OldWardCode = "00016", OldVillageCode = "TEST-OLD-1", OldVillageName = "FORGED", VillageCode = "TEST-NEW-2", VillageName = "FORGED", Confirmed = true }, state, "Address"))!;
        Check(state.IsValid && mapped.Village!.Name == "TEST same name" && mapped.OriginalAddress!.Village!.Name == "TEST same name", "Ignore forged catalog names; store original");
        Check(mapped.FullAddress.Contains("TEST same name") && mapped.OriginalAddress!.FullAddress.Contains("TEST same name") && mapped.Village!.DataVersion == "TEST-only-v1", "Snapshot names/version");
        Write("village-mapping", edges.Select(x => x with { Complete = false }).ToArray()); service = Load(); Check(!service.Convert("01", "001", "00016", "TEST-OLD-1").CanAutoFill, "Single partial cannot auto-fill");
        Restore(); Write("village-mapping", edges.Select(x => x with { Verified = false }).ToArray()); service = Load(); Check(!service.Convert("01", "001", "00016", "TEST-OLD-1").CanAutoFill, "Unverified edge cannot auto-fill");
        Restore(); Write("new-villages", current.Select(x => x with { Verified = false }).ToArray()); service = Load(); Check(!service.Convert("01", "001", "00016", "TEST-OLD-1").CanAutoFill, "Unverified target cannot auto-fill");
        Restore(); Write("village-mapping", new[] { edges[0], edges[0] with { NewWardCode = "00004", NewVillageCode = "TEST-NEW-1" } }); Write("villages-metadata", metadata with { Counts = new Dictionary<string, int>(metadata.Counts) { ["village-mapping"] = 2 } });
        service = Load(); Check(service.Convert("01", "001", "00016", "TEST-OLD-1") is { CanAutoFill: false, Candidates.Count: 2 }, "Never pick first of multiple");
        Restore(); Write("new-villages", new[] { current[0], current[0] }); service = Load(); Check(!service.VillageCatalogAvailable && service.ConversionAvailable, "Duplicate fails isolated catalog only");
        Restore(); Write("village-mapping", edges.Select(x => x with { NewVillageCode = "TEST-UNKNOWN" }).ToArray()); service = Load(); Check(service.VillageCatalogAvailable && !service.VillageConversionAvailable && service.ConversionAvailable, "Invalid target disables village conversion only");
        Restore(); Write("villages-metadata", metadata with { InternalReusePermitted = false }); service = Load(); Check(!service.VillageCatalogAvailable && service.ValidNew("01", "00004"), "No declared permission disables village catalog");
        Restore(); File.WriteAllText(Path.Combine(directory, "old-villages.json"), "broken"); service = Load(); Check(!service.VillageCatalogAvailable && service.ConversionAvailable, "Malformed JSON graceful");
        Restore(); service = Load(); File.WriteAllText(Path.Combine(directory, "village-mapping.json"), "broken after load"); Check(service.Convert("01", "001", "00016", "TEST-OLD-1").CanAutoFill, "No file rereads");
        Parallel.For(0, 10000, _ => { if (!service.Convert("01", "001", "00016", "TEST-OLD-1").CanAutoFill) throw new Exception("Concurrent village lookup"); }); Check(true, "Concurrency");
        Restore(); Write("villages-metadata", metadata with { InternalReusePermitted = false }); service = Load(); state = new(); var saved = mapped.ToJson();
        var unchanged = new AdministrativeAddressPersistence(service).Build(mapped.ProvinceCode, mapped.WardCode, mapped.AddressDetail, new() { VillageCode = mapped.Village!.Code }, state, "Address", saved);
        Check(state.IsValid && unchanged == saved, "Historical snapshot survives unavailable village catalog");
        state = new(); new AdministrativeAddressPersistence(service).Build(mapped.ProvinceCode, mapped.WardCode, "edited", new() { VillageCode = mapped.Village!.Code }, state, "Address", saved); Check(!state.IsValid, "Edited unavailable code must be resolved");
        Console.WriteLine($"Village checks passed: {count}. Synthetic fixtures only; runtime village counts remain zero.");
        return count;
    }
}
