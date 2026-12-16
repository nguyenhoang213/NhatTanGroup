using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Models.ViewModels;

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class PayrollComponentForm : IValidatableObject
{
    public long Id { get; set; }
    [Required, RegularExpression("^[A-Z][A-Z0-9_]{0,63}$", ErrorMessage = "Mã dùng chữ hoa, số, dấu gạch dưới; bắt đầu bằng chữ.")]
    public string Code { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    public PayrollValueGroup Group { get; set; }
    public PayrollValueSource Source { get; set; }
    [StringLength(30)] public string Unit { get; set; } = "đồng";
    public decimal? DefaultValue { get; set; }
    [StringLength(2048)] public string? Formula { get; set; }
    public int? RoundingDigits { get; set; }
    public bool Required { get; set; } = true;
    public bool ShowOnPayslip { get; set; } = true;
    public int SortOrder { get; set; }
    [StringLength(1000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    [StringLength(100)] public string? RowVersion { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Id != 0 && string.IsNullOrWhiteSpace(RowVersion))
            yield return new ValidationResult("Thiếu phiên bản thành phần lương. Hãy tải lại trang trước khi sửa.", [nameof(RowVersion)]);
    }
}
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class PayrollTemplateLineForm
{
    public long ComponentId { get; set; }
    [Required, StringLength(150)] public string DisplayName { get; set; } = "";
    public PayrollValueSource Source { get; set; }
    [StringLength(2048)] public string? Formula { get; set; }
    public decimal? DefaultValue { get; set; }
    public int? RoundingDigits { get; set; }
    public bool Required { get; set; } = true;
    public bool ShowOnPayslip { get; set; } = true;
    public bool ShowInTable { get; set; } = true;
    public int SortOrder { get; set; }
}
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class PayrollTemplateForm : IValidatableObject
{
    public long Id { get; set; }
    [Required, RegularExpression("^[A-Z][A-Z0-9_]{0,63}$")] public string Code { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateOnly EffectiveFrom { get; set; }
    [Range(0,12,ErrorMessage="Làm tròn tổng từ 0 đến 12 chữ số.")]public int TotalRoundingDigits { get; set; }
    public PayrollShortfallPolicy Shortfall { get; set; }
    public PayrollExcessPolicy Excess { get; set; }
    public decimal? ExcessFactor { get; set; }
    [StringLength(2048)] public string? FixedSalaryCondition { get; set; }
    [StringLength(2048)] public string? CustomBaseFormula { get; set; }
    [StringLength(2048)] public string? CustomExcessFormula { get; set; }
    public bool CustomOverlapReviewed { get; set; }
    [StringLength(100)] public string? RowVersion { get; set; }
    [MaxLength(250)] public List<PayrollTemplateLineForm> Lines { get; set; } = [];
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Id != 0 && string.IsNullOrWhiteSpace(RowVersion))
            yield return new ValidationResult("Thiếu phiên bản mẫu lương. Hãy tải lại trang trước khi sửa.", [nameof(RowVersion)]);
    }
}
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class SalaryVersionForm
{
    public int EmployeeId { get; set; }
    public long? ExpectedVersionId { get; set; }
    public Guid RequestId { get; set; }
    public long TemplateVersionId { get; set; }
    public decimal MonthlySalary { get; set; }
    public decimal RequiredDays { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveUntil { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
    [Required, StringLength(500)] public string Reason { get; set; } = "";
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] public Dictionary<string, decimal> Parameters { get; set; } = [];
}
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class SalaryBulkForm
{
    [MinLength(1), MaxLength(500)] public int[] EmployeeIds { get; set; } = [];
    public Guid RequestId { get; set; }
    public Dictionary<int, long?> ExpectedVersions { get; set; } = [];
    public decimal? RequiredDays { get; set; }
    public long? TemplateVersionId { get; set; }
    public decimal? SalaryAdjustment { get; set; }
    public bool AdjustmentIsPercent { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    [Required, StringLength(500)] public string Reason { get; set; } = "";
}
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class PayrollFormulaPreviewForm
{
    [Required, StringLength(2048)] public string Formula { get; set; } = "";
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] public Dictionary<string, decimal> Values { get; set; } = [];
}
public sealed record SalaryEmployeeRow(int Id, string Code, string Name, int? BranchId, string Branch,
    int? DepartmentId, string? Department, int? PositionId, string? Position, EmployeeSalaryVersion? Configuration);
public sealed record SalarySettingsPage(DateOnly On, string? Search, int? BranchId, bool MissingOnly,
    IReadOnlyList<SalaryEmployeeRow> Employees, IReadOnlyList<PayrollTemplateVersion> Templates,
    bool CanEdit, bool CanBulk, bool CanExport, int Page, int Total)
{
    public IReadOnlyList<SalaryFilterOption> BranchOptions { get; init; } = [];
    public IReadOnlyList<SalaryFilterOption> DepartmentOptions { get; init; } = [];
    public IReadOnlyList<SalaryFilterOption> PositionOptions { get; init; } = [];
}
public sealed record SalaryFilterOption(int Id, string Name);
public sealed record PayrollTemplateEditor(PayrollTemplateForm Form, IReadOnlyList<PayrollComponent> Components);
public sealed record SalaryEmployeeDetail(int EmployeeId, string Code, string Name,
    IReadOnlyList<EmployeeSalaryVersion> Versions, IReadOnlyList<PayrollTemplateVersion> Templates, bool CanEdit);
public sealed class PayrollSalaryImportConfirm
{
    [Required, MaxLength(2_000_000)] public string Token { get; set; } = "";
}
public sealed record PayrollSalaryExcelRow(int Row, string EmployeeCode, decimal? MonthlySalary, decimal? RequiredDays,
    string TemplateCode, int? TemplateVersion, DateOnly? EffectiveFrom, DateOnly? EffectiveUntil,
    string Reason, string? Note, Dictionary<string, decimal> Parameters, IReadOnlyList<string> Errors);
