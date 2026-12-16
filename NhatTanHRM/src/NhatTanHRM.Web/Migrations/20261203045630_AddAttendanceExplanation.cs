using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceExplanation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.Sql("""
    INSERT INTO RolePermissions
    (
        RoleId,
        PermissionId,
        ScopeKind
    )
    SELECT
        role.Id,
        permission.Id,
        4
    FROM AspNetRoles role
    CROSS JOIN Permissions permission
    WHERE role.NormalizedName IN
    (
        N'EMPLOYEE',
        N'ADMIN'
    )
    AND permission.Code IN
    (
        N'AttendanceExplanation.View',
        N'AttendanceExplanation.Create',
        N'AttendanceExplanation.Cancel',
        N'AttendanceExplanation.Download'
    )
    AND NOT EXISTS
    (
        SELECT 1
        FROM RolePermissions existing
        WHERE existing.RoleId = role.Id
        AND existing.PermissionId = permission.Id
    );
    """);

        }


        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.Sql("""
    DELETE FROM RolePermissions
    WHERE PermissionId IN
    (
        SELECT Id
        FROM Permissions
        WHERE ModuleCode = N'AttendanceExplanation'
    );

    DELETE FROM UserPermissions
    WHERE PermissionId IN
    (
        SELECT Id
        FROM Permissions
        WHERE ModuleCode = N'AttendanceExplanation'
    );

    DELETE FROM Permissions
    WHERE ModuleCode = N'AttendanceExplanation';
    """);

        }
    }
}
