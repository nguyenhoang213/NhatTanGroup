using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.AuthorizationV2;

public sealed partial class AuthorizationConfigurationV2
{
    public Task SaveRoleDefinitionAsync(string actor, string id, bool create, string name, string? description,
        bool active, string reason, long version, CancellationToken ct = default) =>
        ChangeAsync(actor, "RoleDefinition:" + id, reason, async () =>
        {
            name = name.Trim(); description = description?.Trim() ?? "";
            var normalized = name.ToUpperInvariant();
            if (name.Length is < 1 or > 256 || description.Length > 500 || name.Any(char.IsControl) || normalized == "SUPERADMIN")
                throw new InvalidOperationException("Tên hoặc mô tả nhóm vai trò không hợp lệ; SuperAdmin được bảo vệ.");
            var role = await db.Roles.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (create && role is not null || !create && role is null || role?.NormalizedName == "SUPERADMIN")
                throw new InvalidOperationException("Nhóm không tồn tại, đã tồn tại hoặc là SuperAdmin được bảo vệ.");
            if (await db.Roles.AnyAsync(r => r.Id != id && r.NormalizedName == normalized, ct))
                throw new InvalidOperationException("Tên nhóm vai trò đã tồn tại.");
            var metadata = await db.RoleMetadata.SingleOrDefaultAsync(r => r.RoleId == id, ct);
            object? before = role is null ? null : new { role.Name, Active = metadata?.IsActive ?? true, metadata?.Description };
            if (role is null) { role = new IdentityRole { Id = id }; db.Roles.Add(role); }
            role.Name = name; role.NormalizedName = normalized; role.ConcurrencyStamp = Guid.NewGuid().ToString();
            if (metadata is null)
            {
                metadata = new RoleMetadata { RoleId = id, Code = "V2-" + Guid.NewGuid().ToString("N"), CreatedByUserId = actor };
                db.RoleMetadata.Add(metadata);
            }
            metadata.Description = description; metadata.IsActive = active;
            metadata.UpdatedByUserId = actor; metadata.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            return (before, (object)new { role.Name, metadata.Description, metadata.IsActive });
        }, ct, version);

    public Task DeleteRoleDefinitionAsync(string actor, string id, string reason, long version, CancellationToken ct = default) =>
        ChangeAsync(actor, "RoleDefinition:" + id, reason, async () =>
        {
            var role = await db.Roles.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (role is null || role.NormalizedName == "SUPERADMIN")
                throw new InvalidOperationException("Nhóm không tồn tại hoặc là SuperAdmin được bảo vệ.");
            if (await db.UserRoles.AnyAsync(r => r.RoleId == id, ct))
                throw new InvalidOperationException("Không thể xóa nhóm đang có tài khoản.");
            if (await db.RoleClaims.AnyAsync(r => r.RoleId == id, ct))
                throw new InvalidOperationException("Nhóm còn claims Identity tham chiếu; không thể xóa.");
            var grants = await db.AuthV2RoleGrants.Where(g => g.RoleId == id).ToListAsync(ct);
            var metadata = await db.RoleMetadata.SingleOrDefaultAsync(m => m.RoleId == id, ct);
            var before = new { role.Name, metadata?.Description, Active = metadata?.IsActive ?? true,
                Permissions = grants.Select(g => g.PermissionId).Order().ToArray() };
            db.AuthV2RoleGrants.RemoveRange(grants);
            if (metadata is not null) db.RoleMetadata.Remove(metadata);
            db.Roles.Remove(role);
            return ((object)before, (object)new { Deleted = true });
        }, ct, version);
}
