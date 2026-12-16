using System.Data;
using System.Globalization;
using System.Numerics;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]

public sealed partial class LeaveManagementController(ApplicationDbContext db) : Controller
{
    private static bool IsWriteConflict(Exception error) => error is DbUpdateConcurrencyException or SqlException { Number: 1205 }
        || error.InnerException is SqlException { Number: 1205 or 2601 or 2627 };

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || page is < 1 or > 100000) return BadRequest();
        ViewBag.Page = page;
        return View(await db.LeaveTypes.AsNoTracking().OrderBy(row => row.Code)
            .Skip((page - 1) * 50).Take(51).ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> OvertimeTypes(CancellationToken ct) =>
        View(await WorkRequestRules.OvertimeLabels(db, ct));

    [HttpPost]
    public async Task<IActionResult> OvertimeTypes(OvertimeDayType? dayType, string? name, CancellationToken ct)
    {
        if (!ModelState.IsValid || dayType is null || !Enum.IsDefined(dayType.Value) ||
            string.IsNullOrWhiteSpace(name) || name.Length > 100)
        {
            TempData["Error"] = "Nhập tên loại tăng ca từ 1 đến 100 ký tự.";
            return RedirectToAction(nameof(OvertimeTypes));
        }
        var label = await db.OvertimeTypeLabels.FindAsync([dayType.Value], ct);
        if (label is null)
            db.OvertimeTypeLabels.Add(new() { DayType = dayType.Value, Name = name.Trim() });
        else
            label.Name = name.Trim();
        try
        {
            await db.SaveChangesAsync(ct);
            TempData["Success"] = "Đã lưu tên loại tăng ca.";
        }
        catch (Exception error) when (IsWriteConflict(error))
        {
            TempData["Error"] = "Dữ liệu vừa được cập nhật. Hãy kiểm tra và thử lại.";
        }
        return RedirectToAction(nameof(OvertimeTypes));
    }

    [HttpGet]
    public async Task<IActionResult> Type(int? id, CancellationToken ct)
    {
        if (id is null) return View(new LeaveTypeForm());
        var item = await db.LeaveTypes.AsNoTracking().FirstOrDefaultAsync(row => row.Id == id, ct);
        if (item is null) return NotFound();
        return View(new LeaveTypeForm { Id = item.Id, Code = item.Code, Name = item.Name, Unit = item.Unit,
            IsPaid = item.IsPaid, DeductAnnualLeave = item.DeductAnnualLeave, RequiresEvidence = item.RequiresEvidence,
            IsActive = item.IsActive, Version = Convert.ToBase64String(item.Version) });
    }

    [HttpPost]
    public async Task<IActionResult> Type(LeaveTypeForm form, CancellationToken ct)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return Forbid();
        var item = form.Id == 0 ? new LeaveType() : await db.LeaveTypes.FindAsync([form.Id], ct);
        if (item is null) return NotFound();
        form.Code = form.Id == 0 ? null : item.Code;
        if (!ModelState.IsValid) return View(form);
        if (form.Id != 0 && !string.Equals(form.Version, Convert.ToBase64String(item.Version), StringComparison.Ordinal))
        {
            ModelState.AddModelError("", "Biểu mẫu đã cũ. Tải lại trang.");
            return View(form);
        }
        object Snapshot() => new { item.Code, item.Name, item.Unit, item.IsPaid,
            item.DeductAnnualLeave, item.RequiresEvidence, item.IsActive };
        var before = form.Id == 0 ? null : Snapshot();
        item.Name = form.Name.Trim();
        item.Unit = form.Unit;
        item.IsPaid = form.IsPaid;
        item.DeductAnnualLeave = form.DeductAnnualLeave;
        item.RequiresEvidence = form.RequiresEvidence;
        item.IsActive = form.IsActive;
        try
        {
            await using var transaction = form.Id == 0
                ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
            if (form.Id == 0)
            {
                var existingCodes = await db.LeaveTypes.AsNoTracking()
                    .Where(row => row.Code.StartsWith("NP") && !row.Code.StartsWith("NP-"))
                    .Select(row => row.Code).ToListAsync(ct);
                var deletedCodes = await db.WorkRequestHistory.AsNoTracking().Where(row => row.Action == "Xóa loại nghỉ")
                    .Select(row => row.Note).ToListAsync(ct);
                var last = existingCodes.Concat(deletedCodes).Select(code => code.StartsWith("NP", StringComparison.OrdinalIgnoreCase) &&
                    BigInteger.TryParse(code.AsSpan(2), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var number) ? number : BigInteger.Zero).DefaultIfEmpty().Max();
                item.Code = "NP" + (last + 1).ToString("D4", CultureInfo.InvariantCulture);
                if (item.Code.Length > 30)
                {
                    ModelState.AddModelError("", "Đã hết dải mã loại nghỉ.");
                    return View(form);
                }
                db.LeaveTypes.Add(item);
            }
            db.WorkRequestHistory.Add(new() { LeaveType = item, ActorId = actor, Action = "Lưu loại nghỉ",
                Changes = JsonSerializer.Serialize(new { Before = before, After = Snapshot() }), At = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch (Exception error) when (IsWriteConflict(error))
        {
            ModelState.AddModelError("", "Mã đã tồn tại hoặc dữ liệu đã thay đổi. Tải lại trang và thử lại.");
            return View(form);
        }
        TempData["Success"] = "Đã lưu loại nghỉ.";
        return this.RecordSaved(item.Id, RedirectToAction(nameof(Index)), detailAction: nameof(TypeDetails));
    }

    [HttpGet]
    public async Task<IActionResult> DeleteType(int id, CancellationToken ct)
    {
        var item = await db.LeaveTypes.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        if (item is null) return NotFound();
        ViewBag.InUse = await db.WorkRequests.AnyAsync(row => row.LeaveTypeId == id, ct);
        return View(item);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteType(int id, string? version, CancellationToken ct)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return Forbid();
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var item = await db.LeaveTypes.FindAsync([id], ct);
            if (item is null) return NotFound();
            if (!string.Equals(Convert.ToBase64String(item.Version), version, StringComparison.Ordinal))
            {
                TempData["Error"] = "Loại nghỉ vừa thay đổi. Kiểm tra lại trước khi xóa.";
                return RedirectToAction(nameof(DeleteType), new { id });
            }
            if (await db.WorkRequests.AnyAsync(row => row.LeaveTypeId == id, ct))
            {
                TempData["Error"] = "Loại nghỉ đã được dùng trong đơn. Có thể chuyển sang ngừng sử dụng.";
                return RedirectToAction(nameof(Index));
            }
            await db.WorkRequestHistory.Where(row => row.LeaveTypeId == id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.LeaveTypeId, (int?)null), ct);
            db.WorkRequestHistory.Add(new() { ActorId = actor, Action = "Xóa loại nghỉ", Note = item.Code,
                Changes = JsonSerializer.Serialize(new { item.Id, item.Code, item.Name, item.Unit, item.IsPaid,
                    item.DeductAnnualLeave, item.RequiresEvidence, item.IsActive }), At = DateTimeOffset.UtcNow });
            db.LeaveTypes.Remove(item);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            TempData["Success"] = "Đã xóa loại nghỉ.";
        }
        catch (Exception error) when (IsWriteConflict(error) || error.InnerException is SqlException { Number: 547 })
        {
            TempData["Error"] = "Dữ liệu vừa thay đổi. Hãy kiểm tra lại loại nghỉ.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Balances(string? keyword, int? employeeId, int page = 1, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || keyword?.Length > 100 || page is < 1 or > 100000) return BadRequest();
        ViewBag.Employees = new List<BalanceEmployee>();
        ViewBag.Employee = null;
        ViewBag.Keyword = keyword;
        ViewBag.Page = page;
        if (employeeId is null)
        {
            if (string.IsNullOrWhiteSpace(keyword)) return View(Array.Empty<LeaveBalance>());
            ViewBag.Employees = await db.Employees.AsNoTracking().Where(row => row.EmployeeCode.Contains(keyword) ||
                (row.LastName + " " + row.FirstName).Contains(keyword)).OrderBy(row => row.EmployeeCode)
                .Skip((page - 1) * 30).Take(31)
                .Select(row => new BalanceEmployee(row.EmployeeID, row.EmployeeCode, row.LastName + " " + row.FirstName)).ToListAsync(ct);
            return View(Array.Empty<LeaveBalance>());
        }
        var employee = await db.Employees.AsNoTracking().Where(row => row.EmployeeID == employeeId)
            .Select(row => new BalanceEmployee(row.EmployeeID, row.EmployeeCode, row.LastName + " " + row.FirstName))
            .SingleOrDefaultAsync(ct);
        if (employee is null) return NotFound();
        ViewBag.Employee = employee;
        ViewBag.History = await db.WorkRequestHistory.AsNoTracking().Where(row => row.LeaveBalance != null &&
            row.LeaveBalance.EmployeeId == employeeId).OrderByDescending(row => row.Id).Take(30).ToListAsync(ct);
        return View(await db.LeaveBalances.AsNoTracking().Where(row => row.EmployeeId == employeeId)
            .OrderByDescending(row => row.Year).ThenBy(row => row.Unit).Take(30).ToListAsync(ct));
    }

    [HttpPost]
    public async Task<IActionResult> SetBalance(int employeeId, int year, RequestUnit unit, decimal? granted, string? reason, CancellationToken ct)
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return Forbid();
        if (!ModelState.IsValid || !Enum.IsDefined(unit) || year is < 1900 or > 9998 || granted is null or < 0 or > 99999999 ||
            decimal.Round(granted.Value, 4) != granted || string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            TempData["Error"] = "Nhập năm, đơn vị, số được cấp (tối đa 4 số lẻ) và lý do hợp lệ.";
            return RedirectToAction(nameof(Balances), new { employeeId });
        }
        if (!await db.Employees.AnyAsync(row => row.EmployeeID == employeeId, ct)) return NotFound();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var balance = await db.LeaveBalances.FirstOrDefaultAsync(row =>
                row.EmployeeId == employeeId && row.Year == year && row.Unit == unit, ct);
            if (balance is null)
            {
                balance = new() { EmployeeId = employeeId, Year = year, Unit = unit };
                db.LeaveBalances.Add(balance);
            }
            if (granted < balance.Used)
                TempData["Error"] = "Số được cấp phải bằng hoặc lớn hơn số đã dùng.";
            else
            {
                if (balance.Id == 0 || balance.Granted != granted.Value)
                {
                    var previous = balance.Granted;
                    balance.Granted = granted.Value;
                    db.WorkRequestHistory.Add(new() { LeaveBalance = balance, ActorId = actor, Action = "Điều chỉnh số dư",
                        Note = reason.Trim(), Changes = JsonSerializer.Serialize(new { Before = previous, After = balance.Granted }),
                        At = DateTimeOffset.UtcNow });
                    await db.SaveChangesAsync(ct);
                }
                await transaction.CommitAsync(ct);
                TempData["Success"] = "Đã lưu số dư phép.";
            }
        }
        catch (Exception error) when (IsWriteConflict(error))
        { TempData["Error"] = "Số dư vừa thay đổi. Kiểm tra rồi thử lại."; }
        return RedirectToAction(nameof(Balances), new { employeeId });
    }

    public static string UnitName(RequestUnit unit) => unit switch
    { RequestUnit.Hour => "Giờ", RequestUnit.Day => "Ngày", _ => "Công" };
    public sealed record BalanceEmployee(int Id, string Code, string Name);
}
