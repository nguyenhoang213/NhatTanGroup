using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum WorkTaskStatus { Todo, InProgress, Blocked, PendingReview, Completed, OnHold, Cancelled }
public enum WorkTaskPriority { Low, Normal, High, Urgent }
public enum WorkTaskProgressMethod { Manual = 0, ChildrenAverage = 1, WeightedChildren = 2, Checklist = 3 }
public enum WorkTaskParticipantRole { Collaborator, Follower, Reviewer }
public enum WorkProjectStatus { NotStarted, InProgress, OnHold, Completed, Cancelled, Archived }
public enum WorkTaskVisibility : byte { Private = 0, Shared = 1 }

public sealed class WorkProject
{
    public int Id { get; set; }
    [MaxLength(40)] public string Code { get; set; } = "";
    [MaxLength(200)] public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int CreatedByEmployeeId { get; set; }
    public int? ManagerEmployeeId { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? ExpectedEndDate { get; set; }
    public DateTime? ActualEndDate { get; set; }
    public WorkTaskPriority Priority { get; set; } = WorkTaskPriority.Normal;
    public WorkProjectStatus Status { get; set; } = WorkProjectStatus.NotStarted;
    public decimal Progress { get; set; }
    [MaxLength(20)] public string Color { get; set; } = "#dc2626";
    public bool IsPrivate { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public Employee CreatedByEmployee { get; set; } = null!;
    public Employee? ManagerEmployee { get; set; }
    public ICollection<WorkProjectMember> Members { get; set; } = new List<WorkProjectMember>();
    public ICollection<WorkTask> Tasks { get; set; } = new List<WorkTask>();
}

public sealed class WorkProjectMember
{
    public int WorkProjectId { get; set; }
    public int EmployeeId { get; set; }
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
    public WorkProject Project { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}

public sealed class WorkGroup
{
    public bool IsCollapsed { get; set; }
    public int? WorkspaceId { get; set; }
    public WorkWorkspace? Workspace { get; set; }
    public int SortOrder { get; set; }
    public byte[] RowVersion { get; set; } = [];
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(20)] public string Color { get; set; } = "#64748b";
    public int CreatedByEmployeeId { get; set; }
    public int? BranchId { get; set; }
    public int? DepartmentId { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Employee CreatedByEmployee { get; set; } = null!;
    public ICollection<WorkTask> Tasks { get; set; } = new List<WorkTask>();
}

public sealed class WorkPersonalGroup
{
    public byte[] RowVersion { get; set; } = [];
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(20)] public string Color { get; set; } = "#64748b";
    public int SortOrder { get; set; }
    public bool IsCollapsed { get; set; }
    public bool IsArchived { get; set; }
    public Employee Employee { get; set; } = null!;
    public ICollection<WorkPersonalGroupTask> Tasks { get; set; } = new List<WorkPersonalGroupTask>();
}

public sealed class WorkPersonalGroupTask
{
    public int WorkPersonalGroupId { get; set; }
    public int WorkTaskId { get; set; }
    public int SortOrder { get; set; }
    public WorkPersonalGroup Group { get; set; } = null!;
    public WorkTask Task { get; set; } = null!;
}

public sealed class WorkTask
{
    // Null employee means a system assignment; the real account remains attributable.
    [MaxLength(450)] public string? CreatedByUserId { get; set; }
    public int? RecurringScheduleId { get; set; }
    public DateTime? RecurringPeriodUtc { get; set; }
    public DateTime? AssignmentNoticeDueAtUtc { get; set; }
    public WorkTaskReportSchema? ReportSchema { get; set; }
    public int? CustomStatusId { get; set; }
    [MaxLength(2000)] public string? RequiredFieldIdsJson { get; set; }
    [MaxLength(2000)] public string? WorkflowRulesJson { get; set; }
    public WorkAcceptanceState AcceptanceState { get; set; }
    public DateTime? CompletedDueAt { get; set; }
    public WorkTaskPrivacy? Privacy { get; set; }
    public int? WorkspaceId { get; set; }
    public WorkWorkspace? Workspace { get; set; }
    public int Id { get; set; }
    [MaxLength(40)] public string Code { get; set; } = "";
    [Required, MaxLength(250)] public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int? ParentTaskId { get; set; }
    public int? WorkProjectId { get; set; }
    public int? WorkGroupId { get; set; }
    public int? CreatedByEmployeeId { get; set; }
    public int AssignedToEmployeeId { get; set; }
    public int? BranchId { get; set; }
    public int? DepartmentId { get; set; }
    public WorkTaskVisibility Visibility { get; set; } = WorkTaskVisibility.Private;
    public DateTime? StartAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public WorkTaskPriority Priority { get; set; } = WorkTaskPriority.Normal;
    public WorkTaskStatus Status { get; set; } = WorkTaskStatus.Todo;
    public decimal Progress { get; set; }
    public WorkTaskProgressMethod ProgressMethod { get; set; } = WorkTaskProgressMethod.Manual;
    public decimal Weight { get; set; } = 1;
    public bool RequiresReview { get; set; }
    public int? ReviewerEmployeeId { get; set; }
    public string? Result { get; set; }
    public string? BlockReason { get; set; }
    public string? CancellationReason { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public Employee? CreatedByEmployee { get; set; }
    public Employee AssignedToEmployee { get; set; } = null!;
    public Employee? ReviewerEmployee { get; set; }
    public Branch? Branch { get; set; }
    public Department? Department { get; set; }
    public WorkTask? ParentTask { get; set; }
    public WorkProject? Project { get; set; }
    public WorkGroup? Group { get; set; }
    public ICollection<WorkTask> Children { get; set; } = new List<WorkTask>();
    public ICollection<WorkTaskParticipant> Participants { get; set; } = new List<WorkTaskParticipant>();
    public ICollection<WorkTaskChecklist> Checklists { get; set; } = new List<WorkTaskChecklist>();
    public ICollection<WorkTaskComment> Comments { get; set; } = new List<WorkTaskComment>();
    public ICollection<WorkTaskHistory> History { get; set; } = new List<WorkTaskHistory>();
    public ICollection<WorkTaskProgressLog> ProgressLogs { get; set; } = new List<WorkTaskProgressLog>();
    public ICollection<WorkTaskReview> Reviews { get; set; } = new List<WorkTaskReview>();
    public ICollection<WorkTaskAttachment> Attachments { get; set; } = new List<WorkTaskAttachment>();
}

public sealed class WorkTaskAttachment
{
    public bool IsArchived { get; set; }
    public long Id { get; set; }
    public int WorkTaskId { get; set; }
    public int UploadedByEmployeeId { get; set; }
    [MaxLength(255)] public string OriginalName { get; set; } = "";
    [MaxLength(80)] public string StoredName { get; set; } = "";
    [MaxLength(120)] public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
    public WorkTask Task { get; set; } = null!;
    public Employee UploadedByEmployee { get; set; } = null!;
}

public sealed class WorkTaskReview
{
    public long Id { get; set; }
    public int WorkTaskId { get; set; }
    public int SubmittedByEmployeeId { get; set; }
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
    public int? ReviewedByEmployeeId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public bool? Accepted { get; set; }
    [MaxLength(1000)] public string? Comment { get; set; }
    public int? Rating { get; set; }
    public WorkTask Task { get; set; } = null!;
    public Employee SubmittedByEmployee { get; set; } = null!;
    public Employee? ReviewedByEmployee { get; set; }
}

public sealed class WorkTaskParticipant
{
    public int Id { get; set; }
    public int WorkTaskId { get; set; }
    public int EmployeeId { get; set; }
    public WorkTaskParticipantRole Role { get; set; }
    public DateTime AddedAtUtc { get; set; } = DateTime.UtcNow;
    public WorkTask Task { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}

public sealed class WorkTaskChecklist
{
    public bool IsArchived { get; set; }
    public int Id { get; set; }
    public int WorkTaskId { get; set; }
    [Required, MaxLength(500)] public string Content { get; set; } = "";
    public bool IsCompleted { get; set; }
    public int SortOrder { get; set; }
    public int? CompletedByEmployeeId { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public WorkTask Task { get; set; } = null!;
    public Employee? CompletedByEmployee { get; set; }
}

public sealed class WorkTaskComment
{
    public long Id { get; set; }
    public int WorkTaskId { get; set; }
    public int EmployeeId { get; set; }
    public long? ParentCommentId { get; set; }
    [Required, MaxLength(4000)] public string Content { get; set; } = "";
    public bool IsEdited { get; set; }
    public bool IsHidden { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EditedAtUtc { get; set; }
    public WorkTask Task { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
    public WorkTaskComment? ParentComment { get; set; }
    public ICollection<WorkTaskComment> Replies { get; set; } = new List<WorkTaskComment>();
}

public sealed class WorkTaskHistory
{
    [MaxLength(450)] public string? ActorUserId { get; set; }
    public long Id { get; set; }
    public int WorkTaskId { get; set; }
    public int? ActorEmployeeId { get; set; }
    [MaxLength(80)] public string Action { get; set; } = "";
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public WorkTask Task { get; set; } = null!;
    public Employee? ActorEmployee { get; set; }
}

public sealed class WorkTaskProgressLog
{
    public long Id { get; set; }
    public int WorkTaskId { get; set; }
    public int EmployeeId { get; set; }
    public decimal OldProgress { get; set; }
    public decimal NewProgress { get; set; }
    [MaxLength(2000)] public string? Report { get; set; }
    [MaxLength(1000)] public string? BlockReason { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public WorkTask Task { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}

public sealed class WorkUserPreference
{
    [MaxLength(16000)] public string? ManagementDashboardJson { get; set; }
    public byte[] RowVersion { get; set; } = [];
    [MaxLength(4000)] public string? ColumnsJson { get; set; }
    [Key] public string UserId { get; set; } = "";
    [MaxLength(20)] public string ActiveTab { get; set; } = "assigned";
    [MaxLength(20)] public string ViewMode { get; set; } = "list";
    public string? FilterJson { get; set; }
    public ApplicationUser User { get; set; } = null!;
}
