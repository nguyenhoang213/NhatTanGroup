using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddSharedWorkspaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "Visibility",
                table: "WorkTasks",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<int>(
                name: "BranchId",
                table: "WorkGroups",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DepartmentId",
                table: "WorkGroups",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "WorkScope",
                table: "Branches",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)2);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_Visibility_BranchId_DepartmentId_DueAt",
                table: "WorkTasks",
                columns: new[] { "Visibility", "BranchId", "DepartmentId", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkGroups_BranchId_DepartmentId_IsArchived",
                table: "WorkGroups",
                columns: new[] { "BranchId", "DepartmentId", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkGroups_DepartmentId",
                table: "WorkGroups",
                column: "DepartmentId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkGroups_Branches_BranchId",
                table: "WorkGroups",
                column: "BranchId",
                principalTable: "Branches",
                principalColumn: "BranchId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkGroups_Departments_DepartmentId",
                table: "WorkGroups",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "DepartmentId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
INSERT INTO Permissions(Code, ModuleName, Name, Description, DisplayOrder, IsActive, ModuleCode, ActionCode, ActionType, SortOrder)
SELECT v.Code, N'Không gian công việc chung', v.Name, N'Quyền trong không gian công việc của đơn vị.', v.SortOrder, 1, N'WorkTasks', v.ActionCode, N'Custom', v.SortOrder
FROM (VALUES
 (N'WorkTasks.SharedView',N'Xem công việc chung',N'SharedView',110),
 (N'WorkTasks.SharedCreate',N'Tạo công việc và nhóm chung',N'SharedCreate',120)
) v(Code,Name,ActionCode,SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM Permissions p WHERE p.Code=v.Code);
INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,4 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName IN (N'EMPLOYEE',N'ADMIN') AND p.Code IN (N'WorkTasks.SharedView',N'WorkTasks.SharedCreate')
AND NOT EXISTS (SELECT 1 FROM RolePermissions x WHERE x.RoleId=r.Id AND x.PermissionId=p.Id AND x.ScopeKind=4 AND x.BranchId IS NULL AND x.DepartmentId IS NULL);
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM RolePermissions WHERE PermissionId IN (SELECT Id FROM Permissions WHERE Code IN (N'WorkTasks.SharedView',N'WorkTasks.SharedCreate')); DELETE FROM Permissions WHERE Code IN (N'WorkTasks.SharedView',N'WorkTasks.SharedCreate');");
            migrationBuilder.DropForeignKey(
                name: "FK_WorkGroups_Branches_BranchId",
                table: "WorkGroups");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkGroups_Departments_DepartmentId",
                table: "WorkGroups");

            migrationBuilder.DropIndex(
                name: "IX_WorkTasks_Visibility_BranchId_DepartmentId_DueAt",
                table: "WorkTasks");

            migrationBuilder.DropIndex(
                name: "IX_WorkGroups_BranchId_DepartmentId_IsArchived",
                table: "WorkGroups");

            migrationBuilder.DropIndex(
                name: "IX_WorkGroups_DepartmentId",
                table: "WorkGroups");

            migrationBuilder.DropColumn(
                name: "Visibility",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "BranchId",
                table: "WorkGroups");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                table: "WorkGroups");

            migrationBuilder.DropColumn(
                name: "WorkScope",
                table: "Branches");
        }
    }
}
