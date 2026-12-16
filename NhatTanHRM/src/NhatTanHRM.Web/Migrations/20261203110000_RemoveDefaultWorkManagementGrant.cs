using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261203110000_RemoveDefaultWorkManagementGrant")]
public sealed class RemoveDefaultWorkManagementGrant : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
DELETE grantRow
FROM RolePermissions AS grantRow
JOIN AspNetRoles AS role ON role.Id = grantRow.RoleId
JOIN Permissions AS permission ON permission.Id = grantRow.PermissionId
WHERE role.NormalizedName = N'ADMIN'
  AND permission.Code = N'WorkTasks.Manage';
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Quyền đã được cấp hoặc thu hồi sau migration không thể khôi phục an toàn.
    }
}
