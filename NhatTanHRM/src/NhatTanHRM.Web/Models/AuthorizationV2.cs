namespace NhatTanHRM.Models.AuthorizationV2;

public enum PermissionCategoryV2 : byte { Personal = 1, Management = 2 }
public enum PermissionActionV2 : byte { View = 1, Create = 2, Update = 3, Delete = 4, Custom = 5 }
public enum OverrideEffectV2 : byte { Allow = 1, Deny = 2 }
public enum DataScopeV2 : byte { All = 1, OwnBranch = 2, OwnDepartment = 3, Self = 4, CustomBranches = 5 }

public sealed class PermissionV2
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string CodeNormalized { get; set; } = "";
    public PermissionCategoryV2 Category { get; set; }
    public string ModuleCode { get; set; } = "";
    public string ActionCode { get; set; } = "";
    public PermissionActionV2 ActionType { get; set; }
    public bool IsActive { get; set; } = true;
    public bool DefaultEligible { get; set; } = true;
    public int SortOrder { get; set; }
    public string Description { get; set; } = "";
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PermissionDependencyV2
{
    public int PermissionId { get; set; }
    public int RequiredPermissionId { get; set; }
}

public abstract class AuthorizationChangeV2
{
    public string ActorUserId { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class DefaultPermissionV2 : AuthorizationChangeV2
{
    public int PermissionId { get; set; }
}

public sealed class RoleGrantV2 : AuthorizationChangeV2
{
    public string RoleId { get; set; } = "";
    public int PermissionId { get; set; }
}

public sealed class UserOverrideV2 : AuthorizationChangeV2
{
    public string UserId { get; set; } = "";
    public int PermissionId { get; set; }
    public OverrideEffectV2 Effect { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class UserScopeV2 : AuthorizationChangeV2
{
    public string UserId { get; set; } = "";
    public DataScopeV2 Kind { get; set; }
    public ICollection<UserScopeBranchV2> Branches { get; set; } = new List<UserScopeBranchV2>();
}

public sealed class UserScopeBranchV2
{
    public string UserId { get; set; } = "";
    public int BranchId { get; set; }
}

public sealed class SuperAdminV2
{
    public byte Slot { get; set; } = 1;
    public string UserId { get; set; } = "";
    public byte[] RowVersion { get; set; } = [];
}

public sealed class PolicyStateV2 : AuthorizationChangeV2
{
    public byte Slot { get; set; } = 1;
    public long Version { get; set; } = 1;
}

public sealed class AuthorizationAuditV2
{
    public long Id { get; set; }
    public string ActorUserId { get; set; } = "";
    public string EntityKey { get; set; } = "";
    public string BeforeJson { get; set; } = "";
    public string AfterJson { get; set; } = "";
    public string Reason { get; set; } = "";
    public long PolicyVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class BackfillBatchV2
{
    public Guid Id { get; set; }
    public string SourceChecksum { get; set; } = "";
    public string MappingVersion { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string ActorUserId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public int ItemCount { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class BackfillItemV2
{
    public long Id { get; set; }
    public Guid BatchId { get; set; }
    public string ItemKey { get; set; } = "";
    public string Status { get; set; } = "Pending";
    public string BeforeJson { get; set; } = "";
    public string AfterJson { get; set; } = "";
    public string DeltaJson { get; set; } = "";
}
