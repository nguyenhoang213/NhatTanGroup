using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
[AutoValidateAntiforgeryToken]

public sealed partial class WorkSchedulePatternController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.WorkSchedulePatterns.AsNoTracking().OrderBy(p => p.Name).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        var pattern = id.HasValue
            ? await db.WorkSchedulePatterns.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id)
            : new WorkSchedulePattern { CycleDays = 7, Configuration = "[]" };
        return pattern is null ? NotFound() : await ShowForm(pattern);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int? id, string? name, int cycleDays, string? configuration)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
            ModelState.AddModelError(nameof(name), "Nhập tên mẫu lịch tối đa 100 ký tự.");
        if (cycleDays is < 1 or > 366)
            ModelState.AddModelError(nameof(cycleDays), "Chu kỳ phải từ 1 đến 366 ngày.");

        SchedulePatternItem[] items = [];
        try
        {
            items = JsonSerializer.Deserialize<SchedulePatternItem[]>(configuration ?? "", ShiftRules.Json)
                ?? throw new ArgumentException("Cấu hình mẫu lịch không hợp lệ.");
            if (items.Length is 0 or > 2000 || items.Any(item => item is null || item.Day < 0 || item.Day >= cycleDays))
                throw new ArgumentException("Mẫu cần có ít nhất một mục lịch và mọi mục phải nằm trong chu kỳ.");
            if (items.GroupBy(item => item.Day).Any(group => group.Any(item => item.DayOff) && group.Count() > 1))
                throw new ArgumentException("Một ngày nghỉ chỉ được có một mục lịch.");
            if (items.Any(item => item.DayOff && (item.ShiftId.HasValue || item.Configuration is not null)))
                throw new ArgumentException("Ngày nghỉ không có cấu hình ca.");

            var referencedIds = items.Select(item => item.ShiftId).OfType<int>().Distinct().ToArray();
            if (await db.WorkShifts.CountAsync(s => referencedIds.Contains(s.Id)) != referencedIds.Length)
                throw new ArgumentException("Một số ca mẫu đã bị xóa.");
            foreach (var item in items.Where(item => !item.DayOff && (!item.ShiftId.HasValue || item.Configuration is not null)))
                ShiftRules.Validate(item.Configuration);
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(nameof(configuration), ex.Message);
        }
        catch (JsonException)
        {
            ModelState.AddModelError(nameof(configuration), "Cấu hình mẫu lịch không hợp lệ.");
        }

        if (!ModelState.IsValid)
            return await ShowForm(new WorkSchedulePattern
            {
                Id = id ?? 0, Name = name ?? "", CycleDays = cycleDays, Configuration = configuration ?? "[]"
            });
        var pattern = id.HasValue && id != 0 ? await db.WorkSchedulePatterns.FindAsync(id.Value) : new WorkSchedulePattern();
        if (pattern is null)
            return NotFound();

        pattern.Name = name!.Trim();
        pattern.CycleDays = cycleDays;
        pattern.Configuration = JsonSerializer.Serialize(items, ShiftRules.Json);
        if (pattern.Id == 0)
            db.WorkSchedulePatterns.Add(pattern);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã lưu mẫu lịch.";
        return this.RecordSaved(pattern.Id, RedirectToAction(nameof(Index)));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var pattern = await db.WorkSchedulePatterns.FindAsync(id);
        if (pattern is null)
            return NotFound();
        db.Remove(pattern);
        await db.SaveChangesAsync();
        TempData["Success"] = "Đã xóa mẫu lịch.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ShowForm(WorkSchedulePattern pattern)
    {
        ViewBag.Shifts = await db.WorkShifts.AsNoTracking().OrderBy(s => s.Code).ToListAsync();
        return View(nameof(Edit), pattern);
    }
}
