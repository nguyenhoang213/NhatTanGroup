using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Shared;

// Test-only transport through the real V2 engine; never synthesize V1 allow/deny sets.
internal static class AuthorizationV2ScopeFixture
{
    public static PermissionScopeSnapshot Grant(DataScopeV2 kind, int employee = 20, int branch = 7,
        int department = 3, int[]? branches = null, bool userAllow = false, string permission = "Schedules.View") =>
        Decide(new(kind, employee, branch, department, (branches ?? []).ToHashSet()),
            userAllow ? OverrideEffectV2.Allow : null, permission)!;

    public static PermissionScopeSnapshot? Deny(PermissionScopeSnapshot previous) =>
        Decide(previous.V2Scope!, OverrideEffectV2.Deny);

    private static PermissionScopeSnapshot? Decide(ScopeSnapshotV2 scope, OverrideEffectV2? effect, string code = "Schedules.View")
    {
        var permission = PermissionCatalogV2.Find(code)!;
        var state = new AuthorizationStateV2(new("fixture", true, null, 1, true, false,
            scope.EmployeeId, true, scope.BranchId, scope.DepartmentId), scope,
            new Dictionary<string, PermissionStateV2> { [code] = new(code, permission.Category, true, false, []) },
            new HashSet<string> { code }, new HashSet<string>(),
            effect.HasValue ? new Dictionary<string, OverrideEffectV2> { [code] = effect.Value } : new(), 1);
        var decision = new AuthorizationEngineV2(new Store(state)).CheckAsync("fixture", code).GetAwaiter().GetResult();
        var expected = effect switch { OverrideEffectV2.Deny => PermissionSourceV2.UserDeny,
            OverrideEffectV2.Allow => PermissionSourceV2.UserAllow, _ => PermissionSourceV2.Role };
        if (decision.Source != expected || decision.Allowed != (effect != OverrideEffectV2.Deny))
            throw new InvalidOperationException("V2 fixture must prove the actual grant/deny source.");
        if (!decision.Allowed) return null;
        return new(scope.Kind == DataScopeV2.All, scope.Kind == DataScopeV2.Self, scope.CustomBranches,
            new HashSet<int>(), false, false, new HashSet<int>(), new HashSet<int>())
        { V2Scope = decision.Scope, EmployeeId = scope.EmployeeId, OwnBranchId = scope.BranchId, OwnDepartmentId = scope.DepartmentId };
    }

    private sealed class Store(AuthorizationStateV2 state) : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(state);
    }
}
