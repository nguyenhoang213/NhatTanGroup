using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public bool AuthorizationScopeV2Enabled { get; set; }
    public bool AuthorizationScopeV2All { get; set; }
    public int[] AuthorizationScopeV2Branches { get; set; } = [];
    public int? AuthorizationScopeV2Department { get; set; }
    public int? AuthorizationScopeV2DepartmentBranch { get; set; }
    public int? AuthorizationScopeV2Self { get; set; }
    public bool AuthorizationPersonalGroupsV2Visible { get; set; } = true;
    private ScopeSnapshotV2? authorizationWriteScopeV2;
    public IDisposable SuspendAuthorizationScopeV2() => new ScopeSuspension(this);
    private sealed class ScopeSuspension : IDisposable
    {
        private readonly ApplicationDbContext context;
        private readonly bool previous;
        public ScopeSuspension(ApplicationDbContext context) { this.context = context; previous = context.AuthorizationScopeV2Enabled; context.AuthorizationScopeV2Enabled = false; }
        public void Dispose() => context.AuthorizationScopeV2Enabled = previous;
    }

    public void ConfigureAuthorizationScopeV2(AuthorizationStateV2 state, string controller, string action)
    {
        // Workflow and personal workspaces retain their dedicated exact-assignment/relationship predicates.
        AuthorizationScopeV2Enabled = controller is "Employee" or "EmployeeAddress" or "EmployeeEducation" or "EmployeeContract" or "CandidateApplicants"
            or "AccountManagement" or "Branch" or "WorkSchedule" or "WorkManagement" or "WorkReports" or "ManagedAttendance" or "Attendance";
        AuthorizationScopeV2Enabled |= controller == "EmployeeChangeRequests" && action == "Index" || controller == "Home" && action == "Management" || controller == "LeaveManagement" && action is "Balances" or "SetBalance";
        AuthorizationScopeV2Enabled |= controller == "SalarySettings";
        var scope = state.Account.VerifiedSuperAdmin ? new ScopeSnapshotV2(DataScopeV2.All, null, null, null, new HashSet<int>()) : state.Scope;
        if (controller == "EmployeeContract" && action is "Mine" or "MineDetails" or "MineDownload")
            scope = new(DataScopeV2.Self, state.Account.EmployeeId, state.Account.BranchId, state.Account.DepartmentId, new HashSet<int>());
        AuthorizationScopeV2All = scope?.Kind == DataScopeV2.All;
        AuthorizationScopeV2Branches = scope?.Kind == DataScopeV2.OwnBranch && scope.BranchId is int branch ? [branch] :
            scope?.Kind == DataScopeV2.CustomBranches ? scope.CustomBranches.ToArray() : [];
        AuthorizationScopeV2Department = scope?.Kind == DataScopeV2.OwnDepartment ? scope.DepartmentId : null;
        AuthorizationScopeV2DepartmentBranch = scope?.Kind == DataScopeV2.OwnDepartment ? scope.BranchId : null;
        AuthorizationScopeV2Self = scope?.Kind == DataScopeV2.Self ? scope.EmployeeId : null;
        authorizationWriteScopeV2 = AuthorizationScopeV2Enabled ? scope : null;
    }

    private void ValidateAuthorizationWritesV2()
    {
        if (!AuthorizationScopeV2Enabled || AuthorizationScopeV2All) return;
        var entries = ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        var employeeIds = new HashSet<int>();
        var proposed = new List<AuthorizationResourceV2>();
        foreach (var entry in entries)
        {
            var employeeProperty = entry.Metadata.FindProperty("EmployeeID") ?? entry.Metadata.FindProperty("EmployeeId");
            if (employeeProperty is not null)
            {
                if (entry.CurrentValues[employeeProperty.Name] is int current && current > 0) employeeIds.Add(current);
                if (entry.State != EntityState.Added && entry.OriginalValues[employeeProperty.Name] is int original && original > 0) employeeIds.Add(original);
            }
            if (entry.Entity is Employee employee)
                proposed.Add(new(employee.EmployeeID > 0 ? employee.EmployeeID : null, employee.BranchID, employee.DepartmentID));
        }
        // A fresh persisted read is deliberately inside the same transaction as SaveChanges/audit.
        // It catches a record moved outside scope after the action's initial resource authorization.
        var persisted = Employees.IgnoreQueryFilters().AsNoTracking().Where(e => employeeIds.Contains(e.EmployeeID))
            .Select(e => new AuthorizationResourceV2(e.EmployeeID, e.BranchID, e.DepartmentID)).ToArray();
        foreach (var resource in persisted.Concat(proposed))
            if (authorizationWriteScopeV2?.Allows(resource) != true)
                throw new UnauthorizedAccessException("Bản ghi đã thay đổi hoặc nằm ngoài phạm vi dữ liệu.");
        var departments = persisted.ToDictionary(e => e.EmployeeId!.Value, e => e.DepartmentId);
        foreach (var schedule in entries.Select(e => e.Entity).OfType<WorkSchedule>())
            if (authorizationWriteScopeV2?.Allows(new(schedule.EmployeeId, schedule.BranchId, departments.GetValueOrDefault(schedule.EmployeeId))) != true)
                throw new UnauthorizedAccessException("Lịch nằm ngoài phạm vi dữ liệu.");
    }

    private void ConfigureAuthorizationScopeModelV2(ModelBuilder builder)
    {
        builder.Entity<WorkPersonalGroup>().HasQueryFilter("AuthorizationV2Groups", e => AuthorizationPersonalGroupsV2Visible);
        ResourceFilter(builder, (Employee e) => e.EmployeeID, e => e.BranchID, e => e.DepartmentID);
        ResourceFilter(builder, (EmployeeSalaryVersion e) => e.EmployeeId, e => e.Employee.BranchID, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (EmployeeSalaryParameter e) => e.SalaryVersion.EmployeeId, e => e.SalaryVersion.Employee.BranchID, e => e.SalaryVersion.Employee.DepartmentID);
        ResourceFilter(builder, (EmployeeContract e) => e.EmployeeID, e => e.Employee.BranchID, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (EmployeeProfile e) => e.EmployeeID, e => e.Employee.BranchID, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (EmployeeEducation e) => e.EmployeeID, e => e.Employee.BranchID, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (EmployeeDocument e) => e.EmployeeID, e => e.Employee.BranchID, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (WorkSchedule e) => e.EmployeeId, e => e.BranchId, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (ScheduleReview e) => null, e => e.BranchId, e => null);
        ResourceFilter(builder, (ScheduleReviewItem e) => e.EmployeeId, e => e.Review.BranchId, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (WorkRequest e) => e.EmployeeId, e => e.BranchId, e => e.Employee.DepartmentID);
        ResourceFilter(builder, (EmployeeChangeRequest e) => e.EmployeeID, e => e.Employee.BranchID, e => e.Employee.DepartmentID);
        builder.Entity<WorkTask>().HasQueryFilter("AuthorizationV2Scope", e => !AuthorizationScopeV2Enabled || AuthorizationScopeV2All ||
            e.BranchId.HasValue && AuthorizationScopeV2Branches.Contains(e.BranchId.Value) ||
            AuthorizationScopeV2Department != null && e.DepartmentId == AuthorizationScopeV2Department && e.BranchId == AuthorizationScopeV2DepartmentBranch ||
            AuthorizationScopeV2Self != null && (e.CreatedByEmployeeId == AuthorizationScopeV2Self || e.AssignedToEmployeeId == AuthorizationScopeV2Self));
        ResourceFilter(builder, (ApplicationUser e) => e.EmployeeID, e => e.Employee == null ? null : e.Employee.BranchID,
            e => e.Employee == null ? null : e.Employee.DepartmentID);
        ResourceFilter(builder, (Branch e) => null, e => e.BranchId, e => AuthorizationScopeV2Department);
        // Candidate metadata is shared; branch memberships returned in the result remain scoped as well.
        builder.Entity<CandidateApplicant>().HasQueryFilter("AuthorizationV2Scope", e => !AuthorizationScopeV2Enabled || AuthorizationScopeV2All ||
            e.Branches.Any(b => AuthorizationScopeV2Branches.Contains(b.BranchId) || AuthorizationScopeV2DepartmentBranch == b.BranchId));
        builder.Entity<CandidateApplicantBranch>().HasQueryFilter("AuthorizationV2Scope", e => !AuthorizationScopeV2Enabled || AuthorizationScopeV2All ||
            AuthorizationScopeV2Branches.Contains(e.BranchId) || AuthorizationScopeV2DepartmentBranch == e.BranchId);
    }

    // Context properties are query parameters, never constants captured from the first model instance.
    private void ResourceFilter<T>(ModelBuilder builder, Expression<Func<T, int?>> employee,
        Expression<Func<T, int?>> branch, Expression<Func<T, int?>> department) where T : class
    {
        var row = Expression.Parameter(typeof(T), "row");
        Expression Body(Expression<Func<T, int?>> selector) => new ScopeParameter(selector.Parameters[0], row).Visit(selector.Body)!;
        Expression Property(string name) => Expression.Property(Expression.Constant(this), name);
        var employeeBody = Body(employee); var branchBody = Body(branch); var departmentBody = Body(department);
        var branchList = Expression.AndAlso(Expression.Property(branchBody, "HasValue"), Expression.Call(typeof(Enumerable), "Contains", [typeof(int)],
            Property(nameof(AuthorizationScopeV2Branches)), Expression.Property(branchBody, "Value")));
        var ownDepartment = Expression.AndAlso(Expression.NotEqual(Property(nameof(AuthorizationScopeV2Department)), Expression.Constant(null, typeof(int?))),
            Expression.AndAlso(Expression.Equal(departmentBody, Property(nameof(AuthorizationScopeV2Department))), Expression.Equal(branchBody, Property(nameof(AuthorizationScopeV2DepartmentBranch)))));
        var self = Expression.AndAlso(Expression.NotEqual(Property(nameof(AuthorizationScopeV2Self)), Expression.Constant(null, typeof(int?))),
            Expression.Equal(employeeBody, Property(nameof(AuthorizationScopeV2Self))));
        var predicate = Expression.OrElse(Expression.Not(Property(nameof(AuthorizationScopeV2Enabled))), Expression.OrElse(Property(nameof(AuthorizationScopeV2All)),
            Expression.OrElse(branchList, Expression.OrElse(ownDepartment, self))));
        builder.Entity<T>().HasQueryFilter("AuthorizationV2Scope", Expression.Lambda<Func<T, bool>>(predicate, row));
    }
    private sealed class ScopeParameter(ParameterExpression original, ParameterExpression replacement) : ExpressionVisitor
    { protected override Expression VisitParameter(ParameterExpression node) => node == original ? replacement : node; }
}
