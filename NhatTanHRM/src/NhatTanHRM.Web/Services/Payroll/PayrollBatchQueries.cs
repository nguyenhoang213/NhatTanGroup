using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Payroll;

public static class PayrollBatchQueries
{
    public static IQueryable<PayrollEmployeeResult> PaymentResults(IQueryable<PayrollEmployeeResult> query,
        DateOnly month, int[] allowedBranches, int? branchId) => query.Where(r =>
            r.BatchVersion.Batch.Month == month && allowedBranches.Contains(r.BatchVersion.Batch.BranchId) &&
            (!branchId.HasValue || r.BatchVersion.Batch.BranchId == branchId.Value) &&
            r.BatchVersion.Number == r.BatchVersion.Batch.OfficialVersion && r.BatchVersion.Status == PayrollBatchStatus.Closed);

    public static IQueryable<PayrollEmployeeResult> Grid(IQueryable<PayrollEmployeeResult> query) => query.AsNoTracking().OrderBy(r=>r.EmployeeCode)
        .Select(r => new PayrollEmployeeResult { Id=r.Id,BatchVersionId=r.BatchVersionId,EmployeeId=r.EmployeeId,EmployeeCode=r.EmployeeCode,EmployeeName=r.EmployeeName,
            DepartmentId=r.DepartmentId,DepartmentName=r.DepartmentName,PositionId=r.PositionId,PositionName=r.PositionName,TemplateVersionId=r.TemplateVersionId,
            TotalIncome=r.TotalIncome,TotalDeductions=r.TotalDeductions,Net=r.Net,Error=r.Error,CalculatedAt=r.CalculatedAt,SalaryJson=r.SalaryJson,AttendanceJson=r.AttendanceJson,
            Values=r.Values.Where(v=>v.ShowInTable || v.Source==PayrollValueSource.System).ToList() }).AsSplitQuery();
}
