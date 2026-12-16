using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class CompleteWorkTaskEditing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "WorkTaskChecklists",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "WorkTaskAttachments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 161, "Edit", (byte)3, (byte)1, "PersonalWorkTasks.Edit", "PERSONALWORKTASKS.EDIT", false, "PersonalWorkTasks.Edit (Cá nhân)", true, "PersonalWorkTasks", 161 },
                    { 162, "MoveSpace", (byte)5, (byte)1, "PersonalWorkTasks.MoveSpace", "PERSONALWORKTASKS.MOVESPACE", false, "PersonalWorkTasks.MoveSpace (Cá nhân)", true, "PersonalWorkTasks", 162 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 161);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 162);

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "WorkTaskChecklists");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "WorkTaskAttachments");
        }
    }
}
