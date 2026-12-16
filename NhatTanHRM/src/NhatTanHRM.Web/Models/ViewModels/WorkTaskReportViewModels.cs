using NhatTanHRM.Models;
namespace NhatTanHRM.Models.ViewModels;
public sealed class WorkReportFormModel
{
    public int TaskId { get; set; }
    public string RowVersion { get; set; } = "";
    public List<WorkReportField> Fields { get; set; } = [];
    public bool ApplyToChildren { get; set; }
}
public sealed class WorkReportValueInput
{
    public string Key { get; set; } = "";
    public string? Value { get; set; }
}
public sealed class WorkReportSubmissionModel
{
    public bool IsDraft { get; set; }
    public int TaskId { get; set; }
    public string RowVersion { get; set; } = "";
    public int SchemaVersion { get; set; }
    public List<WorkReportValueInput> Values { get; set; } = [];
}
public sealed record WorkReportAggregateRow(string Key,string Name,string? Unit,WorkReportAggregate Operation,decimal? Value,int Samples);
public sealed class WorkReportDetail
{
    public IReadOnlyList<WorkTaskReportSubmission> History { get; set; }=[];
    public IReadOnlyList<WorkReportSourceRow> Sources { get; set; }=[];
    public int Received { get; set; }
    public bool Provisional { get; set; }
    public IReadOnlyList<WorkReportField> Fields { get; set; } = [];
    public int SchemaVersion { get; set; }
    public Dictionary<string,string?> Values { get; set; } = [];
    public bool CanManage { get; set; }
    public bool CanSubmit { get; set; }
    public bool CanAggregate { get; set; }
    public IReadOnlyList<WorkReportAggregateRow> Aggregates { get; set; } = [];
}
public sealed record WorkReportSourceRow(int TaskId,string Title,string State,DateTime? SubmittedAt,IReadOnlyDictionary<string,string?> Values);
