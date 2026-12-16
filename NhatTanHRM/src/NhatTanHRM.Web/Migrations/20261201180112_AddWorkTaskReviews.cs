using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkTaskReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkTaskReviews",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    SubmittedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedByEmployeeId = table.Column<int>(type: "int", nullable: true),
                    ReviewedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Accepted = table.Column<bool>(type: "bit", nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Rating = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkTaskReviews_Employees_ReviewedByEmployeeId",
                        column: x => x.ReviewedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskReviews_Employees_SubmittedByEmployeeId",
                        column: x => x.SubmittedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskReviews_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskReviews_ReviewedByEmployeeId",
                table: "WorkTaskReviews",
                column: "ReviewedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskReviews_SubmittedByEmployeeId",
                table: "WorkTaskReviews",
                column: "SubmittedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskReviews_WorkTaskId_SubmittedAtUtc",
                table: "WorkTaskReviews",
                columns: new[] { "WorkTaskId", "SubmittedAtUtc" });

            migrationBuilder.Sql("""
INSERT INTO Permissions(Code, ModuleName, Name, Description, DisplayOrder, IsActive, ModuleCode, ActionCode, ActionType, SortOrder)
SELECT N'WorkTasks.Review', N'Nghiệm thu công việc', N'Nghiệm thu', N'Chấp nhận hoặc trả lại công việc được giao nghiệm thu.', 85, 1, N'WorkTasks', N'Review', N'Custom', 85
WHERE NOT EXISTS (SELECT 1 FROM Permissions WHERE Code=N'WorkTasks.Review');
INSERT INTO RolePermissions(RoleId, PermissionId, ScopeKind)
SELECT r.Id,p.Id,1 FROM AspNetRoles r CROSS JOIN Permissions p
WHERE r.NormalizedName=N'ADMIN' AND p.Code=N'WorkTasks.Review'
AND NOT EXISTS (SELECT 1 FROM RolePermissions x WHERE x.RoleId=r.Id AND x.PermissionId=p.Id AND x.ScopeKind=1 AND x.BranchId IS NULL AND x.DepartmentId IS NULL);
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkTaskReviews");
        }
    }
}
