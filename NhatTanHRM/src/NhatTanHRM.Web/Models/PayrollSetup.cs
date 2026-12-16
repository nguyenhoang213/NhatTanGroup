using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Models;

public sealed class PayrollComponent
{
    public long Id { get; set; }
    [MaxLength(64)] public string Code { get; set; } = "";
    [MaxLength(150)] public string Name { get; set; } = "";
    public PayrollValueGroup Group { get; set; }
    public PayrollValueSource Source { get; set; }
    [MaxLength(30)] public string Unit { get; set; } = "đồng";
    public decimal? DefaultValue { get; set; }
    [MaxLength(2048)] public string? Formula { get; set; }
    public int? RoundingDigits { get; set; }
    public bool Required { get; set; } = true;
    public bool ShowOnPayslip { get; set; } = true;
    public int SortOrder { get; set; }
    [MaxLength(1000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; }
    [MaxLength(450)] public string UpdatedBy { get; set; } = "";
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class PayrollTemplate
{
    public long Id { get; set; }
    [MaxLength(64)] public string Code { get; set; } = "";
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(1000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public int LatestVersion { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<PayrollTemplateVersion> Versions { get; set; } = [];
}

public sealed class PayrollTemplateVersion
{
    public long Id { get; set; }
    [MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(1000)] public string? Description { get; set; }
    public long TemplateId { get; set; }
    public PayrollTemplate Template { get; set; } = null!;
    public int Number { get; set; }
    public int TotalRoundingDigits { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public PayrollShortfallPolicy ShortfallPolicy { get; set; }
    public PayrollExcessPolicy ExcessPolicy { get; set; }
    public decimal? ExcessFactor { get; set; }
    [MaxLength(2048)] public string? FixedSalaryCondition { get; set; }
    [MaxLength(2048)] public string? CustomBaseFormula { get; set; }
    [MaxLength(2048)] public string? CustomExcessFormula { get; set; }
    public bool CustomOverlapReviewed { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    public List<PayrollTemplateComponent> Components { get; set; } = [];
}

public sealed class PayrollTemplateComponent
{
    public long Id { get; set; }
    public long TemplateVersionId { get; set; }
    public PayrollTemplateVersion TemplateVersion { get; set; } = null!;
    public long ComponentId { get; set; }
    public PayrollComponent Component { get; set; } = null!;
    [MaxLength(64)] public string Code { get; set; } = "";
    [MaxLength(150)] public string DisplayName { get; set; } = "";
    public PayrollValueGroup Group { get; set; }
    public PayrollValueSource Source { get; set; }
    [MaxLength(30)] public string Unit { get; set; } = "";
    [MaxLength(2048)] public string? Formula { get; set; }
    public decimal? DefaultValue { get; set; }
    public int? RoundingDigits { get; set; }
    public bool Required { get; set; }
    public bool ShowOnPayslip { get; set; }
    public bool ShowInTable { get; set; } = true;
    public int SortOrder { get; set; }
}

// Each row is an effective version. Only a superseded open-ended row may have its end date closed.
public sealed class EmployeeSalaryVersion
{
    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public long TemplateVersionId { get; set; }
    public PayrollTemplateVersion TemplateVersion { get; set; } = null!;
    public decimal MonthlySalary { get; set; }
    public decimal RequiredDays { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveUntil { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public Guid RequestId { get; set; }
    public string? RequestPayloadJson { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<EmployeeSalaryParameter> Parameters { get; set; } = [];
}

public sealed class EmployeeSalaryParameter
{
    public long SalaryVersionId { get; set; }
    public EmployeeSalaryVersion SalaryVersion { get; set; } = null!;
    [MaxLength(64)] public string Code { get; set; } = "";
    public decimal Value { get; set; }
}
