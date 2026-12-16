using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
public sealed class AdministrativeAddressController(AdministrativeAddressService addresses) : Controller
{
    [HttpGet]
    public IActionResult Units(string? level, string? parent, string? q)
    {
        if (string.IsNullOrWhiteSpace(level) || q?.Length > 100 || parent?.Length > 5) return BadRequest();
        if (level is "villages" or "old-villages")
            return Json(new { version = addresses.Version, available = addresses.VillageCatalogAvailable,
                units = AdministrativeAddressService.SearchVillages(addresses.Villages(parent, level == "old-villages"), q) });
        if (!addresses.NewCatalogAvailable || level.StartsWith("old", StringComparison.Ordinal) && !addresses.ConversionAvailable)
            return StatusCode(503, new { message = "Danh mục địa chỉ tạm không khả dụng." });
        IReadOnlyList<AdministrativeUnit>? rows = level switch
        {
            "provinces" => addresses.Provinces, "wards" => addresses.Wards(parent),
            "old-provinces" => addresses.OldProvinces, "old-districts" => addresses.Districts(parent),
            "old-wards" => addresses.OldWards(parent), _ => null
        };
        return rows is null ? BadRequest() : Json(new { version = addresses.Version, units = AdministrativeAddressService.Search(rows, q) });
    }
    [HttpGet]
    public IActionResult Convert(string? province, string? district, string? ward, string? village = null) =>
        village?.Length > 64 ? BadRequest() : Json(addresses.Convert(province, district, ward, village));
}
