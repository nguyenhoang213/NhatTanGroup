using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class SchedulePastEditAccess
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
    public static bool EntirelyPast(IEnumerable<WorkSchedulePlanner.Change> changes, DateOnly today)
    {
        var rows = changes.SelectMany(c => new[] { c.Before, c.After }).OfType<WorkSchedule>().ToArray();
        return rows.Length > 0 && rows.All(r => r.WorkDate < today && !WorkScheduleRules.Intersects(r, today, DateOnly.MaxValue));
    }

    public static async Task<bool> IsConfiguredLevel2(ApplicationDbContext db, string userId, int branchId, CancellationToken ct)
    {
        // Caller must also check View/Approve against the target branch with Authorization V2.
        using var metadata = db.SuspendAuthorizationScopeV2();
        return await db.ApprovalWorkflows.AsNoTracking().AnyAsync(w => w.IsActive && w.BranchId == branchId &&
            w.RequestTypeCode == ApprovalRequestTypes.WorkSchedule && w.EmployeeId == null && w.DepartmentId == null &&
            w.Steps.Any(s => s.StepOrder == 2 && s.Approvers.Any(a => db.Users.Any(u => u.Id == userId && u.EmployeeID == a.EmployeeId &&
                u.isActive && u.Employee != null && u.Employee.isActive && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow)))), ct);
    }

    public static async Task<bool> Allows(ApplicationDbContext db, PermissionService permissions, string userId, int branch,
        IEnumerable<WorkSchedulePlanner.Change> changes, CancellationToken ct) => EntirelyPast(changes, Today) &&
        await permissions.AllowsAsync(userId, "Schedules.View", new(BranchId: branch), ct) &&
        await permissions.AllowsAsync(userId, "Schedules.Approve", new(BranchId: branch), ct) &&
        await IsConfiguredLevel2(db, userId, branch, ct);
}
