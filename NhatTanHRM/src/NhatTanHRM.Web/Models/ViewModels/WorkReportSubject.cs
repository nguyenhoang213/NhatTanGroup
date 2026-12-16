namespace NhatTanHRM.Models.ViewModels;

public sealed class WorkReportSubject
{
    public WorkspaceReportFilter Filter { get; init; } = new();
    public string Name { get; init; } = "";
    public string View { get; init; } = "list";
    public string GroupBy { get; init; } = "source";
    public WorkspaceReportSummary Summary { get; init; } = new();
    public int Total { get; init; }
    public IReadOnlyList<WorkTaskListItem> Tasks { get; init; } = [];
    public IReadOnlyDictionary<int,IReadOnlyList<WorkTaskListItem>> Children { get; init; } = new Dictionary<int,IReadOnlyList<WorkTaskListItem>>();
}
