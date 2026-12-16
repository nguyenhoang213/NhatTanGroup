using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using System.Text.Json;

namespace NhatTanHRM.Controllers;
[AutoValidateAntiforgeryToken]

public sealed partial class WorkShiftController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? keyword, bool? active, int? branchId)
    {
        ViewBag.Branches = await db.Branches.AsNoTracking().InDisplayOrder().ToListAsync();
        var query = db.WorkShifts.Include(s => s.Branches).ThenInclude(b => b.Branch).AsNoTracking();
        if (active.HasValue)
            query = query.Where(s => s.IsActive == active);
        if (branchId.HasValue)
            query = query.Where(s => !s.Branches.Any() || s.Branches.Any(b => b.BranchId == branchId));

        var shifts = await query.OrderBy(s => s.Code).ToListAsync();
        if (!string.IsNullOrWhiteSpace(keyword))
            shifts = shifts.Where(s => s.Code.Contains(keyword, StringComparison.CurrentCultureIgnoreCase) ||
                ShiftRules.Read(s.Configuration).Name.Contains(keyword, StringComparison.CurrentCultureIgnoreCase)).ToList();

        return View(shifts);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int? id, bool copy = false, bool details = false)
    {
        if (!id.HasValue)
            return await ShowForm(new ShiftForm { Code = await BusinessCodeGenerator.NextAsync(db.WorkShifts.Select(s => s.Code), "CA") }, false);

        var shift = await db.WorkShifts.AsNoTracking().Include(s => s.Branches).SingleOrDefaultAsync(s => s.Id == id);
        if (shift is null)
            return NotFound();

        var configuration = shift.Configuration;
        if (copy)
        {
            // Razor prefers bound route values over the form model. A copy must not post the source ID.
            ModelState.Remove(nameof(ShiftForm.Id));
            var source = ShiftRules.Read(configuration);
            var existing = await db.WorkShifts.AsNoTracking().Select(s => s.Configuration).ToListAsync();
            var copyName = ShiftRules.CopyName(source.Name, existing.Select(value => ShiftRules.Read(value).Name));
            configuration = JsonSerializer.Serialize(source with { Name = copyName }, ShiftRules.Json);
        }

        return await ShowForm(new ShiftForm
        {
            Id = copy ? null : shift.Id,
            Code = copy ? await BusinessCodeGenerator.NextAsync(db.WorkShifts.Select(s => s.Code), "CA") : shift.Code,
            Configuration = configuration,
            CreatedAtUtc = shift.CreatedAtUtc,
            UpdatedAtUtc = shift.UpdatedAtUtc,
            IsActive = shift.IsActive,
            BranchIds = shift.Branches.Select(b => b.BranchId).ToArray()
        }, details && !copy);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(ShiftForm form)
    {
        if (!form.Id.HasValue)
        {
            form.Code = await BusinessCodeGenerator.NextAsync(db.WorkShifts.Select(s => s.Code), "CA");
            ModelState.Remove(nameof(form.Code));
        }
        var code = form.Code?.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 30)
            ModelState.AddModelError(nameof(form.Code), "Nhập mã ca có tối đa 30 ký tự.");
        else if (await db.WorkShifts.AnyAsync(s => s.Code == code && s.Id != form.Id))
            ModelState.AddModelError(nameof(form.Code), "Mã ca đã được sử dụng.");

        var branchIds = form.BranchIds.Distinct().ToArray();
        if (await db.Branches.CountAsync(b => branchIds.Contains(b.BranchId)) != branchIds.Length)
            ModelState.AddModelError(nameof(form.BranchIds), "Danh sách chi nhánh không hợp lệ.");

        ShiftConfiguration? configuration = null;
        var minutes = 0;
        try
        {
            configuration = ShiftRules.Read(form.Configuration ?? "");
            minutes = ShiftRules.Validate(configuration);
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(nameof(form.Configuration), ex.Message);
        }
        catch (JsonException)
        {
            ModelState.AddModelError(nameof(form.Configuration), "Cấu hình ca không hợp lệ.");
        }

        if (!form.Id.HasValue && configuration is not null)
        {
            var existingConfigurations = await db.WorkShifts.AsNoTracking().Select(s => s.Configuration).ToListAsync();
            if (existingConfigurations.Any(value => string.Equals(ShiftRules.Read(value).Name.Trim(), configuration.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                ModelState.AddModelError(nameof(form.Configuration), "Tên ca làm việc đã tồn tại.");
        }
        if (!ModelState.IsValid)
            return await ShowForm(form, false);

        if (form.Id.HasValue && !await db.WorkShifts.AnyAsync(s => s.Id == form.Id && s.Code == code))
            return BadRequest();

        var shift = form.Id.HasValue
            ? await db.WorkShifts.Include(s => s.Branches).SingleOrDefaultAsync(s => s.Id == form.Id)
            : new WorkShift();
        if (shift is null)
            return NotFound();

        shift.Code = code!;
        shift.Configuration = JsonSerializer.Serialize(configuration! with { IsDispatch = false }, ShiftRules.Json);
        shift.WorkMinutes = minutes;
        shift.UpdatedAtUtc = DateTime.UtcNow;
        shift.Branches.RemoveAll(b => !branchIds.Contains(b.BranchId));
        foreach (var branchId in branchIds.Except(shift.Branches.Select(b => b.BranchId)))
            shift.Branches.Add(new WorkShiftBranch { BranchId = branchId });

        if (!form.Id.HasValue)
            db.WorkShifts.Add(shift);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Không thể lưu ca. Kiểm tra mã ca và các chi nhánh rồi thử lại.");
            return await ShowForm(form, false);
        }

        TempData["Success"] = "Đã lưu ca làm việc.";
        if (!form.Id.HasValue) HttpContext.Items["CreatedShiftCode"] = code;
        return this.RecordSaved(shift.Id, RedirectToAction(nameof(Index)));
    }

    [HttpPost]
    public async Task<IActionResult> SaveFromSchedule([FromBody] ScheduleShiftForm form)
    {
        if (!ModelState.IsValid || form is null || !await db.Branches.AnyAsync(b => b.BranchId == form.BranchId))
            return BadRequest(new { message = "Chọn chi nhánh hợp lệ." });

        var result = await Edit(new ShiftForm
        {
            Code = form.Code,
            BranchIds = [form.BranchId],
            Configuration = JsonSerializer.Serialize(form.Configuration, ShiftRules.Json)
        });
        if (result is not RedirectToActionResult)
            return BadRequest(new { message = string.Join(" ", ModelState.Values.SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage)) });

        TempData.Remove("Success");
        var code = HttpContext.Items["CreatedShiftCode"] as string;
        if (code is null) return BadRequest();
        var shift = await db.WorkShifts.AsNoTracking().Where(s => s.Code == code)
            .Select(s => new { s.Id, s.Code, s.Configuration, s.UpdatedAtUtc }).SingleAsync();
        return Json(shift);
    }

    public sealed record ScheduleShiftForm(string? Code, int BranchId, ShiftConfiguration? Configuration);

    [HttpPost]
    public async Task<IActionResult> ChangeStatus(int id, bool active)
    {
        var shift = await db.WorkShifts.FindAsync(id);
        if (shift is null)
            return NotFound();

        shift.IsActive = active;
        shift.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        TempData["Success"] = active ? "Đã khôi phục ca làm việc." : "Đã ngừng sử dụng ca làm việc.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var shift = await db.WorkShifts.FindAsync(id);
        if (shift is null)
            return NotFound();

        if (shift.WasScheduled)
        {
            TempData["Error"] = "Không thể xóa ca đã được sử dụng trong lịch.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            db.WorkShifts.Remove(shift);
            await db.SaveChangesAsync();
            TempData["Success"] = "Đã xóa ca làm việc.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Không thể xóa ca đã được sử dụng trong lịch.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ShowForm(ShiftForm form, bool details)
    {
        ViewBag.Details = details;
        ViewBag.Branches = await db.Branches.AsNoTracking().InDisplayOrder().ToListAsync();
        return View(nameof(Edit), form);
    }

    public sealed class ShiftForm
    {
        public int? Id { get; set; }
        public string? Code { get; set; }
        public string? Configuration { get; set; }
        public int[] BranchIds { get; set; } = [];
        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
        public bool IsActive { get; set; }
    }
}
