using Microsoft.AspNetCore.Mvc.ModelBinding;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

/// <summary>Shared server-side validation and snapshot creation. Client names are never accepted.</summary>
public sealed class AdministrativeAddressPersistence(AdministrativeAddressService addresses)
{
    public string? Build(string? province, string? ward, string? detail, AddressInput input,
        ModelStateDictionary state, string field, string? previous = null, int maxLength = 255)
    {
        var saved = AdministrativeAddressSnapshot.Read(previous);
        if (detail?.Length > maxLength) { state.AddModelError(field, $"Địa chỉ chi tiết không được vượt quá {maxLength} ký tự."); return previous; }
        if (input.VillageName?.Length > 150 || input.OldVillageName?.Length > 150 || input.VillageCode?.Length > 64 || input.OldVillageCode?.Length > 64)
        { state.AddModelError(field, "Tên thôn không được vượt quá 150 ký tự, mã thôn không được vượt quá 64 ký tự."); return previous; }
        var villageUnchanged = saved?.Village is { } existingVillage
            ? existingVillage.Code == NullCode(input.VillageCode) && (existingVillage.Code is not null || existingVillage.Name == input.VillageName)
            : string.IsNullOrEmpty(input.VillageCode) && string.IsNullOrWhiteSpace(input.VillageName);
        if (input.Mode == "new" && saved is not null && saved.ProvinceCode == province && saved.WardCode == ward && saved.AddressDetail == detail && villageUnchanged)
            return previous; // Preserve historical names/version, even when JSON is unavailable.
        if (input.Mode is not ("old" or "new")) { state.AddModelError(field, "Chế độ địa chỉ không hợp lệ."); return previous; }
        if (province is null && ward is null && string.IsNullOrEmpty(detail) && string.IsNullOrWhiteSpace(input.VillageName) && string.IsNullOrEmpty(input.VillageCode) && input.Mode == "new") return null;
        if (!addresses.NewCatalogAvailable) { state.AddModelError(field, "Danh mục địa chỉ mới đang lỗi. Chưa thể xác minh địa chỉ để lưu."); return previous; }
        if (province is not null && addresses.Province(province) is null || ward is not null && !addresses.ValidNew(province, ward) || ward is not null && province is null)
        { state.AddModelError(field, "Mã tỉnh hoặc xã không hợp lệ, hoặc xã không thuộc tỉnh đã chọn."); return previous; }
        var village = ResolveVillage(ward, input.VillageCode, input.VillageName, false, state, field);
        if (!state.IsValid) return previous;
        OriginalAdministrativeAddress? original = saved?.OriginalAddress;
        if (input.Mode == "old")
        {
            if (!addresses.ValidOld(input.OldProvinceCode, input.OldDistrictCode, input.OldWardCode))
            { state.AddModelError(field, "Quan hệ tỉnh, huyện, xã cũ không hợp lệ hoặc danh mục cũ tạm không khả dụng."); return previous; }
            if (!input.Confirmed || !addresses.ValidNew(province, ward))
            { state.AddModelError(field, "Vui lòng xác minh và xác nhận tỉnh, xã mới trước khi lưu địa chỉ cũ."); return previous; }
            var p = addresses.Province(input.OldProvinceCode, true)!; var d = addresses.District(input.OldDistrictCode)!; var w = addresses.Ward(input.OldWardCode, true)!;
            var oldVillage = ResolveVillage(w.Code, input.OldVillageCode, input.OldVillageName, true, state, field);
            if (!state.IsValid) return previous;
            original = new(p.Code, p.FullName, d.Code, d.FullName, w.Code, w.FullName, detail,
                AdministrativeAddressService.Format(detail, oldVillage?.Name, w.FullName, d.FullName, p.FullName), oldVillage);
        }
        var snapshot = new AdministrativeAddressSnapshot(province, addresses.Province(province)?.FullName,
            ward, addresses.Ward(ward)?.FullName, detail,
            AdministrativeAddressService.Format(detail, village?.Name, addresses.Ward(ward)?.FullName, addresses.Province(province)?.FullName), addresses.Version, original, village);
        return snapshot.ToJson();
    }
    private static string? NullCode(string? value) => string.IsNullOrEmpty(value) ? null : value;
    private AddressVillageSnapshot? ResolveVillage(string? ward, string? code, string? name, bool old, ModelStateDictionary state, string field)
    {
        code = NullCode(code);
        if (code is null && string.IsNullOrWhiteSpace(name)) return null;
        if (ward is null || addresses.Ward(ward, old) is null)
        { state.AddModelError(field, "Vui lòng chọn xã hợp lệ trước khi nhập thôn, bản, ấp hoặc tổ dân phố."); return null; }
        if (code is null) return new(null, name!, ward, true, null); // User text, explicitly not a verified catalog mapping.
        if (addresses.Village(ward, code, old) is not { } row)
        { state.AddModelError(field, "Mã thôn không hợp lệ hoặc thôn không thuộc xã đã chọn. Có thể nhập tên thủ công khi không có danh mục."); return null; }
        return new(row.Code, row.Name, ward, false, addresses.VillageVersion, row.Verified);
    }
    public void ValidateProfile(EmployeeProfile proposed, EmployeeProfile? current, ModelStateDictionary state)
    {
        proposed.PermanentAddressSnapshot = Build(proposed.PermanentProvinceCode, proposed.PermanentWardCode, proposed.PermanentAddressDetail,
            proposed.PermanentAddressInput, state, "Profile.PermanentProvinceCode", current?.PermanentAddressSnapshot);
        proposed.TemporaryAddressSnapshot = Build(proposed.TemporaryProvinceCode, proposed.TemporaryWardCode, proposed.TemporaryAddressDetail,
            proposed.TemporaryAddressInput, state, "Profile.TemporaryProvinceCode", current?.TemporaryAddressSnapshot);
    }
}
