using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum WorkReportFieldType { Text=1, Number, Money, Percentage, Date, Choice, File, Multiline, Boolean, MultiChoice, DateTime, Email, Url }
public enum WorkReportAggregate { None=0, Sum, Average, Maximum, Minimum, Count, WeightedAverage }
public sealed class WorkReportField
{
    public string? IndicatorCode { get; set; }
    public string? Description { get; set; }
    public string? Help { get; set; }
    public string? DefaultValue { get; set; }
    public decimal? Min { get; set; }
    public decimal? Max { get; set; }
    public int? MinLength { get; set; }
    public int? MaxLength { get; set; }
    public int? Precision { get; set; }
    public WorkReportInputSource InputSource { get; set; }
    public string? SourceCode { get; set; }
    public WorkReportSourceScope SourceScope { get; set; }=WorkReportSourceScope.Leaves;
    public WorkReportSourceCondition SourceCondition { get; set; }
    public bool RequireAllSources { get; set; }
    public bool UseTaskWeights { get; set; }=true;
    public decimal SourceWeight { get; set; }=1;
    public string? SourceWeightCode { get; set; }
    public int[] SourceNodeKeys { get; set; }=[];
    public int[] SourceTaskIds { get; set; }=[];
    public string Key { get; set; } = "f"+Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public WorkReportFieldType Type { get; set; } = WorkReportFieldType.Text;
    public string? Unit { get; set; }
    public bool Required { get; set; }
    public int Order { get; set; }
    public string? Options { get; set; }
    public WorkReportAggregate Aggregate { get; set; }
}
public sealed class WorkTaskReportSchema
{
    public int WorkTaskId { get; set; }
    public WorkTask Task { get; set; } = null!;
    public int Version { get; set; } = 1;
    [MaxLength(32768)] public string SchemaJson { get; set; } = "[]";
    public int CreatedByEmployeeId { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
public sealed class WorkTaskReportSubmission
{
    public long Id { get; set; }
    public int WorkTaskId { get; set; }
    public WorkTask Task { get; set; } = null!;
    public int SchemaVersion { get; set; }
    [MaxLength(32768)] public string SchemaJson { get; set; } = "[]";
    [MaxLength(65536)] public string ValuesJson { get; set; } = "{}";
    public int SubmittedByEmployeeId { get; set; }
    public DateTime SubmittedAtUtc { get; set; } = DateTime.UtcNow;
}
