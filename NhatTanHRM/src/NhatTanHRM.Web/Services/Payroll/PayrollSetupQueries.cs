using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public static class PayrollSetupQueries
{
    public static IQueryable<SalaryFilterOption> Departments(IQueryable<Employee> employees) => employees.Where(e => e.DepartmentID != null)
        .Select(e => new { Id = e.DepartmentID!.Value, Name = e.Department.DepartmentName }).Distinct().OrderBy(e => e.Name)
        .Select(e => new SalaryFilterOption(e.Id, e.Name));
    public static IQueryable<SalaryFilterOption> Positions(IQueryable<Employee> employees) => employees.Where(e => e.PositionID != null)
        .Select(e => new { Id = e.PositionID!.Value, Name = e.Position.PositionName }).Distinct().OrderBy(e => e.Name)
        .Select(e => new SalaryFilterOption(e.Id, e.Name));
}
