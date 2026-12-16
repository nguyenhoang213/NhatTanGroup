using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
[AutoValidateAntiforgeryToken]

public sealed class OvertimeSettingsController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || page is < 1 or > 10000) return BadRequest();
        var history = await db.OvertimeRateVersions.AsNoTracking().OrderByDescending(row => row.UpdatedAt)
            .ThenByDescending(row => row.Id).Skip((page - 1) * 30).Take(31).ToListAsync(ct);
        if (page == 1)
        {
            if (history.FirstOrDefault() is { } latest)
                ViewBag.Rates = Enum.GetValues<OvertimeBand>().Select(band => latest.Rate(band).ToString("0.########",
                    System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            else
                ViewBag.Rates = new[] { "150", "200", "300", "200", "210", "270", "390" };
        }
        ViewBag.Page = page;
        var ids = history.Select(row => row.UpdatedBy).Distinct().ToArray();
        ViewBag.Actors = await db.Users.AsNoTracking().Where(row => EF.Parameter(ids).Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.UserName ?? "", ct);
        return View(history);
    }

    [HttpPost]
    public async Task<IActionResult> Save(DateOnly? effectiveFrom, string[]? rates, CancellationToken ct)
    {
        var user = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user is null) return Forbid();
        var values = new decimal[Enum.GetValues<OvertimeBand>().Length];
        if (!ModelState.IsValid || effectiveFrom is not { Year: >= 1900 and <= 9998 } || rates?.Length != values.Length ||
            rates.Where((input, index) => !OvertimeRules.TryParsePercent(input, out values[index])).Any())
        {
            TempData["Error"] = "Nhập ngày hiệu lực và đủ bảy tỷ lệ hợp lệ, từ 0 trở lên. Có thể dùng dấu phẩy hoặc dấu chấm thập phân.";
            TempData["RateInput"] = (rates ?? []).Take(values.Length).Select(value => value?.Length <= 40 ? value : "").ToArray();
            TempData["RateDate"] = effectiveFrom?.ToString("yyyy-MM-dd");
            return RedirectToAction(nameof(Index));
        }
        db.OvertimeRateVersions.Add(new()
        {
            EffectiveFrom = effectiveFrom.Value, RegularDay = values[0], RestDay = values[1], HolidayDay = values[2],
            RegularNight = values[3], RegularNightAfterDay = values[4], RestNight = values[5], HolidayNight = values[6],
            UpdatedBy = user, UpdatedAt = DateTimeOffset.UtcNow, ConfirmedForPayroll = false
        });
        await db.SaveChangesAsync(ct);
        TempData["Success"] = "Đã lưu phiên bản hệ số.";
        return RedirectToAction(nameof(Index));
    }
}
