using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Models.ViewModels;

public class AuthorizationSelectionFormV2
{
    public List<string> Codes { get; set; } = [];
    [Range(1, long.MaxValue, ErrorMessage = "Phiên bản cấu hình không hợp lệ.")]
    public long PolicyVersion { get; set; }
    [Required(ErrorMessage = "Nhập lý do thay đổi."), StringLength(1000, ErrorMessage = "Lý do tối đa 1000 ký tự.")]
    public string Reason { get; set; } = "";
}
public sealed class AuthorizationAccountFormV2 : AuthorizationSelectionFormV2
{
    [Required(ErrorMessage = "Chọn một vai trò.")]
    public string RoleId { get; set; } = "";
    public DataScopeV2 ScopeKind { get; set; }
    public List<int> BranchIds { get; set; } = [];
    public List<AuthorizationOverrideInputV2> Overrides { get; set; } = [];
}
public sealed class AuthorizationOverrideInputV2
{
    public string Code { get; set; } = "";
    [Range(0, 2, ErrorMessage = "Trạng thái quyền phải là kế thừa, cấp riêng hoặc từ chối.")]
    public int Mode { get; set; }
}
public sealed record AuthorizationOptionV2(string Id, string Name, bool Active = true);
public sealed record AuthorizationAuditRowV2(DateTimeOffset At, string Actor, string Target, string Reason, long Version);
public sealed record AuthorizationRoleRowV2(string Id, string Name, bool Active, int Members, int Grants, bool Protected);
public sealed record AuthorizationUserRowV2(string Id, string Name, string Employee, string Role, int RoleCount, string Scope, bool Active);
public sealed class AuthorizationEditorV2
{
    public string Mode { get; set; } = "Defaults";
    public string TargetId { get; set; } = "";
    public string TargetName { get; set; } = "";
    public string Reason { get; set; } = "";
    public bool CanWrite { get; set; }
    public bool Protected { get; set; }
    public long PolicyVersion { get; set; }
    public int AffectedAccounts { get; set; }
    public string RoleId { get; set; } = "";
    public DataScopeV2? ScopeKind { get; set; }
    public List<int> BranchIds { get; set; } = [];
    public string ScopeDescription { get; set; } = "";
    public List<AuthorizationOptionV2> Roles { get; set; } = [];
    public List<AuthorizationOptionV2> Branches { get; set; } = [];
    public List<AuthorizationPermissionRowV2> Permissions { get; set; } = [];
    public List<AuthorizationAuditRowV2> Audit { get; set; } = [];
}
public sealed class AuthorizationPermissionRowV2
{
    public int Index { get; set; }
    public string Code { get; set; } = "";
    public string Module { get; set; } = "";
    public string ModuleName { get; set; } = "";
    public string Group { get; set; } = "";
    public string Action { get; set; } = "";
    public PermissionActionV2 Column { get; set; }
    public bool Selected { get; set; }
    public int OverrideMode { get; set; }
    public bool FromRole { get; set; }
    public bool FromDefault { get; set; }
    public bool Allowed { get; set; }
    public string Source { get; set; } = "";
    public string Reason { get; set; } = "";
    public string[] Dependencies { get; set; } = [];
    public string[] Missing { get; set; } = [];
    public string Scope { get; set; } = "";
}
public sealed class AuthorizationListV2
{
    public bool CanWrite { get; set; }
    public string Mode { get; set; } = "Roles";
    public string? Keyword { get; set; }
    public int Page { get; set; }
    public int Total { get; set; }
    public const int PageSize = 30;
    public List<AuthorizationRoleRowV2> Roles { get; set; } = [];
    public List<AuthorizationUserRowV2> Users { get; set; } = [];
}

public sealed class AuthorizationRoleDefinitionFormV2 : AuthorizationSelectionFormV2
{
    [Required(ErrorMessage = "Nhập tên nhóm vai trò."), StringLength(256, ErrorMessage = "Tên tối đa 256 ký tự.")]
    public string Name { get; set; } = "";
    [StringLength(500, ErrorMessage = "Mô tả tối đa 500 ký tự.")]
    public string? Description { get; set; }
    public bool Active { get; set; } = true;
    public string Id { get; set; } = "";
    public bool Create { get; set; }
    public bool Protected { get; set; }
    public bool CanWrite { get; set; }
    public int Members { get; set; }
}
