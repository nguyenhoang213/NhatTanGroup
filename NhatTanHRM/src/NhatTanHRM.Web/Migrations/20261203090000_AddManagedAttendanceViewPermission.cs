using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261203090000_AddManagedAttendanceViewPermission")]
public sealed class AddManagedAttendanceViewPermission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
INSERT INTO Permissions(Code, ModuleName, Name, Description, DisplayOrder, IsActive, ModuleCode, ActionCode, ActionType, SortOrder)
SELECT N'ManagedAttendance.View', N'Quản lý chấm công', N'Xem chấm công nhân viên',
       N'Xem bảng chấm công theo phạm vi dữ liệu được cấp cho vai trò hoặc tài khoản.',
       94, 1, N'ManagedAttendance', N'View', N'View', 94
WHERE NOT EXISTS (SELECT 1 FROM Permissions WHERE Code = N'ManagedAttendance.View');

INSERT INTO AspNetRoles(Id, Name, NormalizedName, ConcurrencyStamp)
SELECT CONVERT(nvarchar(450), NEWID()), role.Name, role.NormalizedName, CONVERT(nvarchar(36), NEWID())
FROM (VALUES (N'Nhân viên văn phòng', N'NHÂN VIÊN VĂN PHÒNG'),
             (N'Trưởng chi nhánh', N'TRƯỞNG CHI NHÁNH')) role(Name, NormalizedName)
WHERE NOT EXISTS (SELECT 1 FROM AspNetRoles existing WHERE existing.NormalizedName = role.NormalizedName);

INSERT INTO RoleMetadata(RoleId, Code, Description, IsActive, CreatedAtUtc)
SELECT role.Id, seed.Code, seed.Description, 1, SYSUTCDATETIME()
FROM (VALUES (N'NHÂN VIÊN VĂN PHÒNG', N'VT-ATTEND-OFFICE', N'Xem chấm công toàn công ty.'),
             (N'TRƯỞNG CHI NHÁNH', N'VT-ATTEND-BRANCH', N'Xem chấm công nhân viên thuộc chi nhánh của mình.')) seed(NormalizedName, Code, Description)
JOIN AspNetRoles role ON role.NormalizedName = seed.NormalizedName
WHERE NOT EXISTS (SELECT 1 FROM RoleMetadata existing WHERE existing.RoleId = role.Id);

INSERT INTO RoleDataScopes(RoleId, Kind)
SELECT role.Id, CASE WHEN role.NormalizedName = N'TRƯỞNG CHI NHÁNH' THEN 2 ELSE 1 END
FROM AspNetRoles role
WHERE role.NormalizedName IN (N'NHÂN VIÊN VĂN PHÒNG', N'TRƯỞNG CHI NHÁNH')
  AND NOT EXISTS (SELECT 1 FROM RoleDataScopes existing WHERE existing.RoleId = role.Id);

INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT role.Id, permission.Id, 1
FROM AspNetRoles role CROSS JOIN Permissions permission
WHERE role.NormalizedName IN (N'ADMIN', N'HÀNH CHÍNH NHÂN SỰ', N'NHÂN VIÊN VĂN PHÒNG', N'TRƯỞNG CHI NHÁNH')
  AND permission.Code = N'ManagedAttendance.View'
  AND NOT EXISTS (SELECT 1 FROM RolePermissions existing
                  WHERE existing.RoleId = role.Id AND existing.PermissionId = permission.Id);
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
DELETE FROM RolePermissions WHERE PermissionId IN (SELECT Id FROM Permissions WHERE Code = N'ManagedAttendance.View');
DELETE FROM UserPermissions WHERE PermissionId IN (SELECT Id FROM Permissions WHERE Code = N'ManagedAttendance.View');
DELETE FROM Permissions WHERE Code = N'ManagedAttendance.View';
""");
    }
}
