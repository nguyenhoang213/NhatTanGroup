using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Models;

public enum PayrollBatchStatus { Draft, PendingLevel1, PendingLevel2, Returned, Closed }
public sealed class PayrollBatch
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public DateOnly Month { get; set; }
    public int LatestVersion { get; set; }
    public int? OfficialVersion { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
public sealed class PayrollBatchVersion
{
    public long Id { get; set; }
    public long BatchId { get; set; }
    public PayrollBatch Batch { get; set; } = null!;
    public int Number { get; set; }
    public PayrollBatchStatus Status { get; set; }
    public long? AttendanceVersionId { get; set; }
    public AttendanceClosingVersion? AttendanceVersion { get; set; }
    public int? AttendanceRevision { get; set; }
    public DateTimeOffset? CalculatedAt { get; set; }
    public DateTimeOffset? FrozenAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
    public bool ManualAmountsConfirmed { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
public sealed class PayrollEmployeeResult
{
    public long Id { get; set; }
    public long BatchVersionId { get; set; }
    public PayrollBatchVersion BatchVersion { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    [MaxLength(20)] public string EmployeeCode { get; set; } = "";
    [MaxLength(150)] public string EmployeeName { get; set; } = "";
    public int? DepartmentId { get; set; }
    [MaxLength(100)] public string? DepartmentName { get; set; }
    public int? PositionId { get; set; }
    [MaxLength(100)] public string? PositionName { get; set; }
    public long? SalaryVersionId { get; set; }
    public EmployeeSalaryVersion? SalaryVersion { get; set; }
    public long? TemplateVersionId { get; set; }
    public PayrollTemplateVersion? TemplateVersion { get; set; }
    public byte[]? SalarySourceToken { get; set; }
    public decimal TotalIncome { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal Net { get; set; }
    [MaxLength(2000)] public string? Error { get; set; }
    public string TraceJson { get; set; } = "[]";
    public string AttendanceJson { get; set; } = "{}";
    public string SalaryJson { get; set; } = "{}";
    public DateTimeOffset? CalculatedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<PayrollEmployeeValue> Values { get; set; } = [];
}
public sealed class PayrollEmployeeValue
{
    public long ResultId { get; set; }
    public PayrollEmployeeResult Result { get; set; } = null!;
    [MaxLength(64)] public string Code { get; set; } = "";
    [MaxLength(150)] public string Name { get; set; } = "";
    public PayrollValueGroup Group { get; set; }
    public PayrollValueSource Source { get; set; }
    public decimal Value { get; set; }
    public bool ShowOnPayslip { get; set; }
    public bool ShowInTable { get; set; }
    public int SortOrder { get; set; }
}
public sealed class PayrollManualInput
{
    public long BatchVersionId { get; set; }
    public PayrollBatchVersion BatchVersion { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    [MaxLength(64)] public string Code { get; set; } = "";
    public decimal Value { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [MaxLength(450)] public string UpdatedBy { get; set; } = "";
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
