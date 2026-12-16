using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class WorkWorkspaceForm
{
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public int Id { get; set; }
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [StringLength(2000)] public string? Description { get; set; }
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$")] public string Color { get; set; } = "#dc2626";
    [Required, RegularExpression("^bi-(people|briefcase|laptop|building|tools|star|folder|globe)$")] public string Icon { get; set; } = "bi-people";
    public int[] Managers { get; set; } = [];
    public int[] Members { get; set; } = [];
    public string RowVersion { get; set; } = "";
    public bool MembersCanViewAllTasks { get; set; }
    public bool MembersCanInviteMembers { get; set; }
    public bool MembersCanCreateTasks { get; set; }
    public bool MembersCanAssignTasks { get; set; }
    [Required, RegularExpression("^(list|kanban|calendar)$")] public string DefaultView { get; set; } = "list";
}
public sealed record WorkWorkspaceTab(int Id, string Name, string Color, string Icon, int MemberCount, bool IsPinned, int SortOrder, bool IsArchived, string RowVersion);
public sealed record WorkWorkspacePerson(int Id, string Name, string Code, WorkWorkspaceRole Role, bool Active, int Assigned = 0, int Completed = 0, int Reviewing = 0);
public sealed record WorkWorkspaceHistoryItem(DateTime CreatedAtUtc, string ActorName, string Action, string? BeforeJson = null, string? AfterJson = null);
public sealed class WorkWorkspaceDetails
{
    public WorkWorkspaceForm Form { get; init; } = new();
    public IReadOnlyList<WorkWorkspacePerson> People { get; init; } = [];
    public IReadOnlyList<WorkWorkspaceHistoryItem> History { get; init; } = [];
    public WorkWorkspaceRole? Role { get; init; }
    public bool IsArchived { get; init; }
    public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string>();
    public DateTime CreatedAtUtc { get; init; }
    public WorkWorkspaceConfiguration Configuration { get; init; } = new();
    public IReadOnlyList<WorkWorkspaceGroupItem> Groups { get; init; } = [];
    public bool CanViewMemberStatistics { get; init; }
}
public sealed record WorkWorkspaceGroupItem(int Id, string Name, string Color, int SortOrder, bool IsCollapsed, bool IsArchived, int VisibleTasks, int Completed, decimal Progress);
public sealed class WorkWorkspaceConfiguration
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

    public int Id { get; set; }
    public string RowVersion { get; set; } = "";
    public WorkTaskPrivacy DefaultPrivacy { get; set; } = WorkTaskPrivacy.Private;
    public bool MembersCanViewAllTasks { get; set; }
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
}
public sealed class WorkWorkspaceTabOrder
{
    public int WorkspaceId { get; set; }
    public int SortOrder { get; set; }
    public bool IsPinned { get; set; }
    [Required(AllowEmptyStrings = true), DisplayFormat(ConvertEmptyStringToNull = false)]
    public string RowVersion { get; set; } = "";
}
