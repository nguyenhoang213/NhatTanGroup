using NhatTanHRM.Models;
using NhatTanHRM.Services;
namespace NhatTanHRM.Models.ViewModels;

public sealed record WorkspaceReportFilter
{
    public string? Tab { get; init; }
    public string? DatePreset { get; init; }
    public string Resolution { get; init; } = "auto";
    public bool Percent { get; init; }
    public int? BranchId { get; init; }
    public int? DepartmentId { get; init; }
    public int? CreatorId { get; init; }
    public int? LabelId { get; init; }
    public string? Keyword { get; init; }
    public string Tree { get; init; } = "all";
    public string ResultState { get; init; } = "all";
    public string ReviewState { get; init; } = "all";
    public int? RatingFrom { get; init; }
    public int? RatingTo { get; init; }
    public string Sort { get; init; } = "name";
    public bool Descending { get; init; }
    public string? DrillDimension { get; init; }
    public int? DrillId { get; init; }
    public DateTime? DrillTo { get; init; }
    public int? DrillRating { get; init; }
    public string? EventMetric { get; init; }
    public DateTime? EventFrom { get; init; }
    public DateTime? EventTo { get; init; }
    public string Compare { get; init; } = "none";
    public DateTime? CompareFrom { get; init; }
    public DateTime? CompareTo { get; init; }
    public string[] Sheets { get; init; } = ["overview","progress","branch","department","employee","workspace","results","reviews","tasks"];
    public string Mode { get; init; } = "management";
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public string DateBasis { get; init; } = "created";
    public int? WorkspaceId { get; init; }
    public int? EmployeeId { get; init; }
    public int? GroupId { get; init; }
    public WorkTaskStatus? Status { get; init; }
    public WorkTaskPriority? Priority { get; init; }
    public string Dimension { get; init; } = "employee";
    public string Metric { get; init; } = "all";
    public bool LeavesOnly { get; init; }
    public int Page { get; init; } = 1;
    public int GroupPage { get; init; } = 1;
    // A drilldown carries one clock snapshot so a due boundary does not change its meaning.
    public DateTime? AsOf { get; init; }
}
public sealed class WorkspaceReportFact
{
    public DateTime? EventAt { get; set; }
    public DateTime? StartAt { get; set; }
    public int? CustomStatusId { get; set; }
    public WorkAcceptanceState AcceptanceState { get; set; }
    public string CreatorName { get; set; } = "";
    public int? ParentId { get; set; }
    public int? CreatorId { get; set; }
    public int? BranchId { get; set; }
    public string BranchName { get; set; } = "";
    public int? DepartmentId { get; set; }
    public string DepartmentName { get; set; } = "";
    public string? Avatar { get; set; }
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public int EmployeeId { get; set; }
    public string EmployeeName { get; set; } = "";
    public int? WorkspaceId { get; set; }
    public string WorkspaceName { get; set; } = "";
    public int? GroupId { get; set; }
    public string GroupName { get; set; } = "";
    public WorkTaskStatus Status { get; set; }
    public WorkTaskPriority Priority { get; set; }
    public decimal Progress { get; set; }
    public bool Leaf { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? CompletedDueAt { get; set; }
    public string? Result { get; set; }
    public bool Overdue { get; set; }
    public bool DueSoon { get; set; }
    public bool OnTime { get; set; }
    public bool Late { get; set; }
    public double? DurationMinutes { get; set; }
}
public sealed class WorkspaceReportSummary
{
    public int Total { get; set; }
    public int Leaves { get; set; }
    public int OpenLeaves { get; set; }
    public decimal? AverageProgress { get; set; }
    public int Completed { get; set; }
    public int Overdue { get; set; }
    public int DueSoon { get; set; }
    public int OnTime { get; set; }
    public int Late { get; set; }
    public int UnknownDeadline { get; set; }
    public int DurationSamples { get; set; }
    public double? AverageMinutes { get; set; }
    public int WithResult { get; set; }
}
public sealed class WorkspaceReportGroup
{
    public DateTime? PeriodTo { get; set; }
    public int Open { get; set; }
    public int Cancelled { get; set; }
    public int? Id { get; set; }
    public string Name { get; set; } = "";
    public int Total { get; set; }
    public int Leaves { get; set; }
    public int OpenLeaves { get; set; }
    public decimal? Progress { get; set; }
    public int Completed { get; set; }
    public int Overdue { get; set; }
}
public sealed record WorkspaceReportOption(int? Id, string Name);
public sealed class WorkspaceReviewSummary
{
    public int UniqueSubmitted { get; set; }
    public int UniqueAccepted { get; set; }
    public int UniqueReworked { get; set; }
    public decimal? AcceptanceRate => Accepted+Reworked==0?null:100m*Accepted/(Accepted+Reworked);
    public decimal? AverageRounds => UniqueSubmitted==0?null:(decimal)Submitted/UniqueSubmitted;
    // The old schema has no round counter or evidence that legacy history is complete.
    public decimal? FirstAcceptanceRate { get; set; }
    public int FirstDecisionSamples { get; set; }
    public int Submitted { get; set; }
    public int Pending { get; set; }
    public int Accepted { get; set; }
    public int Reworked { get; set; }
    public int Rated { get; set; }
    public double? AverageRating { get; set; }
}
public sealed class WorkspaceReportPage
{
    public string? DrillLabel { get; set; }
    public IReadOnlyList<WorkspaceReportFact> CompletedTasks { get; set; } = [];
    public WorkReportLayout Layout { get; set; } = new();
    public string PreferenceVersion { get; set; } = "";
    public Dictionary<string,WorkReportChart> Charts { get; set; } = [];
    public Dictionary<string,IReadOnlyList<WorkspaceReportOption>> Options { get; set; } = [];
    public IReadOnlyList<WorkReportComparison> Comparisons { get; set; } = [];
    public IReadOnlyList<WorkReportTimelineRow> Timeline { get; set; } = [];
    public IReadOnlyDictionary<string,IReadOnlyList<WorkspaceReportGroup>> ExportGroups { get; set; } = new Dictionary<string,IReadOnlyList<WorkspaceReportGroup>>();
    public string Panel { get; set; } = "report";
    public IReadOnlyList<WorkspaceReportGroup> StatusGroups { get; set; } = [];
    public WorkspaceReportFilter Filter { get; set; } = new();
    public WorkspaceReportSummary Summary { get; set; } = new();
    public WorkspaceReviewSummary Reviews { get; set; } = new();
    public IReadOnlyList<WorkspaceReportGroup> Groups { get; set; } = [];
    public IReadOnlyList<WorkspaceReportFact> Tasks { get; set; } = [];
    public int TaskCount { get; set; }
    public int GroupCount { get; set; }
    public bool CanExport { get; set; }
    public IReadOnlyList<WorkspaceReportOption> Employees { get; set; } = [];
    public IReadOnlyList<WorkspaceReportOption> Workspaces { get; set; } = [];
    public IReadOnlyList<WorkspaceReportOption> SourceGroups { get; set; } = [];
}
