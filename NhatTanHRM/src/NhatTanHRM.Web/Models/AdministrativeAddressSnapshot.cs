using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models;

public sealed class AddressInput
{
    [StringLength(3)] public string Mode { get; set; } = "new";
    [StringLength(2)] public string? OldProvinceCode { get; set; }
    [StringLength(3)] public string? OldDistrictCode { get; set; }
    [StringLength(5)] public string? OldWardCode { get; set; }
    [StringLength(64)] public string? OldVillageCode { get; set; }
    [StringLength(150)] public string? OldVillageName { get; set; }
    [StringLength(64)] public string? VillageCode { get; set; }
    [StringLength(150)] public string? VillageName { get; set; }
    public bool Confirmed { get; set; }
}
public sealed record AddressVillageSnapshot(string? Code, string Name, string WardCode, bool IsManual, string? DataVersion, bool Verified = false);
public sealed record OriginalAdministrativeAddress(string? ProvinceCode, string? ProvinceName, string? DistrictCode,
    string? DistrictName, string? WardCode, string? WardName, string? AddressDetail, string FullAddress,
    AddressVillageSnapshot? Village = null);
public sealed record AdministrativeAddressSnapshot(string? ProvinceCode, string? ProvinceName, string? WardCode,
    string? WardName, string? AddressDetail, string FullAddress, string AddressDataVersion,
    OriginalAdministrativeAddress? OriginalAddress = null, AddressVillageSnapshot? Village = null)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public string ToJson() => JsonSerializer.Serialize(this, Json);
    public static AdministrativeAddressSnapshot? Read(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<AdministrativeAddressSnapshot>(json, Json); }
        catch (JsonException) { return null; }
    }
}
