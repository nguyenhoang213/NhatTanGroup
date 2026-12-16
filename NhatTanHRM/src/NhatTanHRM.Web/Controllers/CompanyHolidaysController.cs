using NhatTanHRM.Services;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Controllers;
[AutoValidateAntiforgeryToken]

public sealed partial class CompanyHolidaysController(ApplicationDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? year, CancellationToken ct)
    {
        var selected = year ?? DateTime.UtcNow.AddHours(7).Year;
        if (!ModelState.IsValid || selected is < 1900 or > 9998) return BadRequest();
        ViewBag.Year = selected;
        var first = new DateOnly(selected, 1, 1);
        var last = new DateOnly(selected, 12, 31);
        return View(await db.CompanyHolidays.AsNoTracking().Where(row => row.StartsOn <= last && row.EndsOn >= first)
            .OrderBy(row => row.StartsOn).ThenBy(row => row.Name).ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        if (!id.HasValue) return View(new HolidayForm());
        var row = await db.CompanyHolidays.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        return row is null ? NotFound() : View(new HolidayForm { Id = row.Id, Name = row.Name, StartsOn = row.StartsOn,
            EndsOn = row.EndsOn, Note = row.Note, IsActive = row.IsActive, Version = Convert.ToBase64String(row.Version) });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(HolidayForm form, CancellationToken ct)
    {
        if (form.StartsOn is not { Year: >= 1900 and <= 9998 } || form.EndsOn is not { Year: >= 1900 and <= 9998 } ||
            form.EndsOn < form.StartsOn)
            ModelState.AddModelError(nameof(form.EndsOn), "Chọn khoảng ngày lễ hợp lệ.");
        if (!ModelState.IsValid) return View(form);
        var row = form.Id == 0 ? new CompanyHoliday() : await db.CompanyHolidays.FindAsync([form.Id], ct);
        if (row is null) return NotFound();
        if (form.Id != 0 && Convert.ToBase64String(row.Version) != form.Version)
        {
            ModelState.AddModelError("", "Ngày lễ vừa được sửa. Vui lòng tải lại.");
            return View(form);
        }
        row.Name = form.Name.Trim();
        row.StartsOn = form.StartsOn!.Value;
        row.EndsOn = form.EndsOn!.Value;
        row.Note = form.Note?.Trim();
        row.IsActive = form.IsActive;
        if (form.Id == 0) db.CompanyHolidays.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            ModelState.AddModelError("", "Ngày lễ vừa được sửa. Vui lòng tải lại.");
            return View(form);
        }
        return this.RecordSaved(row.Id, RedirectToAction(nameof(Index), new { year = row.StartsOn.Year }));
    }

    public sealed class HolidayForm
    {
        public int Id { get; set; }
        [Required(ErrorMessage = "Nhập tên ngày lễ.")] [StringLength(120)] public string Name { get; set; } = "";
        public DateOnly? StartsOn { get; set; }
        public DateOnly? EndsOn { get; set; }
        [StringLength(500)] public string? Note { get; set; }
        public bool IsActive { get; set; } = true;
        public string? Version { get; set; }
    }
}
