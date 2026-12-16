using Microsoft.AspNetCore.Identity;

namespace NhatTanHRM.Models;

public enum PermissionScopeKind : byte
{
    Company = 1,
    Branch = 2,
    Department = 3,
    Self = 4
}

public enum DataScopeKind : byte
{
    All = 1, OwnBranch = 2, OwnDepartment = 3, Self = 4, CustomBranches = 5
}

public sealed class RoleMetadata
{
    public string RoleId { get; set; } = "";
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string? CreatedByUserId { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
    public string? UpdatedByUserId { get; set; }
}
