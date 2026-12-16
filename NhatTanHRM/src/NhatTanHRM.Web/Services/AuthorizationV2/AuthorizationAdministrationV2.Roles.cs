using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2;

public sealed partial class AuthorizationAdministrationV2
{
    public async Task<AuthorizationRoleDefinitionFormV2?> RoleDefinitionAsync(string? id, CancellationToken ct)
    {
        var version = await db.AuthV2PolicyState.AsNoTracking().Where(p => p.Slot == 1).Select(p => p.Version).SingleOrDefaultAsync(ct);
        if (id is null) return new() { Create = true, PolicyVersion = version, CanWrite = version > 0 };
        var role = await db.Roles.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (role is null) return null;
        var metadata = await db.RoleMetadata.AsNoTracking().SingleOrDefaultAsync(r => r.RoleId == id, ct);
        return new() { Id = id, Name = role.Name ?? "", Description = metadata?.Description ?? "", Active = metadata?.IsActive ?? true,
            PolicyVersion = version, Protected = role.NormalizedName == "SUPERADMIN", CanWrite = role.NormalizedName != "SUPERADMIN" && version > 0,
            Members = await db.UserRoles.CountAsync(r => r.RoleId == id, ct) };
    }

    public Task SaveRoleDefinitionAsync(string actor, string id, bool create, AuthorizationRoleDefinitionFormV2 form, CancellationToken ct)
    {
        return configuration.SaveRoleDefinitionAsync(actor, id, create, form.Name, form.Description, form.Active, form.Reason, form.PolicyVersion, ct);
    }
    public Task DeleteRoleDefinitionAsync(string actor, string id, AuthorizationSelectionFormV2 form, CancellationToken ct)
    {
        return configuration.DeleteRoleDefinitionAsync(actor, id, form.Reason, form.PolicyVersion, ct);
    }
}
