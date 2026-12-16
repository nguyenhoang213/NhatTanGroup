using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
public sealed class ManagedAttendanceController(ApplicationDbContext db, PermissionService permissions,
    PersonalAttendanceReport report, AttendancePunchEditor punchEditor) : Controller
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    private const string ViewPermission = "ManagedAttendance.View";

    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, int? branchId, string? keyword,
        int page = 1, CancellationToken ct = default)
    {
        var scope = await Scope(ct);
        if (scope is null || !HasAnyAccess(scope)) return Forbid();
        var selected = SelectedMonth(year, month);
        if (selected is null || page is < 1 or > 1_000_000 || branchId is <= 0 || keyword?.Length > 100) return BadRequest();
        if (branchId.HasValue && !scope.Company && !scope.BranchIds.Contains(branchId.Value)) return Forbid();
        var start = selected.Value;
        var end = start.AddMonths(1);
        var first = start.AddDays(-6);
        var endDate = end.AddDays(6);
        var from = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), Vietnam).ToUniversalTime();
        var to = new DateTimeOffset(endDate.ToDateTime(TimeOnly.MinValue), Vietnam).ToUniversalTime();
        var monthFrom = new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), Vietnam).ToUniversalTime();
        var monthTo = new DateTimeOffset(end.ToDateTime(TimeOnly.MinValue), Vietnam).ToUniversalTime();
        var people = VisibleEmployees(scope);
        if (branchId.HasValue) people = people.Where(row => row.BranchID == branchId.Value);
        var search = keyword?.Trim();
        if (!string.IsNullOrEmpty(search))
            people = people.Where(row => row.EmployeeCode.Contains(search) ||
                (row.LastName + " " + row.FirstName).Contains(search));
        var total = await people.CountAsync(ct);
        var rows = await people.OrderBy(row => row.Branch == null || row.Branch.SortOrder <= 0 ? int.MaxValue : row.Branch.SortOrder).ThenBy(row => row.BranchID).ThenBy(row => row.EmployeeCode)
            .Skip((page - 1) * ManagedAttendanceViewModel.PageSize)
            .Take(ManagedAttendanceViewModel.PageSize)
            .Select(row => new { row.EmployeeID, row.EmployeeCode, row.FirstName, row.LastName, row.BranchID, row.DepartmentID,
                BranchName = row.Branch == null ? "Chưa phân chi nhánh" : row.Branch.BranchName })
            .ToListAsync(ct);
        var ids = rows.Select(row => row.EmployeeID).ToArray();
        var deviceMappings = await db.AttendanceDeviceEmployeeMappings.AsNoTracking()
            .Where(row => row.State!="Cleared" && ids.Contains(row.EmployeeId) && db.AttendanceDevices.Any(device => device.Id == row.DeviceId &&
                (scope.Company || device.BranchId.HasValue && scope.BranchIds.Contains(device.BranchId.Value))))
            .Select(row => new { row.EmployeeId, row.DeviceId, row.DeviceEmployeeCode, row.State,
                DeviceName = db.AttendanceDevices.Where(device => device.Id == row.DeviceId).Select(device => device.Name).First() })
            .ToListAsync(ct);
        var deviceIds = deviceMappings.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key,
            group => group.GroupBy(row => new { row.DeviceEmployeeCode, Verified = row.State == "UserVerified" })
                .OrderBy(item => item.Key.DeviceEmployeeCode)
                .Select(item => new ManagedAttendanceDeviceId(item.Key.DeviceEmployeeCode,
                    string.Join(", ", item.Select(row => row.DeviceName).Distinct().Order()),
                    item.Select(row => row.DeviceId).Distinct().Count(), item.Key.Verified)).ToArray());
        var now = DateTimeOffset.UtcNow;
        var commonMappings = await db.AttendanceEmployeeMappings.AsNoTracking()
            .Where(row => ids.Contains(row.EmployeeId) && row.IsActive && row.EffectiveFrom <= now &&
                (row.EffectiveTo == null || row.EffectiveTo > now))
            .Select(row => new { row.EmployeeId, row.DeviceEmployeeCode }).ToListAsync(ct);
        var commonIds = commonMappings.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key,
            group => group.Select(row => row.DeviceEmployeeCode).Distinct().Order()
                .Select(code => new ManagedAttendanceDeviceId(code, "ID chung · chưa xác minh theo máy", 0, false)).ToArray());
        var punchRows = await db.AttendanceEvents.AsNoTracking()
            .Where(row => row.EmployeeId.HasValue && ids.Contains(row.EmployeeId.Value) &&
                row.Kind == AttendanceEventKind.Punch &&
                (row.Status == AttendanceEventStatus.Mapped || row.Status == AttendanceEventStatus.Recorded) &&
                row.OccurredAt >= from && row.OccurredAt < to)
            .Select(row => new { Id = row.EmployeeId!.Value, At = row.OccurredAt!.Value }).ToListAsync(ct);
        var punches = punchRows.GroupBy(row => row.Id).ToDictionary(group => group.Key,
            group => group.Select(row => row.At).ToArray());
        var scheduleRows = await db.WorkSchedules.AsNoTracking()
            .Where(row => ids.Contains(row.EmployeeId) && row.WorkDate < endDate &&
                (row.WorkDate >= first || !row.IsDayOff && row.Configuration != null && row.Configuration.Contains(WorkScheduleRules.DispatchJson)) &&
                (row.Status == WorkScheduleStatus.Published || row.Status == WorkScheduleStatus.Locked))
            .ToListAsync(ct);
        scheduleRows.RemoveAll(row => row.WorkDate < first && !WorkScheduleRules.Intersects(row, first, endDate.AddDays(-1)));
        var schedules = scheduleRows.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key,
            group => group.ToArray());
        var leaveRows = await db.WorkRequests.AsNoTracking()
            .Where(row => ids.Contains(row.EmployeeId) && row.Kind == WorkRequestKind.Leave &&
                row.Status == WorkRequestStatus.Approved &&
                row.StartsAt < endDate.ToDateTime(TimeOnly.MinValue) &&
                row.EndsAt >= first.ToDateTime(TimeOnly.MinValue))
            .Select(row => new { row.EmployeeId, row.StartsAt, row.EndsAt, row.PaidLeave }).ToListAsync(ct);
        var leaves = leaveRows.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key,
            group => group.Select(row => (row.StartsAt, row.EndsAt)).ToArray());
        var paidLeaves = leaveRows.Where(row => row.PaidLeave).GroupBy(row => row.EmployeeId)
            .ToDictionary(group => group.Key, group => group.Select(row => (row.StartsAt, row.EndsAt)).ToArray());
        var branches = await db.Branches.AsNoTracking()
            .Where(row => scope.Company || scope.BranchIds.Contains(row.BranchId))
            .InDisplayOrder()
            .Select(row => new ManagedAttendanceBranch(row.BranchId, row.BranchName)).ToListAsync(ct);
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var employeeScope = await permissions.GetScopeAsync(actorId, "Employees.View", ct);
        var biometricScope = await permissions.GetScopeAsync(actorId, "Biometrics.View", ct);
        var employees = rows.Select(row =>
        {
            var employeePunches = punches.GetValueOrDefault(row.EmployeeID) ?? [];
            var employeeSchedules = schedules.GetValueOrDefault(row.EmployeeID) ?? [];
            var shifts = PersonalAttendanceCalculator.Calculate(employeeSchedules, employeePunches,
                leaves.GetValueOrDefault(row.EmployeeID) ?? [],
                approvedPaidLeave: paidLeaves.GetValueOrDefault(row.EmployeeID) ?? []);
            var metrics = AttendanceMetrics.FromShifts(shifts, start, end);
            return new ManagedAttendanceEmployee(row.EmployeeID, row.EmployeeCode,
                row.LastName + " " + row.FirstName, row.BranchName,
                employeePunches.Count(value => value >= monthFrom && value < monthTo),
                employeeSchedules.Count(value => !value.IsDayOff && value.WorkDate >= start && value.WorkDate < end),
                metrics.LateDays, metrics.LateArrivalMinutes, metrics.LateDepartureMinutes)
            {
                DeviceIds = deviceIds.GetValueOrDefault(row.EmployeeID) ?? commonIds.GetValueOrDefault(row.EmployeeID) ?? [],
                CanViewBiometrics = employeeScope?.Allows(employeeScope.EmployeeId, row.BranchID, row.DepartmentID, row.EmployeeID) == true &&
                    biometricScope?.Allows(biometricScope.EmployeeId, row.BranchID, row.DepartmentID, row.EmployeeID) == true
            };
        }).ToList();
        return View(new ManagedAttendanceViewModel(start, search, branchId, branches, employees,
            page, total, scope.Company));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int employeeId, int? year, int? month, CancellationToken ct)
    {
        var scope = await Scope(ct);
        if (scope is null || !HasAnyAccess(scope)) return Forbid();
        var selected = SelectedMonth(year, month);
        if (selected is null || employeeId <= 0) return BadRequest();
        var employee = await db.Employees.AsNoTracking().Where(row => row.EmployeeID == employeeId)
            .Select(row => new { row.EmployeeID, row.EmployeeCode, row.FirstName, row.LastName,
                row.BranchID, row.DepartmentID }).SingleOrDefaultAsync(ct);
        if (employee is null) return NotFound();
        if (!scope.Allows(scope.EmployeeId, employee.BranchID, employee.DepartmentID, employee.EmployeeID)) return Forbid();
        ViewData["ManagedAttendanceEmployee"] = employee.EmployeeCode + " · " + employee.LastName + " " + employee.FirstName;
        ViewData["ManagedAttendanceEmployeeId"] = employeeId;
        ViewData["CanEditReceivedPunch"] = await punchEditor.IsAdministratorAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        var model = await report.BuildAsync(employeeId, selected.Value, ct);
        return Request.Headers["X-Attendance-Refresh"] == "1" ? PartialView("~/Views/PersonalAttendance/Index.cshtml", model)
            : View("~/Views/PersonalAttendance/Index.cshtml", model);
    }

    [HttpGet]
    public async Task<IActionResult> EditPunch(long id, int employeeId, CancellationToken ct)
    {
        try
        {
            return PartialView("_EditPunch", await punchEditor.FormAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, employeeId, ct));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException error) { return BadRequest(error.Message); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPunch(AttendancePunchEditModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest("Thời điểm chấm công không hợp lệ.");
        try
        {
            await punchEditor.SaveAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, model, ct);
            return Json(new { success = true });
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (RequestRuleException error) { return BadRequest(error.Message); }
        catch (DbUpdateConcurrencyException error) { return Conflict(error.Message); }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number == 1205)
        { return Conflict("Dữ liệu đang được xử lý. Hãy mở lại lượt chấm công và thử lại."); }
    }

    private async Task<PermissionScopeSnapshot?> Scope(CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return userId is null ? null : await permissions.GetScopeAsync(userId, ViewPermission, ct);
    }

    private static bool HasAnyAccess(PermissionScopeSnapshot scope) => scope.Company || scope.BranchIds.Count > 0;

    private IQueryable<Employee> VisibleEmployees(PermissionScopeSnapshot scope)
    {
        var query = db.Employees.AsNoTracking().AsQueryable();
        if (!scope.Company) query = query.Where(row => row.BranchID.HasValue && scope.BranchIds.Contains(row.BranchID.Value));
        return query;
    }

    private static DateOnly? SelectedMonth(int? year, int? month)
    {
        var today = DateTimeOffset.UtcNow.ToOffset(Vietnam);
        var y = year ?? today.Year;
        var m = month ?? today.Month;
        return y is < 1901 or > 9997 || m is < 1 or > 12 ? null : new DateOnly(y, m, 1);
    }
}
