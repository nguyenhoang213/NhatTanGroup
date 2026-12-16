using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class CompanyHolidaysController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var row = await db.CompanyHolidays.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        return row is null ? NotFound() : View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết ngày lễ", "CompanyHolidays", id,
            [new("Tên ngày lễ", row.Name), new("Từ ngày", row.StartsOn.ToString("dd/MM/yyyy")), new("Đến ngày", row.EndsOn.ToString("dd/MM/yyyy")),
             new("Ghi chú", row.Note), new("Trạng thái", row.IsActive ? "Hoạt động" : "Ngừng sử dụng")]));
    }
}
public sealed partial class WorkShiftController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var row = await db.WorkShifts.AsNoTracking().Include(item => item.Branches).ThenInclude(item => item.Branch).SingleOrDefaultAsync(item => item.Id == id, ct);
        if (row is null) return NotFound();
        var configuration = ShiftRules.Read(row.Configuration);
        return View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết ca làm việc", "WorkShift", id,
            [new("Mã ca", row.Code), new("Tên ca", configuration.Name), new("Mô tả", configuration.Description),
             new("Chi nhánh áp dụng", row.Branches.Count == 0 ? "Tất cả trong phạm vi quyền" : string.Join(", ", row.Branches.Select(item => item.Branch.BranchName))),
             new("Cấu hình ca", RecordScheduleDisplay.Describe(configuration)), new("Trạng thái", row.IsActive ? "Hoạt động" : "Ngừng sử dụng")]));
    }
}
public sealed partial class WorkSchedulePatternController
{
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var row = await db.WorkSchedulePatterns.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        if (row is null) return NotFound();
        var days = JsonSerializer.Deserialize<SchedulePatternItem[]>(row.Configuration, ShiftRules.Json) ?? [];
        var ids = days.Where(item => item.ShiftId.HasValue).Select(item => item.ShiftId!.Value).Distinct().ToArray();
        var shifts = await db.WorkShifts.AsNoTracking().Where(item => ids.Contains(item.Id)).ToDictionaryAsync(item => item.Id, ct);
        var fields = new List<RecordDetailField> { new("Tên mẫu lịch", row.Name), new("Số ngày chu kỳ", row.CycleDays.ToString()) };
        foreach (var day in days.OrderBy(item => item.Day))
        {
            var configuration = day.Configuration ?? (day.ShiftId.HasValue && shifts.TryGetValue(day.ShiftId.Value, out var shift) ? ShiftRules.Read(shift.Configuration) : null);
            fields.Add(new("Ngày " + day.Day, day.DayOff ? "Nghỉ" : configuration is null ? "Ca không còn tồn tại" : RecordScheduleDisplay.Describe(configuration)));
        }
        return View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết mẫu lịch", "WorkSchedulePattern", id, fields));
    }
}
