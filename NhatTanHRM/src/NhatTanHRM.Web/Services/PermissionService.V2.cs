using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public sealed partial class PermissionService
{
    private async Task<IReadOnlyList<EffectivePermission>> GetEffectiveV2Async(string user, CancellationToken ct)
    {
        var result = new List<EffectivePermission>();
        var engine = engineV2 ?? new AuthorizationEngineV2(new EfAuthorizationStoreV2(db));
        foreach (var permission in PermissionCatalogV2.All)
        {
            var decision = await engine.CheckAsync(user, permission.Code, ct);
            var scope = decision.Scope;
            result.Add(new(permission.Code, permission.Code.Split('.')[0], permission.Code,
                scope?.Kind switch { DataScopeV2.All => Models.PermissionScopeKind.Company, DataScopeV2.OwnBranch or DataScopeV2.CustomBranches => Models.PermissionScopeKind.Branch,
                    DataScopeV2.OwnDepartment => Models.PermissionScopeKind.Department, _ => Models.PermissionScopeKind.Self },
                scope?.BranchId, scope?.DepartmentId, decision.Allowed, decision.Source.ToString(), null));
        }
        return result;
    }
    // Compatibility signatures for existing business services. This branch never reads legacy grants or role scopes.
    private async Task<PermissionScopeSnapshot?> GetV2ScopeAsync(string userId, string code, CancellationToken ct)
    {
        var action = http.HttpContext?.Request.RouteValues["action"]?.ToString();
        code = code switch
        {
            "ApprovalWorkflows.Edit" when http.HttpContext?.Request.RouteValues["controller"]?.ToString() == "ApprovalInbox" => "ApprovalWorkflows.Reassign",
            "WorkTasks.Manage" => action == "DeleteTask" ? "WorkManagement.Delete" : "WorkManagement.View",
            "Profile.View" => "PersonalProfile.View", "Profile.Create" => "PersonalProfile.RequestChange",
            "Dashboard.View" => "PersonalDashboard.View",
            "WorkTasks.Groups" => "PersonalWorkGroups." + (action switch { "CreateGroup" => "Create", "UpdateGroup" or "MoveToGroup" => "Edit", "DeleteGroup" => "Delete", _ => "View" }),
            _ when code.StartsWith("Notifications.", StringComparison.Ordinal) => "Personal" + code,
            _ when code.StartsWith("WorkTasks.", StringComparison.Ordinal) && code != "WorkTasks.Assign" => "Personal" + code,
            _ => code
        };
        var decision = await (engineV2 ?? new AuthorizationEngineV2(new EfAuthorizationStoreV2(db))).CheckAsync(userId, code, ct);
        if (!decision.Allowed || decision.Scope is not { } scope) return null;
        return new(scope.Kind == DataScopeV2.All, scope.Kind == DataScopeV2.Self,
            scope.Kind == DataScopeV2.OwnBranch && scope.BranchId is int branch ? new HashSet<int> { branch } :
            scope.Kind == DataScopeV2.CustomBranches ? scope.CustomBranches : new HashSet<int>(),
            scope.Kind == DataScopeV2.OwnDepartment && scope.DepartmentId is int department ? new HashSet<int> { department } : new HashSet<int>(),
            false, false, new HashSet<int>(), new HashSet<int>())
        { EmployeeId = scope.EmployeeId, OwnBranchId = scope.BranchId, OwnDepartmentId = scope.DepartmentId, V2Scope = scope,
            SystemWorkObserver = code=="WorkManagement.View" && decision.Source==PermissionSourceV2.SuperAdmin && scope.EmployeeId==null };
    }
}
