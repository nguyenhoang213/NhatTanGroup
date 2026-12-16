using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Services.AuthorizationV2;

// Audited V2 administration and guarded workflow synchronization; never called by startup.
public sealed partial class AuthorizationConfigurationV2(ApplicationDbContext db, AuthorizationEngineV2 engine,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    public Task SetDefaultsAsync(string actorId, IReadOnlyCollection<string> codes, string reason, CancellationToken ct = default, long? expectedVersion = null) =>
        ChangeAsync(actorId, "Defaults", reason, async () =>
        {
            var ids = await PermissionIds(codes, true, ct);
            var rows = await db.DefaultPermissions.ToListAsync(ct);
            var before = rows.Select(r => r.PermissionId).Order().ToArray();
            db.DefaultPermissions.RemoveRange(rows.Where(r => !ids.Contains(r.PermissionId)));
            foreach (var id in ids.Except(rows.Select(r => r.PermissionId)))
                db.DefaultPermissions.Add(new() { PermissionId = id, ActorUserId = actorId, UpdatedAt = clock.GetUtcNow() });
            return ((object)before, (object)ids.Order().ToArray());
        }, ct, expectedVersion);

    public Task SetRoleGrantsAsync(string actorId, string roleId, IReadOnlyCollection<string> codes,
        string reason, CancellationToken ct = default, long? expectedVersion = null) => ChangeAsync(actorId, $"Role:{roleId}", reason, async () =>
    {
        if (!await db.Roles.AnyAsync(r => r.Id == roleId && r.NormalizedName != "SUPERADMIN", ct))
            throw new InvalidOperationException("Vai trò không tồn tại hoặc là vai trò SuperAdmin cố định.");
        var ids = await PermissionIds(codes, false, ct);
        var rows = await db.AuthV2RoleGrants.Where(g => g.RoleId == roleId).ToListAsync(ct);
        var before = rows.Select(r => r.PermissionId).Order().ToArray();
        db.AuthV2RoleGrants.RemoveRange(rows.Where(r => !ids.Contains(r.PermissionId)));
        foreach (var id in ids.Except(rows.Select(r => r.PermissionId)))
            db.AuthV2RoleGrants.Add(new() { RoleId = roleId, PermissionId = id, ActorUserId = actorId, UpdatedAt = clock.GetUtcNow() });
        return ((object)before, (object)ids.Order().ToArray());
    }, ct, expectedVersion);

    public Task SetOverridesAsync(string actorId, string userId, IReadOnlyDictionary<string, OverrideEffectV2> overrides,
        string reason, CancellationToken ct = default, long? expectedVersion = null) => ChangeAsync(actorId, $"Overrides:{userId}", reason, async () =>
    {
        await ValidateTarget(userId, ct);
        if (overrides.Values.Any(effect => !Enum.IsDefined(effect)))
            throw new InvalidOperationException("Allow/Deny không hợp lệ.");
        await PermissionIds(overrides.Keys.ToArray(), false, ct);
        var permissions = await db.AuthV2Permissions.Where(p => overrides.Keys.Contains(p.Code)).ToDictionaryAsync(p => p.Code, p => p.Id, ct);
        var effects = overrides.ToDictionary(p => permissions[p.Key], p => p.Value);
        var rows = await db.AuthV2UserOverrides.Where(g => g.UserId == userId).ToListAsync(ct);
        var before = rows.Select(r => new { r.PermissionId, r.Effect }).OrderBy(r => r.PermissionId).ToArray();
        db.AuthV2UserOverrides.RemoveRange(rows.Where(r => !effects.ContainsKey(r.PermissionId)));
        foreach (var pair in effects)
        {
            var row = rows.SingleOrDefault(r => r.PermissionId == pair.Key);
            if (row is null) { row = new() { UserId = userId, PermissionId = pair.Key }; db.AuthV2UserOverrides.Add(row); }
            row.Effect = pair.Value; row.ActorUserId = actorId; row.Reason = reason; row.UpdatedAt = clock.GetUtcNow();
        }
        return ((object)before, (object)effects.OrderBy(p => p.Key).ToArray());
    }, ct, expectedVersion);

    public Task SetScopeAsync(string actorId, string userId, DataScopeV2 kind, IReadOnlyCollection<int> branches,
        string reason, CancellationToken ct = default) => ChangeAsync(actorId, $"Scope:{userId}", reason, async () =>
    {
        await ValidateTarget(userId, ct);
        var employee = await db.Users.Where(u => u.Id == userId).Select(u => new
        {
            u.EmployeeID, Active = u.Employee != null && u.Employee.isActive,
            Branch = u.Employee == null ? null : u.Employee.BranchID,
            Department = u.Employee == null ? null : u.Employee.DepartmentID
        }).SingleAsync(ct);
        var selected = branches.ToHashSet();
        if (!new ScopeSnapshotV2(kind, employee.Active ? employee.EmployeeID : null,
                employee.Active ? employee.Branch : null, employee.Active ? employee.Department : null, selected).IsValid ||
            await db.Branches.CountAsync(b => selected.Contains(b.BranchId), ct) != selected.Count)
            throw new InvalidOperationException("Phạm vi hoặc chi nhánh không hợp lệ.");
        var row = await db.AuthV2UserScopes.Include(s => s.Branches).SingleOrDefaultAsync(s => s.UserId == userId, ct);
        object? before = row is null ? null : new { row.Kind, Branches = row.Branches.Select(b => b.BranchId).Order().ToArray() };
        if (row is null) { row = new() { UserId = userId }; db.AuthV2UserScopes.Add(row); }
        foreach (var removed in row.Branches.Where(b => !selected.Contains(b.BranchId)).ToArray())
        { db.AuthV2UserScopeBranches.Remove(removed); row.Branches.Remove(removed); }
        foreach (var branch in selected.Except(row.Branches.Select(b => b.BranchId)))
            row.Branches.Add(new() { UserId = userId, BranchId = branch });
        row.Kind = kind; row.ActorUserId = actorId; row.UpdatedAt = clock.GetUtcNow();
        return ((object?)before, (object)new { Kind = kind, Branches = selected.Order().ToArray() });
    }, ct);

    private async Task<int[]> PermissionIds(IReadOnlyCollection<string> codes, bool forDefault, CancellationToken ct)
    {
        if (codes.Distinct(StringComparer.Ordinal).Count() != codes.Count || codes.Any(code => PermissionCatalogV2.Find(code) is null))
            throw new InvalidOperationException("Mã quyền không hợp lệ hoặc bị trùng.");
        var rows = await db.AuthV2Permissions.Where(p => codes.Contains(p.Code) && p.IsActive && (!forDefault || p.DefaultEligible)).ToListAsync(ct);
        if (rows.Count != codes.Count || rows.Any(p => !codes.Contains(p.Code) || p.CodeNormalized != p.Code.ToUpperInvariant()))
            throw new InvalidOperationException("Quyền không hoạt động hoặc không đủ điều kiện cấp.");
        return rows.Select(p => p.Id).ToArray();
    }

    // One account form is one audited transaction: membership, common scope and overrides cannot save partially.
    public Task SetAccountAsync(string actorId, string userId, string roleId, DataScopeV2 kind,
        IReadOnlyCollection<int> branches, IReadOnlyDictionary<string, OverrideEffectV2> overrides,
        string reason, long expectedVersion, CancellationToken ct = default) => ChangeAsync(actorId, $"Account:{userId}", reason, async () =>
    {
        await ValidateTarget(userId, ct);
        if (!await db.Roles.AnyAsync(r => r.Id == roleId && r.NormalizedName != "SUPERADMIN" &&
                !db.RoleMetadata.Any(m => m.RoleId == r.Id && !m.IsActive), ct))
            throw new InvalidOperationException("Chọn một vai trò đang hoạt động, không phải SuperAdmin.");
        if (overrides.Values.Any(v => !Enum.IsDefined(v))) throw new InvalidOperationException("Quyền cấp riêng hoặc từ chối không hợp lệ.");
        var permissionIds = await PermissionIds(overrides.Keys.ToArray(), false, ct);
        var codes = await db.AuthV2Permissions.Where(p => permissionIds.Contains(p.Id)).ToDictionaryAsync(p => p.Code, p => p.Id, ct);
        var user = await db.Users.Include(u => u.Employee).SingleAsync(u => u.Id == userId, ct);
        var selected = branches.ToHashSet();
        if (!new ScopeSnapshotV2(kind, user.Employee?.isActive == true ? user.EmployeeID : null,
                user.Employee?.isActive == true ? user.Employee.BranchID : null,
                user.Employee?.isActive == true ? user.Employee.DepartmentID : null, selected).IsValid ||
            await db.Branches.CountAsync(b => selected.Contains(b.BranchId), ct) != selected.Count)
            throw new InvalidOperationException("Phạm vi hoặc danh sách chi nhánh không hợp lệ.");
        var memberships = await db.UserRoles.Where(r => r.UserId == userId).ToListAsync(ct);
        var scope = await db.AuthV2UserScopes.Include(s => s.Branches).SingleOrDefaultAsync(s => s.UserId == userId, ct);
        var rows = await db.AuthV2UserOverrides.Where(o => o.UserId == userId).ToListAsync(ct);
        var before = new { Roles = memberships.Select(r => r.RoleId).Order().ToArray(), Scope = scope?.Kind,
            Branches = scope?.Branches.Select(b => b.BranchId).Order().ToArray(), Overrides = rows.Select(o => new { o.PermissionId, o.Effect }).OrderBy(o => o.PermissionId).ToArray() };
        if (memberships.Count == 1 && memberships[0].RoleId != roleId)
        {
            // One SQL update preserves the one-role unique index throughout the transition.
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE dbo.AspNetUserRoles SET RoleId={roleId} WHERE UserId={userId}", ct);
            db.Entry(memberships[0]).State = EntityState.Detached;
        }
        else
        {
            db.UserRoles.RemoveRange(memberships.Where(m => m.RoleId != roleId));
            if (!memberships.Any(m => m.RoleId == roleId)) db.UserRoles.Add(new() { UserId = userId, RoleId = roleId });
        }
        if (memberships.Count != 1 || memberships[0].RoleId != roleId) user.SecurityStamp = Guid.NewGuid().ToString();
        if (scope is null) { scope = new() { UserId = userId }; db.AuthV2UserScopes.Add(scope); }
        db.AuthV2UserScopeBranches.RemoveRange(scope.Branches.Where(b => !selected.Contains(b.BranchId)));
        foreach (var branch in selected.Except(scope.Branches.Select(b => b.BranchId))) scope.Branches.Add(new() { UserId = userId, BranchId = branch });
        scope.Kind = kind; scope.ActorUserId = actorId; scope.UpdatedAt = clock.GetUtcNow();
        var effects = overrides.ToDictionary(p => codes[p.Key], p => p.Value);
        db.AuthV2UserOverrides.RemoveRange(rows.Where(r => !effects.ContainsKey(r.PermissionId)));
        foreach (var (id, effect) in effects)
        {
            var row = rows.SingleOrDefault(r => r.PermissionId == id);
            if (row is null) { row = new() { UserId = userId, PermissionId = id }; db.AuthV2UserOverrides.Add(row); }
            row.Effect = effect; row.ActorUserId = actorId; row.UpdatedAt = clock.GetUtcNow(); row.Reason = reason;
        }
        return ((object)before, (object)new { RoleId = roleId, Scope = kind, Branches = selected.Order().ToArray(), Overrides = effects.OrderBy(e => e.Key).ToArray() });
    }, ct, expectedVersion);

    private async Task ValidateTarget(string userId, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.Id == userId, ct) ||
            await (from link in db.UserRoles join role in db.Roles on link.RoleId equals role.Id
                   where link.UserId == userId && role.NormalizedName == "SUPERADMIN" select link).AnyAsync(ct))
            throw new InvalidOperationException("Tài khoản đích không tồn tại hoặc là SuperAdmin cố định.");
    }

    private async Task ChangeAsync(string actorId, string key, string reason,
        Func<Task<(object? Before, object After)>> change, CancellationToken ct, long? expectedVersion = null)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            throw new InvalidOperationException("Cần lý do thay đổi từ 1 đến 1000 ký tự.");
        if (db.ChangeTracker.HasChanges() || db.Database.CurrentTransaction is not null)
            throw new InvalidOperationException("Cấu hình quyền cần một unit of work độc lập.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await db.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource=N'AuthorizationV2.Configuration', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=10000; IF @result<0 THROW 51081, 'Cannot serialize V2 configuration.', 1;", ct);
            if (!await engine.IsSuperAdminAsync(actorId, ct))
                throw new UnauthorizedAccessException("Chỉ SuperAdmin duy nhất được cấu hình phân quyền.");
            var currentVersion = await db.AuthV2PolicyState.Where(p => p.Slot == 1).Select(p => p.Version).SingleOrDefaultAsync(ct);
            if (expectedVersion.HasValue && expectedVersion.Value != currentVersion)
                throw new AuthorizationConfigurationConflictV2();
            var delta = await change();
            var policy = await db.AuthV2PolicyState.SingleOrDefaultAsync(p => p.Slot == 1, ct);
            if (policy is null) { policy = new() { Slot = 1, Version = 0 }; db.AuthV2PolicyState.Add(policy); }
            policy.Version = checked(policy.Version + 1); policy.ActorUserId = actorId; policy.UpdatedAt = clock.GetUtcNow();
            db.AuthV2AuditLogs.Add(new()
            {
                ActorUserId = actorId, EntityKey = key, Reason = reason,
                BeforeJson = JsonSerializer.Serialize(delta.Before), AfterJson = JsonSerializer.Serialize(delta.After),
                PolicyVersion = policy.Version, CreatedAt = clock.GetUtcNow()
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }
}

public sealed class AuthorizationConfigurationConflictV2() : InvalidOperationException("Cấu hình vừa được thay đổi. Tải lại trang trước khi lưu.");
