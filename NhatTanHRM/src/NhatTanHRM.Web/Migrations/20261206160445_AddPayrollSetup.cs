using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddPayrollSetup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PayrollComponents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Group = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    DefaultValue = table.Column<decimal>(type: "decimal(29,10)", precision: 29, scale: 10, nullable: true),
                    Formula = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    RoundingDigits = table.Column<int>(type: "int", nullable: true),
                    Required = table.Column<bool>(type: "bit", nullable: false),
                    ShowOnPayslip = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollComponents", x => x.Id);
                    table.CheckConstraint("CK_PayrollComponent_Type", "[Group] BETWEEN 0 AND 3 AND [Source] BETWEEN 0 AND 5 AND ([RoundingDigits] IS NULL OR [RoundingDigits] BETWEEN 0 AND 12)");
                });

            migrationBuilder.CreateTable(
                name: "PayrollTemplates",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    LatestVersion = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PayrollTemplateVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateId = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Number = table.Column<int>(type: "int", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ShortfallPolicy = table.Column<int>(type: "int", nullable: false),
                    ExcessPolicy = table.Column<int>(type: "int", nullable: false),
                    ExcessFactor = table.Column<decimal>(type: "decimal(29,10)", precision: 29, scale: 10, nullable: true),
                    FixedSalaryCondition = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    CustomBaseFormula = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    CustomExcessFormula = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    CustomOverlapReviewed = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollTemplateVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PayrollTemplateVersions_PayrollTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "PayrollTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeSalaryVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    TemplateVersionId = table.Column<long>(type: "bigint", nullable: false),
                    MonthlySalary = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    RequiredDays = table.Column<decimal>(type: "decimal(29,10)", precision: 29, scale: 10, nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    EffectiveUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestPayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeSalaryVersions", x => x.Id);
                    table.CheckConstraint("CK_EmployeeSalaryVersion_Values", "[MonthlySalary] >= 0 AND [RequiredDays] > 0 AND ([EffectiveUntil] IS NULL OR [EffectiveUntil] >= [EffectiveFrom])");
                    table.ForeignKey(
                        name: "FK_EmployeeSalaryVersions_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeSalaryVersions_PayrollTemplateVersions_TemplateVersionId",
                        column: x => x.TemplateVersionId,
                        principalTable: "PayrollTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PayrollTemplateComponents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateVersionId = table.Column<long>(type: "bigint", nullable: false),
                    ComponentId = table.Column<long>(type: "bigint", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DisplayName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Group = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Formula = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    DefaultValue = table.Column<decimal>(type: "decimal(29,10)", precision: 29, scale: 10, nullable: true),
                    RoundingDigits = table.Column<int>(type: "int", nullable: true),
                    Required = table.Column<bool>(type: "bit", nullable: false),
                    ShowOnPayslip = table.Column<bool>(type: "bit", nullable: false),
                    ShowInTable = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PayrollTemplateComponents", x => x.Id);
                    table.CheckConstraint("CK_PayrollTemplateComponent_Type", "[Group] BETWEEN 0 AND 3 AND [Source] BETWEEN 0 AND 5 AND ([RoundingDigits] IS NULL OR [RoundingDigits] BETWEEN 0 AND 12)");
                    table.ForeignKey(
                        name: "FK_PayrollTemplateComponents_PayrollComponents_ComponentId",
                        column: x => x.ComponentId,
                        principalTable: "PayrollComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PayrollTemplateComponents_PayrollTemplateVersions_TemplateVersionId",
                        column: x => x.TemplateVersionId,
                        principalTable: "PayrollTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeSalaryParameters",
                columns: table => new
                {
                    SalaryVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(29,10)", precision: 29, scale: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeSalaryParameters", x => new { x.SalaryVersionId, x.Code });
                    table.ForeignKey(
                        name: "FK_EmployeeSalaryParameters_EmployeeSalaryVersions_SalaryVersionId",
                        column: x => x.SalaryVersionId,
                        principalTable: "EmployeeSalaryVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 192, "View", (byte)1, (byte)2, "SalarySettings.View", "SALARYSETTINGS.VIEW", true, "SalarySettings.View (Quản lý)", true, "SalarySettings", 192 },
                    { 193, "Edit", (byte)3, (byte)2, "SalarySettings.Edit", "SALARYSETTINGS.EDIT", true, "SalarySettings.Edit (Quản lý)", true, "SalarySettings", 193 },
                    { 194, "Bulk", (byte)5, (byte)2, "SalarySettings.Bulk", "SALARYSETTINGS.BULK", true, "SalarySettings.Bulk (Quản lý)", true, "SalarySettings", 194 },
                    { 195, "History", (byte)5, (byte)2, "SalarySettings.History", "SALARYSETTINGS.HISTORY", true, "SalarySettings.History (Quản lý)", true, "SalarySettings", 195 },
                    { 196, "Export", (byte)5, (byte)2, "SalarySettings.Export", "SALARYSETTINGS.EXPORT", true, "SalarySettings.Export (Quản lý)", true, "SalarySettings", 196 },
                    { 197, "Import", (byte)5, (byte)2, "SalarySettings.Import", "SALARYSETTINGS.IMPORT", true, "SalarySettings.Import (Quản lý)", true, "SalarySettings", 197 },
                    { 198, "View", (byte)1, (byte)2, "PayrollComponents.View", "PAYROLLCOMPONENTS.VIEW", true, "PayrollComponents.View (Quản lý)", true, "PayrollComponents", 198 },
                    { 199, "Manage", (byte)5, (byte)2, "PayrollComponents.Manage", "PAYROLLCOMPONENTS.MANAGE", true, "PayrollComponents.Manage (Quản lý)", true, "PayrollComponents", 199 },
                    { 200, "View", (byte)1, (byte)2, "PayrollTemplates.View", "PAYROLLTEMPLATES.VIEW", true, "PayrollTemplates.View (Quản lý)", true, "PayrollTemplates", 200 },
                    { 201, "Manage", (byte)5, (byte)2, "PayrollTemplates.Manage", "PAYROLLTEMPLATES.MANAGE", true, "PayrollTemplates.Manage (Quản lý)", true, "PayrollTemplates", 201 },
                    { 202, "Formula", (byte)5, (byte)2, "PayrollTemplates.Formula", "PAYROLLTEMPLATES.FORMULA", true, "PayrollTemplates.Formula (Quản lý)", true, "PayrollTemplates", 202 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[,]
                {
                    { 195, 192 },
                    { 196, 192 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSalaryVersions_EmployeeId_EffectiveFrom",
                table: "EmployeeSalaryVersions",
                columns: new[] { "EmployeeId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSalaryVersions_EmployeeId_EffectiveFrom_EffectiveUntil",
                table: "EmployeeSalaryVersions",
                columns: new[] { "EmployeeId", "EffectiveFrom", "EffectiveUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSalaryVersions_EmployeeId_RequestId",
                table: "EmployeeSalaryVersions",
                columns: new[] { "EmployeeId", "RequestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSalaryVersions_TemplateVersionId",
                table: "EmployeeSalaryVersions",
                column: "TemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollComponents_Code",
                table: "PayrollComponents",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollTemplateComponents_ComponentId",
                table: "PayrollTemplateComponents",
                column: "ComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_PayrollTemplateComponents_TemplateVersionId_Code",
                table: "PayrollTemplateComponents",
                columns: new[] { "TemplateVersionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollTemplates_Code",
                table: "PayrollTemplates",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PayrollTemplateVersions_TemplateId_Number",
                table: "PayrollTemplateVersions",
                columns: new[] { "TemplateId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeeSalaryParameters");

            migrationBuilder.DropTable(
                name: "PayrollTemplateComponents");

            migrationBuilder.DropTable(
                name: "EmployeeSalaryVersions");

            migrationBuilder.DropTable(
                name: "PayrollComponents");

            migrationBuilder.DropTable(
                name: "PayrollTemplateVersions");

            migrationBuilder.DropTable(
                name: "PayrollTemplates");

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 195, 192 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 196, 192 });

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 193);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 194);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 197);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 198);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 199);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 200);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 201);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 202);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 192);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 195);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 196);
        }
    }
}
