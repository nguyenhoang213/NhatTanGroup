using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NhatTanHRM.Models.ViewModels;

public class PayrollBatchCommand
{
    public int BranchId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    [MaxLength(100)] public string RowVersion { get; set; } = "";
    [MaxLength(500)] public string? Reason { get; set; }
    public bool ManualAmountsConfirmed { get; set; }
    public int[] EmployeeIds { get; set; } = [];
}
public sealed class PayrollManualCommand : PayrollBatchCommand
{
    public int EmployeeId { get; set; }
    [Required, MaxLength(64)] public string Code { get; set; } = "";
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] public decimal Value { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
}
public sealed record PayrollBatchBranch(int Id, string Name, PayrollBatch? Batch, PayrollBatchVersion? Version,
    IReadOnlyList<PayrollEmployeeResult> Results, IReadOnlySet<string> Actions, string? SourceWarning)
{
    public IReadOnlyList<PayrollGridColumn> Columns { get; init; } = [];
}
public sealed record PayrollGridColumn(string Code,string Name,Services.Payroll.PayrollValueGroup Group,Services.Payroll.PayrollValueSource Source,IReadOnlySet<long> TemplateIds,int SortOrder)
{
    public IReadOnlyDictionary<long,Services.Payroll.PayrollValueSource> Sources { get; init; } = new Dictionary<long,Services.Payroll.PayrollValueSource>();
}
public sealed record PayrollBatchPage(DateOnly Month, IReadOnlyList<PayrollBatchBranch> Branches);
public sealed record PayrollResultDetail(PayrollEmployeeResult Result, PayrollTemplateVersion? Template,
    IReadOnlyList<PayrollManualInput> Manual, string BatchToken, bool CanIncome, bool CanDeduction)
{
    public IReadOnlyList<AuditLog> History { get; init; } = [];
}
