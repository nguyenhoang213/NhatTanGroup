using System.Linq.Expressions;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Services.AuthorizationV2;

public enum PermissionSourceV2 { None, SuperAdmin, UserDeny, UserAllow, Role, Default }
public sealed record PermissionStateV2(string Code, PermissionCategoryV2 Category, bool IsActive,
    bool DefaultEligible, IReadOnlyList<string> Dependencies);
public sealed record AccountStateV2(string UserId, bool Active, DateTimeOffset? LockoutEnd,
    int RoleCount, bool RoleActive, bool VerifiedSuperAdmin, int? EmployeeId, bool EmployeeActive,
    int? BranchId, int? DepartmentId);
public sealed record AuthorizationStateV2(AccountStateV2 Account, ScopeSnapshotV2? Scope,
    IReadOnlyDictionary<string, PermissionStateV2> Permissions,
    IReadOnlySet<string> RoleGrants, IReadOnlySet<string> DefaultGrants,
    IReadOnlyDictionary<string, OverrideEffectV2> Overrides, long PolicyVersion);

public interface IAuthorizationStoreV2
{
    Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default);
}

public sealed record AuthorizationDecisionV2(bool Allowed, string Reason, PermissionSourceV2 Source,
    ScopeSnapshotV2? Scope, IReadOnlyList<string> RequiredPermissions, IReadOnlyList<string> MissingPermissions,
    long PolicyVersion)
{
    public PermissionCategoryV2? AccessPath { get; init; }
}
public sealed record AuthorizationResourceV2(int? EmployeeId = null, int? BranchId = null, int? DepartmentId = null);

public sealed record ScopeSnapshotV2(DataScopeV2 Kind, int? EmployeeId, int? BranchId, int? DepartmentId,
    IReadOnlySet<int> CustomBranches)
{
    public bool IsValid => Enum.IsDefined(Kind) && (Kind switch
    {
        DataScopeV2.All => CustomBranches.Count == 0,
        DataScopeV2.OwnBranch => EmployeeId is > 0 && BranchId is > 0 && CustomBranches.Count == 0,
        DataScopeV2.OwnDepartment => EmployeeId is > 0 && BranchId is > 0 && DepartmentId is > 0 && CustomBranches.Count == 0,
        DataScopeV2.Self => EmployeeId is > 0 && CustomBranches.Count == 0,
        DataScopeV2.CustomBranches => CustomBranches.Count > 0 && CustomBranches.All(id => id > 0),
        _ => false
    });

    public Expression<Func<T, bool>> Predicate<T>(Expression<Func<T, int?>> employee,
        Expression<Func<T, int?>> branch, Expression<Func<T, int?>> department)
    {
        if (!IsValid) return _ => false;
        var row = Expression.Parameter(typeof(T), "resource");
        Expression Body(Expression<Func<T, int?>> selector) =>
            new ReplaceParameter(selector.Parameters[0], row).Visit(selector.Body)!;
        Expression Equal(Expression left, int? value) => Expression.Equal(left, Expression.Constant(value, typeof(int?)));
        var employeeBody = Body(employee);
        var branchBody = Body(branch);
        var departmentBody = Body(department);
        Expression body = Kind switch
        {
            DataScopeV2.All => Expression.Constant(true),
            DataScopeV2.Self => Equal(employeeBody, EmployeeId),
            DataScopeV2.OwnBranch => Equal(branchBody, BranchId),
            DataScopeV2.OwnDepartment => Expression.AndAlso(Equal(branchBody, BranchId), Equal(departmentBody, DepartmentId)),
            DataScopeV2.CustomBranches => Expression.AndAlso(
                Expression.Property(branchBody, nameof(Nullable<int>.HasValue)),
                Expression.Call(typeof(Enumerable), nameof(Enumerable.Contains), [typeof(int)],
                    Expression.Constant(CustomBranches.Order().ToArray()),
                    Expression.Property(branchBody, nameof(Nullable<int>.Value)))),
            _ => Expression.Constant(false)
        };
        return Expression.Lambda<Func<T, bool>>(body, row);
    }

    public bool Allows(AuthorizationResourceV2 resource) => Predicate<AuthorizationResourceV2>(
        row => row.EmployeeId, row => row.BranchId, row => row.DepartmentId).Compile()(resource);

    private sealed class ReplaceParameter(ParameterExpression source, ParameterExpression target) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == source ? target : node;
    }
}

// Independent engine: no HttpContext, cookie, MVC filter, legacy PermissionService or device principal.
public sealed class AuthorizationEngineV2(IAuthorizationStoreV2 store, TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    internal void Invalidate(string userId)
    {
        if (store is RequestAuthorizationStoreV2 request) request.Invalidate(userId);
    }

    private bool Active(AccountStateV2 account) => account.Active &&
        (account.LockoutEnd is null || account.LockoutEnd <= clock.GetUtcNow());

    // System administration is a protected identity gate, never an assignable business permission.
    public async Task<bool> IsSuperAdminAsync(string userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return false;
        var state = await store.LoadAsync(userId, ct);
        return state is not null && state.Account.UserId == userId && Active(state.Account) &&
            state.Account.RoleCount == 1 && state.Account.RoleActive && state.Account.VerifiedSuperAdmin;
    }

    public async Task<AuthorizationDecisionV2> CheckAsync(string userId, string code, CancellationToken ct = default)
    {
        AuthorizationDecisionV2 Denied(string reason, long version = 0) =>
            new(false, reason, PermissionSourceV2.None, null, [code], [code], version)
            { AccessPath = PermissionCatalogV2.Find(code)?.Category };
        if (string.IsNullOrWhiteSpace(userId) || PermissionCatalogV2.Find(code) is null)
            return Denied("Tài khoản hoặc mã quyền chưa được đăng ký.");
        var state = await store.LoadAsync(userId, ct);
        if (state is null || state.Account.UserId != userId) return Denied("Không tìm thấy tài khoản.");
        var account = state.Account;
        if (!Active(account))
            return Denied("Tài khoản bị vô hiệu hóa hoặc đang bị khóa.", state.PolicyVersion);
        if (account.RoleCount != 1) return Denied("Tài khoản phải có đúng một vai trò.", state.PolicyVersion);
        if (account.VerifiedSuperAdmin && !account.RoleActive)
            return Denied("Vai trò SuperAdmin không hoạt động.", state.PolicyVersion);
        if (!state.Permissions.TryGetValue(code, out var permission) || !permission.IsActive)
            return Denied("Quyền không hoạt động hoặc chưa có trong cấu hình phân quyền.", state.PolicyVersion);
        var catalog = PermissionCatalogV2.Find(code)!;
        if (permission.Category != catalog.Category) return Denied("Danh mục quyền không khớp.", state.PolicyVersion);
        if (!account.VerifiedSuperAdmin && state.Scope?.IsValid != true)
            return Denied("Phạm vi tài khoản chưa hợp lệ.", state.PolicyVersion);
        var employeeRequired = permission.Category == PermissionCategoryV2.Personal &&
            !code.StartsWith("PersonalDashboard.", StringComparison.Ordinal) &&
            !code.StartsWith("PersonalNotifications.", StringComparison.Ordinal);
        if (employeeRequired && (!account.EmployeeActive || account.EmployeeId is not > 0))
            return Denied("Chức năng cần nhân viên đang hoạt động.", state.PolicyVersion);
        var required = new HashSet<string>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var invalid = false;
        void Visit(string current)
        {
            if (visiting.Contains(current)) { invalid = true; return; }
            if (required.Contains(current)) return;
            if (!state.Permissions.TryGetValue(current, out var item) || !item.IsActive ||
                PermissionCatalogV2.Find(current) is not { } definition || item.Category != definition.Category ||
                item.Category != permission.Category) { invalid = true; return; }
            visiting.Add(current);
            foreach (var dependency in item.Dependencies.Concat(definition.Dependencies).Distinct(StringComparer.Ordinal)) Visit(dependency);
            visiting.Remove(current);
            required.Add(current);
        }
        Visit(code);
        if (invalid) return Denied("Dependency quyền không hợp lệ hoặc có chu kỳ.", state.PolicyVersion);
        PermissionSourceV2 Source(string current)
        {
            if (account.VerifiedSuperAdmin) return PermissionSourceV2.SuperAdmin;
            if (state.Overrides.TryGetValue(current, out var effect)) return effect switch
            {
                OverrideEffectV2.Deny => PermissionSourceV2.UserDeny,
                OverrideEffectV2.Allow => PermissionSourceV2.UserAllow,
                _ => PermissionSourceV2.None
            };
            if (account.RoleActive && state.RoleGrants.Contains(current)) return PermissionSourceV2.Role;
            if (account.EmployeeActive && account.EmployeeId is > 0 && state.Permissions[current].DefaultEligible &&
                state.DefaultGrants.Contains(current)) return PermissionSourceV2.Default;
            return PermissionSourceV2.None;
        }
        var missing = required.Where(current => Source(current) is PermissionSourceV2.None or PermissionSourceV2.UserDeny).Order().ToArray();
        var source = missing.Length == 0 ? Source(code) : missing.Any(current => Source(current) == PermissionSourceV2.UserDeny)
            ? PermissionSourceV2.UserDeny : PermissionSourceV2.None;
        var scope = account.VerifiedSuperAdmin
            ? new ScopeSnapshotV2(DataScopeV2.All, account.EmployeeId, account.BranchId, account.DepartmentId, new HashSet<int>())
            : state.Scope;
        // A personal code never becomes company-wide merely because the account has All scope.
        if (permission.Category == PermissionCategoryV2.Personal)
            scope = new(DataScopeV2.Self, account.EmployeeId, account.BranchId, account.DepartmentId, new HashSet<int>());
        return new(missing.Length == 0, missing.Length == 0 ? "Được cấp quyền." : "Thiếu quyền bắt buộc.",
            source, missing.Length == 0 ? scope : null, required.Order().ToArray(), missing, state.PolicyVersion)
            { AccessPath = permission.Category };
    }

    public async Task<AuthorizationDecisionV2> AuthorizeAsync(string userId, string code,
        AuthorizationResourceV2 resource, CancellationToken ct = default)
    {
        var decision = await CheckAsync(userId, code, ct);
        return decision.Allowed && decision.Scope?.Allows(resource) != true
            ? decision with { Allowed = false, Reason = "Bản ghi ngoài phạm vi dữ liệu." } : decision;
    }

    public async Task<IQueryable<T>> FilterAsync<T>(IQueryable<T> query, string userId, string code,
        Expression<Func<T, int?>> employee, Expression<Func<T, int?>> branch,
        Expression<Func<T, int?>> department, CancellationToken ct = default)
    {
        var decision = await CheckAsync(userId, code, ct);
        return decision.Allowed && decision.Scope is { } scope
            ? query.Where(scope.Predicate(employee, branch, department)) : query.Where(_ => false);
    }
}
