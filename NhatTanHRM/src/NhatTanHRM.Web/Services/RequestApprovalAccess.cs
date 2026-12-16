using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class RequestApprovalAccess
{
    public static Task<bool> IsProtectedEmployee(ApplicationDbContext db, int? employeeId) =>
        employeeId is null ? Task.FromResult(false) : db.Employees.AnyAsync(row => row.EmployeeID == employeeId &&
            (row.Position != null && row.Position.CanApproveAllDepartments ||
                db.Set<DepartmentRequestReviewer>().Any(reviewer => reviewer.EmployeeId == row.EmployeeID)));

    public static IQueryable<WorkRequest> InScope(ApplicationDbContext db, int? employeeId, int? branchId,
        bool global, bool branchAdmin, bool includeOwn)
    {
        var reviewers = db.Set<DepartmentRequestReviewer>();
        return db.WorkRequests.Where(row => includeOwn && row.EmployeeId == employeeId ||
            row.EmployeeId != employeeId && (global ||
                employeeId != null && reviewers.Any(reviewer =>
                    reviewer.DepartmentId == row.Employee.DepartmentID && reviewer.EmployeeId == employeeId) ||
                branchAdmin && branchId != null && row.BranchId == branchId && !reviewers.Any(reviewer =>
                    reviewer.DepartmentId == row.Employee.DepartmentID && reviewer.EmployeeId != row.EmployeeId)));
    }
}
