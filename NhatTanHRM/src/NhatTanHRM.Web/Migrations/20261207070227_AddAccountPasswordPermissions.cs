using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddAccountPasswordPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 223, "ResetPassword", (byte)5, (byte)2, "Accounts.ResetPassword", "ACCOUNTS.RESETPASSWORD", false, "Accounts.ResetPassword (Quản lý)", true, "Accounts", 223 },
                    { 224, "ChangeOwnPassword", (byte)5, (byte)2, "Accounts.ChangeOwnPassword", "ACCOUNTS.CHANGEOWNPASSWORD", false, "Accounts.ChangeOwnPassword (Quản lý)", true, "Accounts", 224 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[] { 223, 42 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AuthV2PermissionDependencies",
                keyColumns: new[] { "PermissionId", "RequiredPermissionId" },
                keyValues: new object[] { 223, 42 });

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 224);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 223);
        }
    }
}
