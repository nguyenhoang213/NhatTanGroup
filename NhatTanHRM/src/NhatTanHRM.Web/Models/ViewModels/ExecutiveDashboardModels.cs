using System.ComponentModel.DataAnnotations;
namespace NhatTanHRM.Models.ViewModels;

public sealed record ExecutiveFilter
{
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public int? BranchId { get; init; }
    public int? DepartmentId { get; init; }
    public int? TemplateId { get; init; }
    public int? ScheduleId { get; init; }
    public DateTime? AsOf { get; init; }
    public int Page { get; init; } = 1;
}
public sealed record ExecutiveOption(int Id, string Name);
public sealed record ExecutivePage(ExecutiveFilter Filter, IReadOnlyList<ExecutiveOption> Branches,
    IReadOnlyList<ExecutiveOption> Departments, IReadOnlyList<string> Groups, IReadOnlyList<string> Hidden, string PreferenceVersion);
public sealed record ExecutiveMetric(string Key, string Title, decimal? Value, string Unit, string Basis, decimal? Previous = null);
public sealed record ExecutiveSeries(string Name, IReadOnlyList<decimal?> Values);
public sealed record ExecutiveChart(string Key, string Title, string Type, IReadOnlyList<string> Labels,
    IReadOnlyList<ExecutiveSeries> Series, string? Note = null);
public sealed record ExecutiveBranchFacts(int BranchId)
{
    public int? Employees { get; init; }
    public decimal? Attendance { get; init; }
    public int? InProgress { get; init; }
    public int? Overdue { get; init; }
    public decimal? OnTime { get; init; }
    public decimal? Reports { get; init; }
    public decimal? Payroll { get; init; }
    public int? Alerts { get; init; }
}
public sealed record ExecutiveItem(string Title, string Detail, string? Url = null, int? BranchId = null, decimal? Value = null);
public sealed record ExecutiveReportRow(int Id, string Title, string Branch, DateTime? DueAt,
    DateTime? SubmittedAt, bool Overdue, string? Template);
public sealed class ExecutiveBlock
{
    public string Group { get; init; } = "";
    public DateTime AsOf { get; init; }
    public List<ExecutiveMetric> Metrics { get; } = [];
    public List<ExecutiveChart> Charts { get; } = [];
    public List<ExecutiveBranchFacts> Branches { get; } = [];
    public List<ExecutiveItem> Items { get; } = [];
    public List<string> Notes { get; } = [];
    public List<ExecutiveReportRow> Reports { get; } = [];
    public List<ExecutiveOption> Templates { get; } = [];
    public List<ExecutiveOption> Schedules { get; } = [];
    public int Total { get; set; }
}
public sealed record ExecutiveDetailRow(string Name, string Branch, string Detail, string? Url = null);
public sealed record ExecutiveDetails(string Title, ExecutiveFilter Filter, string Metric, int Total,
    IReadOnlyList<ExecutiveDetailRow> Rows, string Basis);
public sealed class ExecutivePreferenceForm
{
    [Required] public string[] Hidden { get; set; } = [];
    [StringLength(100)] public string RowVersion { get; set; } = "";
}
