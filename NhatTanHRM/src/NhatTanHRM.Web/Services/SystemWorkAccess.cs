using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public static class SystemWorkAccess
{
    public const string AdministratorEmployeeCode = "SYSADMIN";
    public static Task<bool> IsAdmin(ApplicationDbContext db, string? userId, CancellationToken ct) =>
        userId == null ? Task.FromResult(false) : new AuthorizationEngineV2(new RequestAuthorizationStoreV2(db)).IsSuperAdminAsync(userId, ct);

    // Global project discovery does not expose other people's private tasks.
    public static System.Linq.Expressions.Expression<Func<WorkTask,bool>> ReadPredicate(string userId) =>
        ReadPredicate(userId, Array.Empty<int?>().AsQueryable());

    private static System.Linq.Expressions.Expression<Func<WorkTask,bool>> ReadPredicate(string userId, IQueryable<int?> employees) => t =>
        !t.IsArchived && t.WorkspaceId != null && t.Workspace != null &&
        (t.Privacy == WorkTaskPrivacy.Public || t.Privacy == null && t.Visibility == WorkTaskVisibility.Shared ||
         t.CreatedByUserId == userId || t.CreatedByEmployeeId != null && employees.Contains(t.CreatedByEmployeeId));
    public static IQueryable<WorkTask> Readable(ApplicationDbContext db, string userId) =>
        db.WorkTasks.Where(ReadPredicate(userId, db.Users.Where(u => u.Id == userId && u.isActive &&
            u.Employee != null && u.Employee.isActive && (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow)).Select(u => u.EmployeeID)));
}
