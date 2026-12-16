using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkTaskAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkTaskAttachments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    UploadedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    OriginalName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoredName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskAttachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskAttachments_Employees_UploadedByEmployeeId",
                        column: x => x.UploadedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskAttachments_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskAttachments_StoredName",
                table: "WorkTaskAttachments",
                column: "StoredName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskAttachments_UploadedByEmployeeId",
                table: "WorkTaskAttachments",
                column: "UploadedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskAttachments_WorkTaskId_UploadedAtUtc",
                table: "WorkTaskAttachments",
                columns: new[] { "WorkTaskId", "UploadedAtUtc" });

            migrationBuilder.Sql("""
INSERT INTO Permissions(Code, ModuleName, Name, Description, DisplayOrder, IsActive, ModuleCode, ActionCode, ActionType, SortOrder)
SELECT v.Code, v.ModuleName, v.Name, N'Quyền tài liệu công việc.', v.SortOrder, 1, v.ModuleCode, v.ActionCode, N'Custom', v.SortOrder
FROM (VALUES
 (N'WorkTasks.Attach',N'Công việc cá nhân',N'Đính kèm tài liệu',N'WorkTasks',N'Attach',90),
 (N'WorkTasks.Download',N'Công việc cá nhân',N'Tải tài liệu',N'WorkTasks',N'Download',100)
) v(Code,ModuleName,Name,ModuleCode,ActionCode,SortOrder)
WHERE NOT EXISTS (SELECT 1 FROM Permissions p WHERE p.Code=v.Code);
INSERT INTO RolePermissions (RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,4 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName IN (N'EMPLOYEE',N'ADMIN') AND p.Code IN (N'WorkTasks.Attach',N'WorkTasks.Download')
AND NOT EXISTS (SELECT 1 FROM RolePermissions rp WHERE rp.RoleId=r.Id AND rp.PermissionId=p.Id AND rp.ScopeKind=4 AND rp.BranchId IS NULL AND rp.DepartmentId IS NULL);
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DELETE FROM RolePermissions WHERE PermissionId IN (SELECT Id FROM Permissions WHERE Code IN (N'WorkTasks.Attach',N'WorkTasks.Download')); DELETE FROM Permissions WHERE Code IN (N'WorkTasks.Attach',N'WorkTasks.Download');");
            migrationBuilder.DropTable(
                name: "WorkTaskAttachments");
        }
    }
}
