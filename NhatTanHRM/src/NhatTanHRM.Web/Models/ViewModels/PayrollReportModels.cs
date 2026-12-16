using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Models.ViewModels;

public sealed class PayrollReportFilter
{
    public int Year { get; set; }
    public int Month { get; set; }
    public int Quarter { get; set; }=1;
    [MaxLength(10)]public string Period { get; set; }="month";
    public int? BranchId { get; set; }
    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public int? EmployeeId { get; set; }
    public long? TemplateId { get; set; }
    [MaxLength(64)]public string? Component { get; set; }
    [MaxLength(20)]public string? PaymentStatus { get; set; }
    public int Page { get; set; }=1;
}
public sealed record PayrollReportRow(long ResultId,long BatchId,DateOnly Month,int BranchId,string Branch,int EmployeeId,string Code,string Name,
    string? Department,string? Position,string Template,decimal Income,decimal Deductions,decimal Net,decimal Paid,string PaymentStatus,int Version)
{
    public decimal Remaining=>Net-Paid;
    public decimal MonthlySalary { get; init; }
    public decimal RequiredDays { get; init; }
    public decimal? PaidDays { get; init; }
    public decimal? MissingDays { get; init; }
    public decimal? ExcessDays { get; init; }
}
public sealed record PayrollComponentTotal(string Code,string Name,PayrollValueGroup Group,decimal Amount);
public sealed record PayrollReportPage(PayrollReportFilter Filter,DateOnly From,DateOnly Until,IReadOnlyList<PayrollReportRow> Rows,
    IReadOnlyList<PayrollComponentTotal> Components,int Total,int Page,decimal Income,decimal Deductions,decimal Net,decimal Paid)
{
    public PayrollReportOptions Options { get; init; } = new([],[],[],[],[]);
    public string? Error { get; init; }
}
public sealed record PayrollReportOptions(IReadOnlyList<SalaryFilterOption> Branches,IReadOnlyList<SalaryFilterOption> Departments,
    IReadOnlyList<SalaryFilterOption> Positions,IReadOnlyList<SalaryFilterOption> Employees,IReadOnlyList<PayrollTemplateOption> Templates);
public sealed record PayrollTemplateOption(long Id,string Name);
public sealed record PayrollMonthTotal(DateOnly Month,decimal Income,decimal Deductions,decimal Net,int Employees);
public sealed record PayrollBranchTotal(int Id,string Name,decimal Income,decimal Net);
public sealed record PayrollOverview(DateOnly Month,decimal Income,decimal Deductions,decimal Net,decimal Paid,int Employees,int MissingSalary,
    int Draft,int Pending,int Closed,IReadOnlyList<PayrollMonthTotal> Months,IReadOnlyList<PayrollBranchTotal> Branches,IReadOnlyList<PayrollComponentTotal> Components);
