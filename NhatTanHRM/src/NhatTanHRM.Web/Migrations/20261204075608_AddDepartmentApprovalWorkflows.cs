using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddDepartmentApprovalWorkflows : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode",
                table: "ApprovalWorkflows");

            migrationBuilder.AddColumn<int>(
                name: "DepartmentId",
                table: "ApprovalWorkflows",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode",
                table: "ApprovalWorkflows",
                columns: new[] { "BranchId", "RequestTypeCode" },
                unique: true,
                filter: "[EmployeeId] IS NULL AND [DepartmentId] IS NULL AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode_DepartmentId",
                table: "ApprovalWorkflows",
                columns: new[] { "BranchId", "RequestTypeCode", "DepartmentId" },
                unique: true,
                filter: "[EmployeeId] IS NULL AND [DepartmentId] IS NOT NULL AND [IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflows_DepartmentId",
                table: "ApprovalWorkflows",
                column: "DepartmentId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalWorkflow_Target",
                table: "ApprovalWorkflows",
                sql: "[EmployeeId] IS NULL OR [DepartmentId] IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalWorkflows_Departments_DepartmentId",
                table: "ApprovalWorkflows",
                column: "DepartmentId",
                principalTable: "Departments",
                principalColumn: "DepartmentId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalWorkflows_Departments_DepartmentId",
                table: "ApprovalWorkflows");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode",
                table: "ApprovalWorkflows");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode_DepartmentId",
                table: "ApprovalWorkflows");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalWorkflows_DepartmentId",
                table: "ApprovalWorkflows");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalWorkflow_Target",
                table: "ApprovalWorkflows");

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                table: "ApprovalWorkflows");

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalWorkflows_BranchId_RequestTypeCode",
                table: "ApprovalWorkflows",
                columns: new[] { "BranchId", "RequestTypeCode" },
                unique: true,
                filter: "[EmployeeId] IS NULL AND [IsActive] = 1");
        }
    }
}
