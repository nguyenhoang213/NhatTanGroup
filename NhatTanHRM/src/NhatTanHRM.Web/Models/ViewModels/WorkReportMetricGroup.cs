using NhatTanHRM.Services;
namespace NhatTanHRM.Models.ViewModels;
public sealed record WorkReportMetricGroup(WorkspaceReportFilter Filter,IReadOnlyList<WorkReportMetric> Metrics,string Title);
