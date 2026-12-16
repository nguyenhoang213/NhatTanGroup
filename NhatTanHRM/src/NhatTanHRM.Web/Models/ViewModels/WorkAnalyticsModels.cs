using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Services;
namespace NhatTanHRM.Models.ViewModels;

public sealed record WorkAnalyticsFilter
{
    public string? Tab { get; init; }
    public string? Keyword { get; init; }
    public string DatePreset { get; init; } = "thisMonth";
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public string DateBasis { get; init; } = "activity";
    public int[] BranchIds { get; init; }=[];
    public int[] DepartmentIds { get; init; }=[];
    public int[] PositionIds { get; init; }=[];
    public int[] WorkspaceIds { get; init; }=[];
    public int[] GroupIds { get; init; }=[];
    public int[] EmployeeIds { get; init; }=[];
    public int[] CreatorIds { get; init; }=[];
    public int[] ParticipantIds { get; init; }=[];
    public int[] FollowerIds { get; init; }=[];
    public WorkTaskStatus[] Statuses { get; init; }=[];
    public WorkTaskPriority[] Priorities { get; init; }=[];
    public int[] CustomStatusIds { get; init; }=[];
    public int[] LabelIds { get; init; }=[];
    public string Tree { get; init; }="all";
    public string Metric { get; init; }="all";
    public string Role { get; init; }="assignee";
    public int? PersonId { get; init; }
    public int? ParentId { get; init; }
    public int? OverdueBand { get; init; }
    public bool RecurringOnly { get; init; }
    public bool IncludeArchived { get; init; }
    public bool IncludeEmptyEmployees { get; init; }
    public decimal? ProgressFrom { get; init; }
    public decimal? ProgressTo { get; init; }
    public DateOnly? CreatedFrom { get; init; }
    public DateOnly? CreatedTo { get; init; }
    public DateOnly? DueFrom { get; init; }
    public DateOnly? DueTo { get; init; }
    public DateOnly? CompletedFrom { get; init; }
    public DateOnly? CompletedTo { get; init; }
    public string Resolution { get; init; }="auto";
    public string Sort { get; init; }="newest";
    public string GroupView { get; init; }="list";
    public bool Percent { get; init; }
    public int Page { get; init; }=1;
    public DateTime? AsOf { get; init; }
}
public class WorkAnalyticsSummary
{
    public int Total { get; set; }
    public int Todo { get; set; }
    public int InProgress { get; set; }
    public int Completed { get; set; }
    public int Overdue { get; set; }
    public int DueSoon { get; set; }
    public int DueToday { get; set; }
    public int PendingReview { get; set; }
    public int NoDeadline { get; set; }
    public int OnTime { get; set; }
    public int Late { get; set; }
    public int UnknownCompletion { get; set; }
    public int CompletedNoDeadline { get; set; }
    public decimal AverageProgress { get; set; }
    public decimal CompletionRate=>Total==0?0:100m*Completed/Total;
    public decimal? OnTimeRate=>OnTime+Late==0?null:100m*OnTime/(OnTime+Late);
}
public sealed record WorkAnalyticsOption(int Id,string Name);
public sealed class WorkAnalyticsGroup : WorkAnalyticsSummary
{
    public int OverdueTodo { get; set; }
    public int OverdueInProgress { get; set; }
    public int? Id { get; set; }
    public string Name { get; set; }="";
    public string Color { get; set; }="#64748b";
    public int? BranchId { get; set; }
    public string? Branch { get; set; }
    public string? Department { get; set; }
    public string? Code { get; set; }
    public string? Owner { get; set; }
    public string? Managers { get; set; }
    public int? Members { get; set; }
}
public sealed record WorkAnalyticsPoint(DateOnly From,DateOnly To,string Label,int Created,int Completed,int Due,int OnTime,int Late);
public sealed class WorkAnalyticsRow
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public string Title { get; set; }="";
    public int AssigneeId { get; set; }
    public int? CreatorId { get; set; }
    public string Assignee { get; set; }="";
    public string Creator { get; set; }="";
    public string? Avatar { get; set; }
    public string? CreatorAvatar { get; set; }
    public int? WorkspaceId { get; set; }
    public string? Workspace { get; set; }
    public string? Group { get; set; }
    public int? BranchId { get; set; }
    public int? DepartmentId { get; set; }
    public string? Branch { get; set; }
    public string? Department { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? StartAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public WorkTaskStatus Status { get; set; }
    public int? CustomStatusId { get; set; }
    public WorkTaskPriority Priority { get; set; }
    public WorkAcceptanceState Acceptance { get; set; }
    public decimal Progress { get; set; }
    public string Version { get; set; }="";
    public bool Archived { get; set; }
    public bool SourceArchived { get; set; }
    public bool Context { get; set; }
    public bool Recurring { get; set; }
    public int Checklist { get; set; }
    public int ChecklistDone { get; set; }
    public string? Reviewer { get; set; }
    public int? ReviewerId { get; set; }
    public bool CanEdit { get; set; }
    public bool CanCopy { get; set; }
    public bool CanChangeStatus { get; set; }
    public bool CanArchive { get; set; }
    public string Labels { get; set; }="";
    public string Collaborators { get; set; }="";
    public string Followers { get; set; }="";
    public Dictionary<string,string> Fields { get; set; }=[];
    public List<WorkAnalyticsRow> Children { get; set; }=[];
}
public sealed class WorkAnalyticsPage
{
    public WorkAnalyticsFilter Filter { get; set; }=new();
    public WorkAnalyticsLayout Layout { get; set; }=new();
    public string PreferenceVersion { get; set; }="";
    public WorkAnalyticsSummary Summary { get; set; }=new();
    public List<WorkAnalyticsGroup> Statuses { get; set; }=[];
    public List<WorkAnalyticsGroup> Branches { get; set; }=[];
    public List<WorkAnalyticsGroup> Workspaces { get; set; }=[];
    public List<WorkAnalyticsGroup> Employees { get; set; }=[];
    public List<WorkAnalyticsGroup> Priorities { get; set; }=[];
    public List<WorkAnalyticsGroup> Overdue { get; set; }=[];
    public List<WorkAnalyticsPoint> Timeline { get; set; }=[];
    public List<WorkAnalyticsRow> Rows { get; set; }=[];
    public List<WorkAnalyticsRow> Attention { get; set; }=[];
    public int Total { get; set; }
    public const int PageSize=25;
    public bool CanExport { get; set; }
    public bool CanViewArchived { get; set; }
    public bool CanViewEmptyEmployees { get; set; }
    public int Actor { get; set; }
    public bool SystemObserver { get; set; }
    public Dictionary<string,List<WorkAnalyticsOption>> Options { get; set; }=[];
    public List<WorkWorkspaceStatus> CustomStatuses { get; set; }=[];
    public List<WorkWorkspacePriority> CustomPriorities { get; set; }=[];
    public Dictionary<string,string> FieldNames { get; set; }=[];
    public Dictionary<int,List<WorkAnalyticsOption>> WorkspaceGroups { get; set; }=[];
    public Dictionary<int,List<string>> WorkspaceMembers { get; set; }=[];
}
public sealed class WorkAnalyticsPreferenceForm
{
    [Required,MaxLength(16000)] public string Configuration { get; set; }="";
    [MaxLength(100)] public string? RowVersion { get; set; }
}
