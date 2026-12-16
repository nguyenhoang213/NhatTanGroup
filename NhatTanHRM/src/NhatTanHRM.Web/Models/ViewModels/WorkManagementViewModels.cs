using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class MyWorkViewModel
{
    public string GroupBy { get; init; } = "source";
    public IReadOnlyList<WorkPersonalDisplayGroup> DisplayGroups { get; init; } = [];
    public int? LabelId { get; init; }
    public int? CustomStatusId { get; init; }
    public int? FieldId { get; init; }
    public string? FieldValue { get; init; }
    public string KanbanGroup { get; init; } = "status";
    public string CalendarBasis { get; init; } = "due";
    public int? WorkspaceId { get; init; }
    public int? SourceWorkspaceId { get; init; }
    public IReadOnlyList<WorkWorkspaceTab> Workspaces { get; init; } = [];
    public WorkWorkspaceTab? SelectedWorkspace { get; init; }
    public string Tab { get; init; } = "assigned";
    public string ViewMode { get; init; } = "list";
    public string? Keyword { get; init; }
    public WorkTaskStatus? Status { get; init; }
    public IReadOnlyList<WorkTaskListItem> Tasks { get; init; } = [];
    public IReadOnlyList<WorkPersonalGroupItem> Groups { get; init; } = [];
    public WorkTaskCounters Counters { get; init; } = new();
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int Total { get; init; }
    public string Sort { get; init; } = "due";
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public string DatePreset { get; init; } = "thisWeek";
    public WorkTaskPriority? Priority { get; init; }
    public int? GroupId { get; init; }
    public IReadOnlyDictionary<int, int?> PersonalGroupByTask { get; init; } = new Dictionary<int, int?>();
    public IReadOnlyDictionary<int, IReadOnlyList<WorkTaskListItem>> ChildrenByTask { get; init; } = new Dictionary<int, IReadOnlyList<WorkTaskListItem>>();
    public IReadOnlyDictionary<string, int> TabCounts { get; init; } = new Dictionary<string, int>();
    public DateOnly CalendarDate { get; init; }
    public string CalendarMode { get; init; } = "month";
    public string Space { get; init; } = "personal";
    public string? SharedSpaceName { get; init; }
    public string SharedSpaceLabel { get; init; } = "Chi nhánh";
    public IReadOnlyList<WorkGroupItem> SharedGroups { get; init; } = [];
}

public sealed record WorkTaskListItem(int Id, string Code, string Title, WorkTaskStatus Status,
    WorkTaskPriority Priority, decimal Progress, DateTime? DueAt, string Assignee, string Creator,
    string? Project, string? Group, int ChildCount, bool IsOverdue, int? ParentTaskId = null, int? WorkGroupId = null,
    int? CreatedByEmployeeId = null, int AssignedToEmployeeId = 0, int? ReviewerEmployeeId = null,
    int? WorkspaceId = null, string? WorkspaceName = null, byte[]? RowVersion = null, bool IsSourceArchived = false, int CommentCount = 0, int AttachmentCount = 0, WorkAcceptanceState AcceptanceState=WorkAcceptanceState.NotRequired,
    DateTime? StartAt=null,int? CustomStatusId=null,DateTime? CompletedAt=null);

public sealed record WorkPersonalGroupItem(int Id, string Name, string Color, int TaskCount, bool IsCollapsed, int SortOrder, byte[]? RowVersion = null, decimal Progress = 0);
public sealed record WorkPersonalDisplayGroup(string Key, string Name, string Icon, string Color, int TaskCount,
    decimal Progress, int? PersonalGroupId, int? WorkspaceId, bool IsCollapsed,
    IReadOnlyList<WorkTaskListItem> Tasks, IReadOnlyDictionary<int, IReadOnlyList<WorkTaskListItem>> Children,
    IReadOnlyDictionary<int, IReadOnlyList<string>> AncestorPaths);
public sealed record WorkGroupItem(int Id, string Name, string Color, int TaskCount = 0, bool IsCollapsed = false, decimal Progress = 0);
public sealed record WorkDepartmentItem(int Id, string Name);
public sealed record WorkEmployeeLookup(int Id, string Code, string Name, string? Branch, string? Department);
public sealed record WorkSummaryItem(string Name, int Total, int Completed, int Overdue, decimal AverageProgress);
public sealed class WorkTaskCounters
{
    public int Total { get; init; }
    public int FilteredTotal { get; init; }
    public int Todo { get; init; }
    public int InProgress { get; init; }
    public int Blocked { get; init; }
    public int OnHold { get; init; }
    public int Cancelled { get; init; }
    public int PendingReview { get; init; }
    public int Completed { get; init; }
    public int Overdue { get; init; }
}

public class WorkTaskCreateModel
{
    public bool QuickCreate { get; set; }
    [MaxLength(1048576)] public string? DraftTreeJson { get; set; }
    public List<IFormFile> InstructionFiles { get; set; }=[];
    public List<int> InstructionFileNodeKeys { get; set; }=[];
    public int? ComposerLibraryId { get; set; }
    public int? ComposerLibraryVersion { get; set; }
    public int? SourceChecklistId { get; set; }
    public string? ChecklistTaskVersion { get; set; }
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public int? WorkspaceId { get; set; }
    public bool IsPrivate { get; set; } = true;
    public WorkTaskPrivacy? Privacy { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập tiêu đề công việc.")]
    [StringLength(250, ErrorMessage = "Tiêu đề không được vượt quá 250 ký tự.")]
    public string Title { get; set; } = "";
    [StringLength(10000)] public string? Description { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn người chịu trách nhiệm.")]
    public int AssignedToEmployeeId { get; set; }
    public int? ParentTaskId { get; set; }
    public DateTime? StartAt { get; set; }
    public DateTime? DueAt { get; set; }
    public WorkTaskPriority Priority { get; set; } = WorkTaskPriority.Normal;
    public WorkTaskProgressMethod ProgressMethod { get; set; } = WorkTaskProgressMethod.Manual;
    [Range(typeof(decimal), "0.01", "100000")] public decimal Weight { get; set; } = 1;
    [MaxLength(100)] public int[] Collaborators { get; set; } = [];
    [MaxLength(100)] public int[] Followers { get; set; } = [];
    public bool RequiresReview { get; set; }
    public int? ReviewerEmployeeId { get; set; }
    [StringLength(120)] public string? InitialGroupName { get; set; }
    public int? PersonalGroupId { get; set; }
    public string Space { get; set; } = "personal";
    public int? WorkGroupId { get; set; }
}

public sealed class WorkTaskStatusModel
{
    public int? CustomStatusId { get; set; }
    [Range(1,5)] public int? Rating { get; set; }
    public string RowVersion { get; set; } = "";
    public int Id { get; set; }
    public WorkTaskStatus Status { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
}

public sealed class WorkTaskProgressModel
{
    public string RowVersion { get; set; } = "";
    public int Id { get; set; }
    [Range(0, 100)] public decimal Progress { get; set; }
    [StringLength(2000)] public string? Report { get; set; }
    [StringLength(1000)] public string? BlockReason { get; set; }
}

public sealed class WorkChecklistModel
{
    public string RowVersion { get; set; } = "";
    public int TaskId { get; set; }
    [Required, StringLength(500)] public string Content { get; set; } = "";
}

public sealed class WorkCommentModel
{
    [MaxLength(20)] public int[] MentionEmployeeIds { get; set; } = [];
    public string RowVersion { get; set; } = "";
    public int TaskId { get; set; }
    public long? ParentCommentId { get; set; }
    [Required, StringLength(4000)] public string Content { get; set; } = "";
}

public sealed class WorkPersonalGroupModel
{
    [Required, StringLength(120)] public string Name { get; set; } = "";
    [RegularExpression("^#[0-9A-Fa-f]{6}$")] public string Color { get; set; } = "#64748b";
}
