using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261202050000_AddPersonalAttendanceViewPermission")]
public sealed class AddPersonalAttendanceViewPermission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
INSERT INTO Permissions(Code, ModuleName, Name, Description, DisplayOrder, IsActive, ModuleCode, ActionCode, ActionType, SortOrder)
SELECT N'PersonalAttendance.View', N'Chấm công cá nhân', N'Xem chấm công của tôi',
       N'Xem lịch ca, các lần chấm công, nghỉ phép và tăng ca của chính nhân viên.',
       93, 1, N'PersonalAttendance', N'View', N'View', 93
WHERE NOT EXISTS (SELECT 1 FROM Permissions WHERE Code = N'PersonalAttendance.View');

INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT role.Id, permission.Id, 4
FROM AspNetRoles role CROSS JOIN Permissions permission
WHERE role.NormalizedName IN (N'EMPLOYEE', N'ADMIN')
  AND permission.Code = N'PersonalAttendance.View'
  AND NOT EXISTS (SELECT 1 FROM RolePermissions existing
                  WHERE existing.RoleId = role.Id AND existing.PermissionId = permission.Id);
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
DELETE FROM RolePermissions WHERE PermissionId IN (SELECT Id FROM Permissions WHERE Code = N'PersonalAttendance.View');
DELETE FROM UserPermissions WHERE PermissionId IN (SELECT Id FROM Permissions WHERE Code = N'PersonalAttendance.View');
DELETE FROM Permissions WHERE Code = N'PersonalAttendance.View';
""");
    }
}
