namespace NhatTanHRM.Services;

public static class WorkTaskAccess
{
    public static bool CanDeletePersonal(int? actorEmployeeId, int? creatorEmployeeId) =>
        actorEmployeeId.HasValue && actorEmployeeId.Value == creatorEmployeeId;

    public static bool CanManage(PermissionScopeSnapshot? scope, int? creatorEmployeeId,
        int? branchId, int? departmentId) =>
        scope is not null && scope.Allows(scope.EmployeeId, branchId, departmentId, creatorEmployeeId);

    public static bool CanViewManaged(PermissionScopeSnapshot? scope, int? creatorEmployeeId,
        int assignedEmployeeId, int? branchId, int? departmentId) =>
        CanManage(scope, creatorEmployeeId, branchId, departmentId) ||
        scope is not null && scope.Allows(scope.EmployeeId, branchId, departmentId, assignedEmployeeId);
}
