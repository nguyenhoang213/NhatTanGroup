using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Services.AuthorizationV2;

public sealed class EfAuthorizationStoreV2(ApplicationDbContext db) : IAuthorizationStoreV2
{
    public async Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default)
    {
        // Prevent a decision assembled from different versions of grants/denies/scope.
        await using var transaction = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        var user = await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.isActive, u.LockoutEnd, u.EmployeeID,
                EmployeeActive = u.Employee != null && u.Employee.isActive,
                BranchId = u.Employee == null ? null : u.Employee.BranchID,
                DepartmentId = u.Employee == null ? null : u.Employee.DepartmentID }).SingleOrDefaultAsync(ct);
        if (user is null) return null;
        var roles = await (from link in db.UserRoles.AsNoTracking()
            join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id
            where link.UserId == userId
            select new { role.Id, role.NormalizedName,
                Active = !db.RoleMetadata.Any(m => m.RoleId == role.Id && !m.IsActive) }).ToListAsync(ct);
        var roleId = roles.Count == 1 ? roles[0].Id : null;
        var verifiedSuper = roles.Count == 1 && roles[0].NormalizedName == "SUPERADMIN" && roles[0].Active &&
            await db.AuthV2SuperAdmin.AsNoTracking().AnyAsync(s => s.Slot == 1 && s.UserId == userId, ct) &&
            await (from link in db.UserRoles join role in db.Roles on link.RoleId equals role.Id
                   where role.NormalizedName == "SUPERADMIN" select link.UserId).CountAsync(ct) == 1;
        var permissions = await db.AuthV2Permissions.AsNoTracking().ToListAsync(ct);
        var dependencies = await db.AuthV2PermissionDependencies.AsNoTracking().ToListAsync(ct);
        var codesById = permissions.ToDictionary(p => p.Id, p => p.Code);
        var catalog = permissions.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code, p.Category,
            p.IsActive && p.CodeNormalized == p.Code.ToUpperInvariant(), p.DefaultEligible,
            dependencies.Where(d => d.PermissionId == p.Id).Select(d => codesById.GetValueOrDefault(d.RequiredPermissionId, "")).ToArray()), StringComparer.Ordinal);
        var roleGrants = roleId is null ? [] : await db.AuthV2RoleGrants.AsNoTracking()
            .Where(g => g.RoleId == roleId).Select(g => g.PermissionId).ToArrayAsync(ct);
        var defaults = await db.DefaultPermissions.AsNoTracking().Select(g => g.PermissionId).ToArrayAsync(ct);
        var overrides = await db.AuthV2UserOverrides.AsNoTracking().Where(g => g.UserId == userId).ToListAsync(ct);
        var scope = await db.AuthV2UserScopes.AsNoTracking().Include(s => s.Branches)
            .SingleOrDefaultAsync(s => s.UserId == userId, ct);
        var stateScope = scope is null ? null : new ScopeSnapshotV2(scope.Kind,
            user.EmployeeActive ? user.EmployeeID : null, user.EmployeeActive ? user.BranchId : null,
            user.EmployeeActive ? user.DepartmentId : null, scope.Branches.Select(b => b.BranchId).ToHashSet());
        return new(new(user.Id, user.isActive, user.LockoutEnd, roles.Count, roles.Count == 1 && roles[0].Active,
                verifiedSuper, user.EmployeeID, user.EmployeeActive, user.BranchId, user.DepartmentId), stateScope, catalog,
            roleGrants.Select(id => codesById.GetValueOrDefault(id, "")).ToHashSet(StringComparer.Ordinal),
            defaults.Select(id => codesById.GetValueOrDefault(id, "")).ToHashSet(StringComparer.Ordinal),
            overrides.ToDictionary(g => codesById.GetValueOrDefault(g.PermissionId, ""), g => g.Effect, StringComparer.Ordinal),
            await db.AuthV2PolicyState.AsNoTracking().Where(p => p.Slot == 1).Select(p => p.Version).SingleOrDefaultAsync(ct));
    }
}
