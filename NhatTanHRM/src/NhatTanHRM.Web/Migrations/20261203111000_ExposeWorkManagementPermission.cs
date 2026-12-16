using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261203111000_ExposeWorkManagementPermission")]
public sealed class ExposeWorkManagementPermission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
UPDATE Permissions
SET ModuleCode = N'WorkManagement',
    ModuleName = N'Quản lý công việc',
    Name = N'Xem quản lý công việc',
    ActionCode = N'View',
    ActionType = N'View'
WHERE Code = N'WorkTasks.Manage';
""");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
UPDATE Permissions
SET ModuleCode = N'WorkTasks',
    ModuleName = N'Quản lý công việc',
    Name = N'Quản lý công việc trong phạm vi',
    ActionCode = N'Manage',
    ActionType = N'Custom'
WHERE Code = N'WorkTasks.Manage';
""");
    }
}
