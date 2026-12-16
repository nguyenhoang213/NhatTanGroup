using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddPayrollImportAndRounding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TotalRoundingDigits",
                table: "PayrollTemplateVersions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[] { 222, "Import", (byte)5, (byte)2, "Payroll.Import", "PAYROLL.IMPORT", true, "Payroll.Import (Quản lý)", true, "Payroll", 222 });

            migrationBuilder.AddCheckConstraint(
                name: "CK_PayrollTemplateVersion_Policies",
                table: "PayrollTemplateVersions",
                sql: "[ShortfallPolicy] BETWEEN 0 AND 3 AND [ExcessPolicy] BETWEEN 0 AND 3 AND [TotalRoundingDigits] BETWEEN 0 AND 12 AND ([ExcessFactor] IS NULL OR [ExcessFactor]>=0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_PayrollTemplateVersion_Policies",
                table: "PayrollTemplateVersions");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 222);

            migrationBuilder.DropColumn(
                name: "TotalRoundingDigits",
                table: "PayrollTemplateVersions");
        }
    }
}
