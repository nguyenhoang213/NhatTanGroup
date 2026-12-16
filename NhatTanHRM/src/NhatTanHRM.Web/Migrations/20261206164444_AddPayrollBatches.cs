using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddPayrollBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances");

            migrationBuilder.AddColumn<long>(
                name: "PayrollBatchVersionId",
                table: "ApprovalInstances",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PayrollBatches",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BranchId = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    LatestVersion = table.Column<int>(type: "int", nullable: false),
                    OfficialVersion = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollBatches", x => x.Id);
                    table.CheckConstraint("CK_PayrollBatch_Month", "DAY([Month])=1 AND [LatestVersion]>0 AND ([OfficialVersion] IS NULL OR [OfficialVersion]<=[LatestVersion])");
                    table.ForeignKey(
                        name: "FK_PayrollBatches_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "BranchId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollBatchVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchId = table.Column<long>(type: "bigint", nullable: false),
                    Number = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AttendanceVersionId = table.Column<long>(type: "bigint", nullable: true),
                    AttendanceRevision = table.Column<int>(type: "int", nullable: true),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FrozenAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ManualAmountsConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollBatchVersions", x => x.Id);
                    table.CheckConstraint("CK_PayrollBatchVersion_Status", "[Status] BETWEEN 0 AND 4 AND [Number]>0");
                    table.ForeignKey(
                        name: "FK_PayrollBatchVersions_AttendanceClosingVersions_AttendanceVersionId",
                        column: x => x.AttendanceVersionId,
                        principalTable: "AttendanceClosingVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollBatchVersions_PayrollBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "PayrollBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollEmployeeResults",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchVersionId = table.Column<long>(type: "bigint", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    EmployeeCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EmployeeName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    DepartmentId = table.Column<int>(type: "int", nullable: true),
                    DepartmentName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PositionId = table.Column<int>(type: "int", nullable: true),
                    PositionName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SalaryVersionId = table.Column<long>(type: "bigint", nullable: true),
                    TemplateVersionId = table.Column<long>(type: "bigint", nullable: true),
                    SalarySourceToken = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    TotalIncome = table.Column<decimal>(type: "decimal(38,18)", precision: 38, scale: 18, nullable: false),
                    TotalDeductions = table.Column<decimal>(type: "decimal(38,18)", precision: 38, scale: 18, nullable: false),
                    Net = table.Column<decimal>(type: "decimal(38,18)", precision: 38, scale: 18, nullable: false),
                    Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    TraceJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AttendanceJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SalaryJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollEmployeeResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayrollEmployeeResults_EmployeeSalaryVersions_SalaryVersionId",
                        column: x => x.SalaryVersionId,
                        principalTable: "EmployeeSalaryVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollEmployeeResults_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollEmployeeResults_PayrollBatchVersions_BatchVersionId",
                        column: x => x.BatchVersionId,
                        principalTable: "PayrollBatchVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollEmployeeResults_PayrollTemplateVersions_TemplateVersionId",
                        column: x => x.TemplateVersionId,
                        principalTable: "PayrollTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollManualInputs",
                columns: table => new
                {
                    BatchVersionId = table.Column<long>(type: "bigint", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(29,10)", precision: 29, scale: 10, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollManualInputs", x => new { x.BatchVersionId, x.EmployeeId, x.Code });
                    table.CheckConstraint("CK_PayrollManualInput_Value", "[Value]>=0");
                    table.ForeignKey(
                        name: "FK_PayrollManualInputs_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollManualInputs_PayrollBatchVersions_BatchVersionId",
                        column: x => x.BatchVersionId,
                        principalTable: "PayrollBatchVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollEmployeeValues",
                columns: table => new
                {
                    ResultId = table.Column<long>(type: "bigint", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Group = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    Value = table.Column<decimal>(type: "decimal(38,18)", precision: 38, scale: 18, nullable: false),
                    ShowOnPayslip = table.Column<bool>(type: "bit", nullable: false),
                    ShowInTable = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollEmployeeValues", x => new { x.ResultId, x.Code });
                    table.ForeignKey(
                        name: "FK_PayrollEmployeeValues_PayrollEmployeeResults_ResultId",
                        column: x => x.ResultId,
                        principalTable: "PayrollEmployeeResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 203, "View", (byte)1, (byte)2, "Payroll.View", "PAYROLL.VIEW", true, "Payroll.View (Quản lý)", true, "Payroll", 203 },
                    { 204, "Create", (byte)2, (byte)2, "Payroll.Create", "PAYROLL.CREATE", true, "Payroll.Create (Quản lý)", true, "Payroll", 204 },
                    { 205, "Calculate", (byte)5, (byte)2, "Payroll.Calculate", "PAYROLL.CALCULATE", true, "Payroll.Calculate (Quản lý)", true, "Payroll", 205 },
                    { 206, "ManualIncome", (byte)5, (byte)2, "Payroll.ManualIncome", "PAYROLL.MANUALINCOME", true, "Payroll.ManualIncome (Quản lý)", true, "Payroll", 206 },
                    { 207, "ManualDeduction", (byte)5, (byte)2, "Payroll.ManualDeduction", "PAYROLL.MANUALDEDUCTION", true, "Payroll.ManualDeduction (Quản lý)", true, "Payroll", 207 },
                    { 208, "Submit", (byte)5, (byte)2, "Payroll.Submit", "PAYROLL.SUBMIT", true, "Payroll.Submit (Quản lý)", true, "Payroll", 208 },
                    { 209, "Approve", (byte)5, (byte)2, "Payroll.Approve", "PAYROLL.APPROVE", true, "Payroll.Approve (Quản lý)", true, "Payroll", 209 },
                    { 210, "Withdraw", (byte)5, (byte)2, "Payroll.Withdraw", "PAYROLL.WITHDRAW", true, "Payroll.Withdraw (Quản lý)", true, "Payroll", 210 },
                    { 211, "Reopen", (byte)5, (byte)2, "Payroll.Reopen", "PAYROLL.REOPEN", true, "Payroll.Reopen (Quản lý)", true, "Payroll", 211 },
                    { 212, "Release", (byte)5, (byte)2, "Payroll.Release", "PAYROLL.RELEASE", true, "Payroll.Release (Quản lý)", true, "Payroll", 212 },
                    { 213, "Export", (byte)5, (byte)2, "Payroll.Export", "PAYROLL.EXPORT", true, "Payroll.Export (Quản lý)", true, "Payroll", 213 },
                    { 214, "Payments", (byte)5, (byte)2, "Payroll.Payments", "PAYROLL.PAYMENTS", true, "Payroll.Payments (Quản lý)", true, "Payroll", 214 },
                    { 215, "Report", (byte)5, (byte)2, "Payroll.Report", "PAYROLL.REPORT", true, "Payroll.Report (Quản lý)", true, "Payroll", 215 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[,]
                {
                    { 213, 203 },
                    { 215, 203 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApprovalInstances_PayrollBatchVersionId",
                table: "ApprovalInstances",
                column: "PayrollBatchVersionId",
                unique: true,
                filter: "[PayrollBatchVersionId] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances",
                sql: "(CASE WHEN [WorkRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [EmployeeChangeRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AttendanceClosingVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [PayrollBatchVersionId] IS NULL THEN 0 ELSE 1 END) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollBatches_BranchId_Month",
                table: "PayrollBatches",
                columns: new[] { "BranchId", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollBatchVersions_AttendanceVersionId",
                table: "PayrollBatchVersions",
                column: "AttendanceVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollBatchVersions_BatchId_Number",
                table: "PayrollBatchVersions",
                columns: new[] { "BatchId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollEmployeeResults_BatchVersionId_EmployeeId",
                table: "PayrollEmployeeResults",
                columns: new[] { "BatchVersionId", "EmployeeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollEmployeeResults_EmployeeId",
                table: "PayrollEmployeeResults",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollEmployeeResults_SalaryVersionId",
                table: "PayrollEmployeeResults",
                column: "SalaryVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollEmployeeResults_TemplateVersionId",
                table: "PayrollEmployeeResults",
                column: "TemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollEmployeeValues_Code_Group",
                table: "PayrollEmployeeValues",
                columns: new[] { "Code", "Group" });

            migrationBuilder.CreateIndex(
                name: "IX_PayrollManualInputs_EmployeeId",
                table: "PayrollManualInputs",
                column: "EmployeeId");

            migrationBuilder.AddForeignKey(
                name: "FK_ApprovalInstances_PayrollBatchVersions_PayrollBatchVersionId",
                table: "ApprovalInstances",
                column: "PayrollBatchVersionId",
                principalTable: "PayrollBatchVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ApprovalInstances_PayrollBatchVersions_PayrollBatchVersionId",
                table: "ApprovalInstances");

            migrationBuilder.DropTable(
                name: "PayrollEmployeeValues");

            migrationBuilder.DropTable(
                name: "PayrollManualInputs");

            migrationBuilder.DropTable(
                name: "PayrollEmployeeResults");

            migrationBuilder.DropTable(
                name: "PayrollBatchVersions");

            migrationBuilder.DropTable(
                name: "PayrollBatches");

            migrationBuilder.DropIndex(
                name: "IX_ApprovalInstances_PayrollBatchVersionId",
                table: "ApprovalInstances");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances");

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 213, 203 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 215, 203 });

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 204);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 205);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 206);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 207);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 208);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 209);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 210);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 211);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 212);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 214);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 203);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 213);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 215);

            migrationBuilder.DropColumn(
                name: "PayrollBatchVersionId",
                table: "ApprovalInstances");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ApprovalInstance_Request",
                table: "ApprovalInstances",
                sql: "(CASE WHEN [WorkRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [EmployeeChangeRequestId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [AttendanceClosingVersionId] IS NULL THEN 0 ELSE 1 END) = 1");
        }
    }
}
