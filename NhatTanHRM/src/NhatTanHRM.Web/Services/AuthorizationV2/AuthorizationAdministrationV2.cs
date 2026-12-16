using NhatTanHRM.Services;
using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2;

public sealed partial class AuthorizationAdministrationV2(ApplicationDbContext db, AuthorizationConfigurationV2 configuration)
{
    public async Task<AuthorizationEditorV2?> EditorAsync(string mode, string? id = null, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var model = new AuthorizationEditorV2 { Mode = mode, TargetId = id ?? "", CanWrite = true,
            PolicyVersion = await db.AuthV2PolicyState.AsNoTracking().Where(p => p.Slot == 1).Select(p => p.Version).SingleOrDefaultAsync(ct) };
        var catalog = await db.AuthV2Permissions.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct);
        var selected = new HashSet<string>(StringComparer.Ordinal);
        AuthorizationStateV2? state = null;
        if (mode == "Defaults")
        {
            model.TargetName = "Quyền mặc định";
            selected = (await (from g in db.DefaultPermissions.AsNoTracking() join p in db.AuthV2Permissions on g.PermissionId equals p.Id select p.Code).ToArrayAsync(ct)).ToHashSet(StringComparer.Ordinal);
            model.AffectedAccounts = await db.Users.CountAsync(u => u.isActive && u.Employee != null && u.Employee.isActive, ct);
            catalog = catalog.Where(p => p.DefaultEligible).ToList();
        }
        else if (mode == "Role")
        {
            var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
            if (role is null) return null;
            model.Roles = await db.Roles.AsNoTracking().OrderBy(r => r.Name)
                .Select(r => new AuthorizationOptionV2(r.Id, r.Name ?? r.Id, !db.RoleMetadata.Any(m => m.RoleId == r.Id && !m.IsActive))).ToListAsync(ct);
            model.TargetName = role.Name ?? "Vai trò"; model.Protected = role.NormalizedName == "SUPERADMIN";
            model.AffectedAccounts = await db.UserRoles.CountAsync(r => r.RoleId == id, ct);
            selected = (await (from g in db.AuthV2RoleGrants.AsNoTracking() join p in db.AuthV2Permissions on g.PermissionId equals p.Id where g.RoleId == id select p.Code).ToArrayAsync(ct)).ToHashSet(StringComparer.Ordinal);
        }
        else
        {
            state = await new EfAuthorizationStoreV2(db).LoadAsync(id ?? "", ct);
            if (state is null) return null;
            model.PolicyVersion = state.PolicyVersion;
            model.TargetName = await db.Users.AsNoTracking().Where(u => u.Id == id).Select(u => u.UserName ?? u.Id).SingleAsync(ct);
            model.Protected = await (from ur in db.UserRoles.AsNoTracking() join role in db.Roles on ur.RoleId equals role.Id
                where ur.UserId == id && role.NormalizedName == "SUPERADMIN" select ur).AnyAsync(ct);
            var memberships = await db.UserRoles.AsNoTracking().Where(r => r.UserId == id).Select(r => r.RoleId).ToListAsync(ct);
            model.RoleId = memberships.Count == 1 ? memberships[0] : "";
            model.ScopeKind = state.Account.VerifiedSuperAdmin ? DataScopeV2.All : state.Scope?.Kind;
            model.ScopeDescription = AuthorizationAdministrationDisplayV2.Scope(model.ScopeKind);
            model.BranchIds = state.Scope?.CustomBranches.Order().ToList() ?? [];
            var roles = await db.Roles.AsNoTracking().OrderBy(r => r.Name).Select(r => new
            { r.Id, r.Name, Active = !db.RoleMetadata.Any(m => m.RoleId == r.Id && !m.IsActive), Super = r.NormalizedName == "SUPERADMIN" }).ToListAsync(ct);
            model.Roles = roles.Where(r => !r.Super || r.Id == model.RoleId).Select(r => new AuthorizationOptionV2(r.Id, r.Name ?? r.Id, r.Active && !r.Super)).ToList();
            model.Branches = await db.Branches.AsNoTracking().InDisplayOrder().Select(b => new AuthorizationOptionV2(b.BranchId.ToString(), b.BranchName, b.isActive)).ToListAsync(ct);
        }
        model.CanWrite &= !model.Protected && mode != "Preview" && model.PolicyVersion > 0;
        var engine = state is null ? null : new AuthorizationEngineV2(new SnapshotStore(state));
        foreach (var permission in catalog)
        {
            var decision = engine is null ? null : await engine.CheckAsync(id!, permission.Code, ct);
            var dependencies = PermissionCatalogV2.Find(permission.Code)?.Dependencies.ToArray() ?? [];
            var row = new AuthorizationPermissionRowV2
            {
                Index = model.Permissions.Count, Code = permission.Code, Module = permission.ModuleCode,
                ModuleName = AuthorizationAdministrationDisplayV2.Module(permission.ModuleCode),
                Group = AuthorizationAdministrationDisplayV2.Group(permission.ModuleCode, permission.Category),
                Action = AuthorizationAdministrationDisplayV2.Action(permission.ActionCode), Column = permission.ActionType,
                Selected = selected.Contains(permission.Code), Dependencies = dependencies,
                OverrideMode = state?.Overrides.TryGetValue(permission.Code, out var effect) == true ? (int)effect : 0,
                FromRole = state is not null && state.Account.RoleActive && state.RoleGrants.Contains(permission.Code),
                FromDefault = state is not null && state.Account.EmployeeActive && state.Account.EmployeeId is > 0 && permission.DefaultEligible && state.DefaultGrants.Contains(permission.Code),
                Allowed = decision?.Allowed ?? false, Source = decision is null ? "" : AuthorizationAdministrationDisplayV2.Source(decision.Source),
                Reason = decision?.Reason ?? "", Missing = decision?.MissingPermissions.ToArray() ?? [],
                Scope = decision is null ? "" : AuthorizationAdministrationDisplayV2.Scope(decision.Scope?.Kind)
            };
            if (engine is null && dependencies.Any(d => !selected.Contains(d))) row.Missing = dependencies.Where(d => !selected.Contains(d)).ToArray();
            model.Permissions.Add(row);
        }
        var key = mode == "Defaults" ? "Defaults" : mode == "Role" ? "Role:" + id : "Account:" + id;
        var accountMode = mode != "Defaults" && mode != "Role";
        model.Audit = await (from log in db.AuthV2AuditLogs.AsNoTracking() join actor in db.Users.AsNoTracking() on log.ActorUserId equals actor.Id
            where log.EntityKey == key || accountMode && (log.EntityKey == "Overrides:" + id || log.EntityKey == "Scope:" + id)
            orderby log.Id descending select new AuthorizationAuditRowV2(log.CreatedAt, actor.UserName ?? "SuperAdmin", log.EntityKey, log.Reason, log.PolicyVersion)).Take(10).ToListAsync(ct);
        await transaction.RollbackAsync(ct);
        return model;
    }

    public async Task<AuthorizationListV2> ListAsync(string mode, string? keyword, int page, CancellationToken ct)
    {
        var model = new AuthorizationListV2 { Mode = mode, Keyword = keyword?.Trim(), Page = Math.Max(1, page), CanWrite = true };
        if (mode == "Roles")
        {
            var query = db.Roles.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(model.Keyword)) query = query.Where(r => r.Name != null && r.Name.Contains(model.Keyword));
            model.Total = await query.CountAsync(ct); model.Page = Math.Clamp(model.Page, 1, Math.Max(1, (model.Total + 29) / 30));
            model.Roles = await query.OrderBy(r => r.Name).Skip((model.Page - 1) * 30).Take(30)
                .Select(r => new AuthorizationRoleRowV2(r.Id, r.Name ?? r.Id, !db.RoleMetadata.Any(m => m.RoleId == r.Id && !m.IsActive),
                    db.UserRoles.Count(u => u.RoleId == r.Id), db.AuthV2RoleGrants.Count(g => g.RoleId == r.Id), r.NormalizedName == "SUPERADMIN")).ToListAsync(ct);
        }
        else
        {
            var query = db.Users.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(model.Keyword)) query = query.Where(u => u.UserName != null && u.UserName.Contains(model.Keyword) ||
                u.Employee != null && (u.Employee.LastName + " " + u.Employee.FirstName).Contains(model.Keyword!));
            model.Total = await query.CountAsync(ct); model.Page = Math.Clamp(model.Page, 1, Math.Max(1, (model.Total + 29) / 30));
            var users = await query.OrderBy(u => u.UserName).Skip((model.Page - 1) * 30).Take(30).Select(u => new
            { u.Id, u.UserName, u.isActive, Employee = u.Employee == null ? "Chưa liên kết nhân viên" : u.Employee.LastName + " " + u.Employee.FirstName }).ToListAsync(ct);
            var ids = users.Select(u => u.Id).ToArray();
            var roles = await (from ur in db.UserRoles.AsNoTracking() join r in db.Roles on ur.RoleId equals r.Id where ids.Contains(ur.UserId) select new { ur.UserId, r.Name }).ToListAsync(ct);
            var scopes = await db.AuthV2UserScopes.AsNoTracking().Where(s => ids.Contains(s.UserId)).ToDictionaryAsync(s => s.UserId, s => s.Kind, ct);
            model.Users = users.Select(u => new AuthorizationUserRowV2(u.Id, u.UserName ?? u.Id, u.Employee,
                string.Join(", ", roles.Where(r => r.UserId == u.Id).Select(r => r.Name)), roles.Count(r => r.UserId == u.Id),
                AuthorizationAdministrationDisplayV2.Scope(scopes.TryGetValue(u.Id, out var scope) ? scope : null), u.isActive)).ToList();
        }
        return model;
    }

    public Task SaveDefaultsAsync(string actor, AuthorizationSelectionFormV2 form, CancellationToken ct)
    { return configuration.SetDefaultsAsync(actor, form.Codes, form.Reason, ct, form.PolicyVersion); }
    public Task SaveRoleAsync(string actor, string id, AuthorizationSelectionFormV2 form, CancellationToken ct)
    { return configuration.SetRoleGrantsAsync(actor, id, form.Codes, form.Reason, ct, form.PolicyVersion); }
    public Task SaveAccountAsync(string actor, string id, AuthorizationAccountFormV2 form, CancellationToken ct)
    {
        if (form.Overrides.Any(o => PermissionCatalogV2.Find(o.Code) is null || o.Mode is < 0 or > 2) ||
            form.Overrides.Select(o => o.Code).Distinct(StringComparer.Ordinal).Count() != form.Overrides.Count)
            throw new InvalidOperationException("Danh sách quyền cấp riêng không hợp lệ hoặc bị trùng.");
        return configuration.SetAccountAsync(actor, id, form.RoleId, form.ScopeKind, form.BranchIds,
            form.Overrides.Where(o => o.Mode != 0).ToDictionary(o => o.Code, o => (OverrideEffectV2)o.Mode, StringComparer.Ordinal), form.Reason, form.PolicyVersion, ct);
    }
    public Task ResetAsync(string actor, string id, AuthorizationSelectionFormV2 form, CancellationToken ct)
    { return configuration.SetOverridesAsync(actor, id, new Dictionary<string, OverrideEffectV2>(), form.Reason, ct, form.PolicyVersion); }

    private sealed class SnapshotStore(AuthorizationStateV2 state) : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string id, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(id == state.Account.UserId ? state : null);
    }
}
