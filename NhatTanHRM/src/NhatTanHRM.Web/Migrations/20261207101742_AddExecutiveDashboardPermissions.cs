using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddExecutiveDashboardPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 225, "View", (byte)1, (byte)2, "ExecutiveDashboard.View", "EXECUTIVEDASHBOARD.VIEW", false, "ExecutiveDashboard.View (Quản lý)", true, "ExecutiveDashboard", 225 },
                    { 226, "Personnel", (byte)5, (byte)2, "ExecutiveDashboard.Personnel", "EXECUTIVEDASHBOARD.PERSONNEL", false, "ExecutiveDashboard.Personnel (Quản lý)", true, "ExecutiveDashboard", 226 },
                    { 227, "Attendance", (byte)5, (byte)2, "ExecutiveDashboard.Attendance", "EXECUTIVEDASHBOARD.ATTENDANCE", false, "ExecutiveDashboard.Attendance (Quản lý)", true, "ExecutiveDashboard", 227 },
                    { 228, "Work", (byte)5, (byte)2, "ExecutiveDashboard.Work", "EXECUTIVEDASHBOARD.WORK", false, "ExecutiveDashboard.Work (Quản lý)", true, "ExecutiveDashboard", 228 },
                    { 229, "Payroll", (byte)5, (byte)2, "ExecutiveDashboard.Payroll", "EXECUTIVEDASHBOARD.PAYROLL", false, "ExecutiveDashboard.Payroll (Quản lý)", true, "ExecutiveDashboard", 229 },
                    { 230, "Requests", (byte)5, (byte)2, "ExecutiveDashboard.Requests", "EXECUTIVEDASHBOARD.REQUESTS", false, "ExecutiveDashboard.Requests (Quản lý)", true, "ExecutiveDashboard", 230 },
                    { 231, "Reports", (byte)5, (byte)2, "ExecutiveDashboard.Reports", "EXECUTIVEDASHBOARD.REPORTS", false, "ExecutiveDashboard.Reports (Quản lý)", true, "ExecutiveDashboard", 231 },
                    { 232, "Alerts", (byte)5, (byte)2, "ExecutiveDashboard.Alerts", "EXECUTIVEDASHBOARD.ALERTS", false, "ExecutiveDashboard.Alerts (Quản lý)", true, "ExecutiveDashboard", 232 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[,]
                {
                    { 226, 225 },
                    { 227, 225 },
                    { 228, 225 },
                    { 229, 225 },
                    { 230, 225 },
                    { 231, 225 },
                    { 232, 225 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 226, 225 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 227, 225 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 228, 225 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 229, 225 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 230, 225 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 231, 225 });

            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 232, 225 });

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 225);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 226);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 227);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 228);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 229);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 230);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 231);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 232);
        }
    }
}
