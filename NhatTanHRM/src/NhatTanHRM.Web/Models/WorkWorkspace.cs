using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

// Owner is stored once on the workspace; membership rows contain only Manager/Member.
public enum WorkWorkspaceRole : byte { Member = 1, Manager = 2, Owner = 3 }
public enum WorkTaskPrivacy : byte { Public = 1, Restricted = 2, Private = 3 }

public sealed class WorkWorkspace
{
    public int Id { get; set; }
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(2000)] public string? Description { get; set; }
    [RegularExpression("^#[0-9A-Fa-f]{6}$")] public string Color { get; set; } = "#dc2626";
    [MaxLength(40)] public string Icon { get; set; } = "bi-people";
    public int OwnerEmployeeId { get; set; }
    public int CreatedByEmployeeId { get; set; }
    public Guid CreationKey { get; set; } = Guid.NewGuid();
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsArchived { get; set; }
    [MaxLength(20)] public string DefaultView { get; set; } = "list";
    public byte[] RowVersion { get; set; } = [];
    public Employee Owner { get; set; } = null!;
    public ICollection<WorkWorkspaceMember> Members { get; set; } = new List<WorkWorkspaceMember>();
    public WorkWorkspaceSettings Settings { get; set; } = new();
}

public sealed class WorkWorkspaceMember
{
    public int WorkspaceId { get; set; }
    public int EmployeeId { get; set; }
    public WorkWorkspaceRole Role { get; set; } = WorkWorkspaceRole.Member;
    public bool IsActive { get; set; } = true;
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RemovedAtUtc { get; set; }
    public WorkWorkspace Workspace { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}

public sealed class WorkWorkspaceSettings
{
    public bool MembersCanManageReportForms { get; set; }
    public bool RequireAcceptance { get; set; }
    public bool DefaultRequiresReview { get; set; }
    public bool RequireCompletedChecklist { get; set; } = true;
    public bool RequireCompletedChildren { get; set; } = true;
    public bool RequireResult { get; set; }
    public bool RequireCancellationReason { get; set; } = true;
    public bool AllowReopen { get; set; } = true;
    public bool RequireDeadline { get; set; }
    public bool RequireDescription { get; set; }

    public int WorkspaceId { get; set; }
    public bool MembersCanViewAllTasks { get; set; } = true;
    public bool MembersCanInviteMembers { get; set; }
    public bool MembersCanCreateTasks { get; set; }
    public bool MembersCanAssignTasks { get; set; }
    public bool MembersCanSelfAssign { get; set; } = true;
    public bool MembersCanEditTasks { get; set; }
    public bool MembersCanComment { get; set; } = true;
    public bool MembersCanAttach { get; set; } = true;
    public bool MembersCanDownload { get; set; } = true;
    public bool MembersCanCreateGroups { get; set; }
    public bool MembersCanManageGroups { get; set; }
    public bool MembersCanArchiveTasks { get; set; } = true;
    public bool MembersCanViewReports { get; set; } = true;
    public bool MembersCanExport { get; set; }
    public WorkTaskPrivacy DefaultPrivacy { get; set; } = WorkTaskPrivacy.Private;
    public WorkWorkspace Workspace { get; set; } = null!;
}

public sealed class WorkWorkspaceHistory
{
    public long Id { get; set; }
    public int WorkspaceId { get; set; }
    [MaxLength(450)] public string ActorUserId { get; set; } = "";
    public int ActorEmployeeId { get; set; }
    [MaxLength(80)] public string Action { get; set; } = "";
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public WorkWorkspace Workspace { get; set; } = null!;
}

public sealed class WorkWorkspaceUserPreference
{
    [MaxLength(450)] public string UserId { get; set; } = "";
    public int WorkspaceId { get; set; }
    public int SortOrder { get; set; }
    public bool IsPinned { get; set; }
    [MaxLength(20)] public string? ViewMode { get; set; }
    [MaxLength(4000)] public string? ColumnsJson { get; set; }
    [MaxLength(4000)] public string? FilterJson { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public WorkWorkspace Workspace { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;
}
