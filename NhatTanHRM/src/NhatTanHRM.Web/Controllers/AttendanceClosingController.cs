using System.Globalization;
using System.Security.Claims;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AttendanceClosingController(AttendanceClosingService closing) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();
    private static DateOnly Selected(int? year, int? month)
    {
        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        return AttendanceClosingService.Month(year ?? now.Year, month ?? now.Month);
    }
    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, int? branchId, string? status, CancellationToken ct)
    {
        try
        {
            if (status is not (null or "" or "open" or "closed" or "reopened")) return BadRequest();
            return View(await closing.PageAsync(Actor, Selected(year, month), branchId, status, ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(e.Message); }
    }
    [HttpGet]
    public async Task<IActionResult> Branch(int branchId, int year, int month, CancellationToken ct)
    {
        try { return PartialView("_Branch", (await closing.PageAsync(Actor, Selected(year, month), branchId, null, ct)).Branches.Single()); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(e.Message); }
    }
    [HttpGet]
    public async Task<IActionResult> Day(int branchId, int year, int month, int employeeId, DateOnly day, int version, CancellationToken ct)
    {
        try { return PartialView("_Day", await closing.DayAsync(Actor, branchId, Selected(year, month), employeeId, day, version, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(e.Message); }
    }
    [HttpGet]
    public async Task<IActionResult> Changes(int branchId, int year, int month, CancellationToken ct)
    {
        try { return PartialView("_Changes", await closing.ChangesAsync(Actor, branchId, Selected(year, month), ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(e.Message); }
    }
    [HttpGet]
    public async Task<IActionResult> History(int branchId, int year, int month, CancellationToken ct)
    {
        try
        {
            var selected = Selected(year, month);
            var data = await closing.HistoryAsync(Actor, branchId, selected, ct);
            return PartialView("_History", new AttendanceClosingHistory(branchId, selected, data.Versions, data.Workflow, data.Logs));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(e.Message); }
    }
    [HttpGet]
    public async Task<IActionResult> Version(int branchId, int year, int month, int version, CancellationToken ct)
    {
        try { return PartialView("_Branch", await closing.VersionAsync(Actor, branchId, Selected(year, month), version, ct)); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(e.Message); }
    }
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Refresh(AttendanceClosingCommand command, CancellationToken ct) => Run(command, () => closing.RefreshAsync(Actor, command, ct));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Submit(AttendanceClosingCommand command, CancellationToken ct) => Run(command, () => closing.SubmitAsync(Actor, command, ct));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Decide(AttendanceClosingCommand command, CancellationToken ct) => Run(command, () => closing.DecideAsync(Actor, command, ct));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Withdraw(AttendanceClosingCommand command, CancellationToken ct) => Run(command, () => closing.WithdrawAsync(Actor, command, ct));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Reopen(AttendanceClosingCommand command, CancellationToken ct) => Run(command, () => closing.ReopenAsync(Actor, command, ct));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Confirm(AttendanceClosingConfirmCommand command, CancellationToken ct) => Run(command, () => closing.ConfirmAsync(Actor, command, ct));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> LockEditing(AttendanceClosingCommand command, CancellationToken ct) => Run(command, () => closing.SetEditLockAsync(Actor, command, true, ct));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> UnlockEditing(AttendanceClosingCommand command, CancellationToken ct) => Run(command, () => closing.SetEditLockAsync(Actor, command, false, ct));
    private async Task<IActionResult> Run(AttendanceClosingCommand command, Func<Task> action)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Dữ liệu nhập không hợp lệ.", errors = ModelState.Where(p => p.Value?.Errors.Count > 0).ToDictionary(p => p.Key, p => p.Value!.Errors.Select(e => e.ErrorMessage)) });
        try { await action(); return Json(new { success = true, branchId = command.BranchId }); }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(new { message = e.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "Bảng công vừa được cập nhật. Làm mới trước khi thao tác lại." }); }
        catch (DbUpdateException e) when (e.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 or 1205 })
        { return Conflict(new { message = "Dữ liệu đã được người khác xử lý hoặc phân bổ. Làm mới và kiểm tra lại." }); }
        catch (Microsoft.Data.SqlClient.SqlException e) when (e.Number is 1205 or 51030)
        { return Conflict(new { message = "Bảng công đang được xử lý. Làm mới và thử lại." }); }
    }
    [HttpGet]
    public async Task<IActionResult> Export(int? branchId, int year, int month, int version, CancellationToken ct)
    {
        try
        {
            var selected = Selected(year, month);
            var page = await closing.PageAsync(Actor, selected, branchId, null, ct);
            var groups = page.Branches;
            if (version > 0)
            {
                if (!branchId.HasValue) return BadRequest("Chọn chi nhánh khi xuất phiên bản lịch sử.");
                groups = [await closing.VersionAsync(Actor, branchId.Value, selected, version, ct)];
            }
            foreach (var group in groups) await closing.Require(Actor, "Export", group.BranchId, ct);
            using var workbook = new XLWorkbook();
            var sheet = workbook.AddWorksheet("Bảng công");
            var exact = workbook.AddWorksheet("Giá trị chính xác");
            var headers = new[] { "Chi nhánh", "Mã NV", "Nhân viên", "Trạng thái", "Phiên bản", "Ngày", "Kế hoạch", "Thực tế", "Phép hưởng lương", "Lễ", "Hưởng lương khác", "Điều chỉnh", "Tổng hưởng lương", "Giờ tăng ca", "Giờ làm lễ", "Giờ đêm", "Muộn (phút)", "Sớm (phút)", "Ký hiệu ngày", "Bất thường", "Phòng ban" };
            for (var c = 0; c < headers.Length; c++) { sheet.Cell(1, c + 1).Value = headers[c]; exact.Cell(1, c + 1).Value = headers[c]; }
            var row = 2;
            foreach (var group in groups)
                foreach (var employee in group.Employees)
                    foreach (var day in employee.Summary.Days)
                    {
                        var values = new[] { group.Name, employee.Code, employee.Name, AttendanceClosingProjection.StatusName(group.Status), group.Version.ToString(), day.Day.ToString("yyyy-MM-dd") };
                        for (var c = 0; c < values.Length; c++) { sheet.Cell(row, c + 1).Value = values[c]; exact.Cell(row, c + 1).Value = values[c]; }
                        decimal?[] numbers = [day.Planned, day.Actual, day.PaidLeave, day.Holiday, day.OtherPaid, day.Adjustment, day.Total, day.OvertimeHours, day.HolidayHours, day.NightHours, day.LateMinutes, day.EarlyMinutes];
                        for (var c = 0; c < numbers.Length; c++)
                        {
                            if (numbers[c] is { } number) { sheet.Cell(row, c + 7).Value = (double)number; exact.Cell(row, c + 7).Value = number.ToString(CultureInfo.InvariantCulture); }
                            else { sheet.Cell(row, c + 7).Value = "Chưa đủ dữ liệu"; exact.Cell(row, c + 7).Value = "Chưa đủ dữ liệu"; }
                        }
                        var details = new[] { day.Symbol, string.Join("; ", employee.Issues.Where(i => i.Day == day.Day).Select(i => i.Message)), employee.Summary.DepartmentName ?? "Chưa có thông tin phòng ban" };
                        for (var c = 0; c < details.Length; c++) { sheet.Cell(row, c + 19).Value = details[c]; exact.Cell(row, c + 19).Value = details[c]; }
                        row++;
                    }
            sheet.Row(1).Style.Font.Bold = true; exact.Row(1).Style.Font.Bold = true;
            sheet.Columns(7, 18).Style.NumberFormat.Format = "#,##0.00";
            sheet.Columns().AdjustToContents(8, 40); exact.Columns().AdjustToContents(8, 40);
            sheet.SheetView.FreezeRows(1); exact.SheetView.FreezeRows(1);
            using var stream = new MemoryStream(); workbook.SaveAs(stream);
            return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"ChotCong-{year}-{month:00}.xlsx");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException e) { return BadRequest(e.Message); }
    }
}
