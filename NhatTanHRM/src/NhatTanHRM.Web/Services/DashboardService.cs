using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed partial class DashboardService(
    ApplicationDbContext db, NotificationInbox inbox, ILogger<DashboardService> logger, PermissionService permissions)
{
    public async Task<DashboardViewModel?> GetAsync(ClaimsPrincipal user, int? branchId, CancellationToken token,
        bool includeManagement = false)
    {
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return null;
        var manageScope = await permissions.GetScopeAsync(userId, "Dashboard.Manage", token);
        // Trang chủ là endpoint cá nhân; số liệu quản lý chỉ hiển thị tại trang quản lý riêng.
        var canManage = includeManagement && manageScope is not null &&
            (manageScope.Company || manageScope.BranchIds.Count > 0 || manageScope.DepartmentIds.Count > 0);
        var companyScope = manageScope?.Company == true;
        var branchScope = companyScope ? null : manageScope?.BranchIds;
        var departmentScope = companyScope ? null : manageScope?.DepartmentIds;
        var personalRole = await PersonalSpaceAccess.EmployeeIdAsync(db, user, token) is not null;
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        DashboardManagement? management = null;
        if (canManage)
        {
            var branchesQuery = db.Branches.AsNoTracking();
            if (!companyScope)
                branchesQuery = branchesQuery.Where(branch => branchScope!.Contains(branch.BranchId) ||
                    departmentScope!.Count > 0 && db.Employees.Any(employee => employee.BranchID == branch.BranchId && employee.DepartmentID.HasValue && departmentScope.Contains(employee.DepartmentID.Value)));
            var branches = await branchesQuery.InDisplayOrder()
                .Select(b => new DashboardBranch(b.BranchId, b.BranchName)).ToListAsync(token);
            if (branchId.HasValue && branches.All(b => b.Id != branchId))
                return null;

            management = await GetManagementAsync(true, branchId, branches, now.Date, monday, token,
                companyScope ? null : branchScope, companyScope ? null : departmentScope);
        }

        var identityName = user.Identity?.Name ?? "Người dùng";
        DashboardPersonal? personal = null;
        if (personalRole)
        {
            var profile = await db.Users.AsNoTracking().Where(u => u.Id == userId && u.Employee != null)
                .Select(u => new
                {
                    Id = u.Employee!.EmployeeID,
                    Name = u.Employee.LastName + " " + u.Employee.FirstName,
                    Branch = u.Employee.Branch == null ? null : u.Employee.Branch.BranchName,
                    Position = u.Employee.Position == null ? null : u.Employee.Position.PositionName
                }).SingleOrDefaultAsync(token);
            if (profile is not null)
            {
                identityName = profile.Name;
                personal = await GetPersonalAsync(userId, profile.Id, profile.Branch, profile.Position, monday, today, token);
            }
        }

        NotificationHeader? notifications = null;
        try
        {
            notifications = await inbox.GetHeaderAsync(user, false, token);
        }
        catch (SqlException ex) when (ex.Number == 208 &&
            (ex.Message.Contains("'Notifications'", StringComparison.OrdinalIgnoreCase) ||
             ex.Message.Contains("'dbo.Notifications'", StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogError(ex, "Thiếu bảng Notifications khi tải trang Tổng quan.");
        }

        return new DashboardViewModel(identityName, now, management, personal, personalRole, notifications);
    }

    private async Task<DashboardManagement> GetManagementAsync(bool canApprove, int? branchId,
        IReadOnlyList<DashboardBranch> branches, DateTime today, DateOnly monday, CancellationToken token,
        IReadOnlySet<int>? branchScope, IReadOnlySet<int>? departmentScope)
    {
        var employees = db.Employees.AsNoTracking();
        var contracts = db.EmployeeContracts.AsNoTracking();
        var requests = db.EmployeeChangeRequests.AsNoTracking();
        var employeesAllowed = await permissions.AllowsAsync("Employees.View", ct: token);
        var contractsAllowed = await permissions.AllowsAsync("Contracts.View", ct: token);
        var profileAllowed = await permissions.AllowsAsync("ProfileChanges.View", ct: token);
        if (!employeesAllowed) employees = employees.Where(_ => false);
        if (!contractsAllowed) contracts = contracts.Where(_ => false);
        if (!profileAllowed) requests = requests.Where(_ => false);
        if (branchId is int id)
        {
            employees = employees.Where(e => e.BranchID == id);
            contracts = contracts.Where(c => c.Employee.BranchID == id);
            requests = requests.Where(r => r.Employee.BranchID == id);
        }
        if (branchScope is not null || departmentScope is not null)
        {
            var allowedBranches = branchScope?.ToArray() ?? [];
            var allowedDepartments = departmentScope?.ToArray() ?? [];
            employees = employees.Where(e => e.BranchID.HasValue && allowedBranches.Contains(e.BranchID.Value) || e.DepartmentID.HasValue && allowedDepartments.Contains(e.DepartmentID.Value));
            contracts = contracts.Where(c => c.Employee.BranchID.HasValue && allowedBranches.Contains(c.Employee.BranchID.Value) || c.Employee.DepartmentID.HasValue && allowedDepartments.Contains(c.Employee.DepartmentID.Value));
            requests = requests.Where(r => r.Employee.BranchID.HasValue && allowedBranches.Contains(r.Employee.BranchID.Value) || r.Employee.DepartmentID.HasValue && allowedDepartments.Contains(r.Employee.DepartmentID.Value));
        }

        var employeeGroups = await employees.GroupBy(e => new
        {
            e.isActive, e.BranchID, Branch = e.Branch == null ? null : e.Branch.BranchName,
            BranchOrder = e.Branch == null || e.Branch.SortOrder <= 0 ? int.MaxValue : e.Branch.SortOrder,
            e.DepartmentID, Department = e.Department == null ? null : e.Department.DepartmentName
        }).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(token);
        var byBranch = employeeGroups.GroupBy(g => new { g.Key.BranchID, g.Key.Branch, g.Key.BranchOrder })
            .OrderBy(g => g.Key.BranchOrder).ThenBy(g => g.Key.BranchID)
            .Select(g => new DashboardBar(g.Key.Branch ?? "Chưa phân chi nhánh", g.Sum(row => row.Count))).ToArray();
        var byDepartment = employeeGroups.GroupBy(g => new { g.Key.DepartmentID, g.Key.Department })
            .Select(g => new DashboardBar(g.Key.Department ?? "Chưa phân phòng ban", g.Sum(row => row.Count)))
            .OrderByDescending(g => g.Count).ThenBy(g => g.Label).ToArray();
        var departmentCount = !employeesAllowed ? 0 : branchId.HasValue || branchScope is not null || departmentScope is not null
            ? employeeGroups.Select(g => g.Key.DepartmentID).Where(id => id.HasValue).Distinct().Count()
            : await db.Departments.AsNoTracking().CountAsync(token);

        var contractCounts = await contracts.GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Status, g => g.Count, token);
        var expiring = await contracts.ExpiringWithinWarningPeriod(today).CountAsync(token);
        var pending = await requests.CountAsync(r => r.Status == "Pending", token);
        var sunday = monday.AddDays(6);
        var schedulesAllowed = await permissions.AllowsAsync("Schedules.View", ct: token);
        var unscheduled = !schedulesAllowed ? 0 : await employees.CountAsync(e => e.isActive && e.BranchID != null &&
            !db.WorkSchedules.Any(s => s.EmployeeId == e.EmployeeID &&
                s.WorkDate >= monday && s.WorkDate <= sunday), token);

        IReadOnlyList<DashboardActivity> activity = [];
        if (schedulesAllowed && !branchId.HasValue && branchScope is null && departmentScope is null)
        {
            var recent = await db.AuditLogs.AsNoTracking().Where(log => log.EntityName == nameof(WorkSchedule))
                .OrderByDescending(log => log.AuditLogID).Take(4)
                .Select(log => new { log.Action, log.CreatedAt }).ToListAsync(token);
            activity = recent.Select(log => new DashboardActivity(log.Action switch
            {
                "assign" => "Phân ca", "edit" => "Chỉnh sửa lịch", "delete" => "Xóa lịch",
                "off" => "Đánh dấu ngày nghỉ", "copy" => "Sao chép lịch",
                "publish" => "Sắp xếp lịch", "lock" => "Khóa lịch", _ => "Điều chỉnh lịch"
            }, log.CreatedAt)).ToArray();
        }

        return new DashboardManagement(canApprove, branchId, branches, employeeGroups.Sum(g => g.Count),
            employeeGroups.Where(g => g.Key.isActive).Sum(g => g.Count), branchId.HasValue ? 1 : branches.Count,
            departmentCount, contractCounts.GetValueOrDefault(ContractStatus.Active), expiring,
            contractCounts.GetValueOrDefault(ContractStatus.Expired), pending, unscheduled, byBranch, byDepartment,
            contractCounts.OrderBy(g => g.Key).Select(g => new DashboardBar(g.Key.GetLabel(), g.Value)).ToArray(), activity);
    }

    private async Task<DashboardPersonal> GetPersonalAsync(
        string userId, int employeeId, string? branch, string? position, DateOnly monday, DateOnly today, CancellationToken token)
    {
        var schedules = db.WorkSchedules.AsNoTracking().Where(s => s.EmployeeId == employeeId &&
            (s.Status == WorkScheduleStatus.Published || s.Status == WorkScheduleStatus.Locked))
            .OrderBy(s => s.WorkDate).ThenBy(s => s.Id);
        var maySeeSchedule = await permissions.AllowsAsync("PersonalSchedule.View", ct: token);
        var earliest = monday.AddDays(-6);
        var sunday = monday.AddDays(6);
        var current = await schedules.Where(s => maySeeSchedule && s.WorkDate <= sunday &&
            (s.WorkDate >= earliest || !s.IsDayOff && s.Configuration!.Contains(WorkScheduleRules.DispatchJson)))
            .Select(s => new { s.WorkDate, s.IsDayOff, s.Configuration, Branch = s.Branch.BranchName }).ToListAsync(token);
        var parsed = current.Select(s => new
        {
            Schedule = new WorkSchedule { WorkDate = s.WorkDate, IsDayOff = s.IsDayOff, Configuration = s.Configuration },
            Shift = ProjectShift(s.WorkDate, s.Branch, s.IsDayOff, s.Configuration)
        }).ToArray();
        var week = Enumerable.Range(0, 7).Select(monday.AddDays)
            .Select(date => new DashboardDay(date, parsed.Where(s => s.Schedule.WorkDate <= date &&
                WorkScheduleRules.OccursOn(s.Schedule, date)).Select(s => s.Shift).ToArray())).ToArray();
        var upcoming = await schedules.Where(s => maySeeSchedule && s.WorkDate > today && !s.IsDayOff).Take(4)
            .Select(s => new { s.WorkDate, Branch = s.Branch.BranchName, s.Configuration }).ToListAsync(token);
        var requests = await PendingRequests(userId, employeeId, token);
        return new DashboardPersonal(branch, position, week,
            upcoming.Select(s => ProjectShift(s.WorkDate, s.Branch, false, s.Configuration)).ToArray(), requests);
    }

    private static DashboardShift ProjectShift(DateOnly date, string branch, bool off, string? configuration) =>
        new(date, branch, off ? null : ShiftRules.Read(configuration!));
}
