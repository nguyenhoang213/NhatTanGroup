using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaceCustomization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ColumnsJson",
                table: "WorkWorkspaceUserPreferences",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FilterJson",
                table: "WorkWorkspaceUserPreferences",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ViewMode",
                table: "WorkWorkspaceUserPreferences",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "DefaultPrivacy",
                table: "WorkWorkspaceSettings",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)3);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanArchiveTasks",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanAttach",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanComment",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanCreateGroups",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanDownload",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanEditTasks",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanExport",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanManageGroups",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanSelfAssign",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "MembersCanViewReports",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "DefaultView",
                table: "WorkWorkspaces",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "list");

            migrationBuilder.AddColumn<string>(
                name: "ColumnsJson",
                table: "WorkUserPreferences",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "WorkUserPreferences",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte>(
                name: "Privacy",
                table: "WorkTasks",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCollapsed",
                table: "WorkGroups",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 159, "Configure", (byte)5, (byte)1, "PersonalWorkspaces.Configure", "PERSONALWORKSPACES.CONFIGURE", false, "PersonalWorkspaces.Configure (Cá nhân)", true, "PersonalWorkspaces", 159 },
                    { 160, "MoveTask", (byte)5, (byte)1, "PersonalWorkspaces.MoveTask", "PERSONALWORKSPACES.MOVETASK", false, "PersonalWorkspaces.MoveTask (Cá nhân)", true, "PersonalWorkspaces", 160 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkWorkspaceSettings_Privacy",
                table: "WorkWorkspaceSettings",
                sql: "[DefaultPrivacy] IN (1,2,3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkTask_Privacy",
                table: "WorkTasks",
                sql: "[Privacy] IS NULL OR [Privacy] IN (1,2,3)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkWorkspaceSettings_Privacy",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkTask_Privacy",
                table: "WorkTasks");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 159);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 160);

            migrationBuilder.DropColumn(
                name: "ColumnsJson",
                table: "WorkWorkspaceUserPreferences");

            migrationBuilder.DropColumn(
                name: "FilterJson",
                table: "WorkWorkspaceUserPreferences");

            migrationBuilder.DropColumn(
                name: "ViewMode",
                table: "WorkWorkspaceUserPreferences");

            migrationBuilder.DropColumn(
                name: "DefaultPrivacy",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanArchiveTasks",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanAttach",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanComment",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanCreateGroups",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanDownload",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanEditTasks",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanExport",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanManageGroups",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanSelfAssign",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "MembersCanViewReports",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "DefaultView",
                table: "WorkWorkspaces");

            migrationBuilder.DropColumn(
                name: "ColumnsJson",
                table: "WorkUserPreferences");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "WorkUserPreferences");

            migrationBuilder.DropColumn(
                name: "Privacy",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "IsCollapsed",
                table: "WorkGroups");
        }
    }
}
