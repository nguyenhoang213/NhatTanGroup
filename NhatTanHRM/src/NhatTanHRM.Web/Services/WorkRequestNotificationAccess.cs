using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed class WorkRequestNotificationAccess(PermissionService permissions)
{
    public static string Module(WorkRequestKind kind)
    => kind switch
    {
        WorkRequestKind.Leave => "Leave",

        WorkRequestKind.Overtime => "Overtime",

        WorkRequestKind.AttendanceExplanation
            => "AttendanceExplanation",

        _ => throw new ArgumentOutOfRangeException(
            nameof(kind))
    };

    public async Task<bool> CanReviewAsync(string userId, int? reviewerEmployeeId, WorkRequestKind kind,
        PermissionResource target, CancellationToken ct)
    {
        var module = Module(kind);
        var view = await permissions.GetScopeAsync(userId, $"{module}.View", ct);
        var approve = await permissions.GetScopeAsync(userId, $"{module}.Approve", ct);
        var reject = await permissions.GetScopeAsync(userId, $"{module}.Reject", ct);
        return CanReview(view, approve, reject, reviewerEmployeeId, target);
    }

    public async Task<bool> CanPushReviewAsync(string userId, int? reviewerEmployeeId, WorkRequestKind kind,
        PermissionResource target, CancellationToken ct)
    {
        var module = Module(kind);
        var view = await permissions.GetScopeAsync(userId, $"{module}.View", ct);
        var approve = await permissions.GetScopeAsync(userId, $"{module}.Approve", ct);
        var reject = await permissions.GetScopeAsync(userId, $"{module}.Reject", ct);
        var subscribe = await permissions.GetScopeAsync(userId, "Notifications.Subscribe", ct);
        return CanPushReview(view, approve, reject, subscribe, reviewerEmployeeId, target);
    }

    public Task<bool> CanPushResultAsync(string userId, PermissionResource target, CancellationToken ct) =>
        permissions.AllowsAsync(userId, "Notifications.Subscribe", target, ct);

    public static bool CanReview(PermissionScopeSnapshot? view, PermissionScopeSnapshot? approve,
        PermissionScopeSnapshot? reject, int? reviewerEmployeeId, PermissionResource target) =>
        reviewerEmployeeId != target.EmployeeId &&
        Allows(view, target) && (Allows(approve, target) || Allows(reject, target));

    public static bool CanPushReview(PermissionScopeSnapshot? view, PermissionScopeSnapshot? approve,
        PermissionScopeSnapshot? reject, PermissionScopeSnapshot? subscribe, int? reviewerEmployeeId,
        PermissionResource target) =>
        CanReview(view, approve, reject, reviewerEmployeeId, target) &&
        // Subscribe is a personal permission of the recipient, not of the requester.
        Allows(subscribe, new PermissionResource(reviewerEmployeeId, subscribe?.OwnBranchId, subscribe?.OwnDepartmentId));

    private static bool Allows(PermissionScopeSnapshot? scope, PermissionResource target) =>
        scope is not null && scope.Allows(scope.EmployeeId, target.BranchId, target.DepartmentId, target.EmployeeId);
}
