using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkCollaboration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkNotificationPreferences",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Mode = table.Column<byte>(type: "tinyint", nullable: false),
                    LeadMinutes = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkNotificationPreferences", x => new { x.UserId, x.Kind })
                        .Annotation("SqlServer:Clustered", false);
                    table.CheckConstraint("CK_WorkNoticePreference_Values", "[Kind] BETWEEN 1 AND 6 AND [Mode] BETWEEN 0 AND 2 AND [LeadMinutes] BETWEEN 1 AND 10080");
                    table.ForeignKey(
                        name: "FK_WorkNotificationPreferences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkPreferenceAudits",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AfterJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkPreferenceAudits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkPreferenceAudits_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkReminderCursors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    LastTaskId = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkReminderCursors", x => x.Id);
                    table.CheckConstraint("CK_WorkReminderCursor_Singleton", "[Id]=1 AND [LastTaskId]>=0");
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspaceDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    UploadedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    OriginalName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoredName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaceDocuments", x => x.Id);
                    table.CheckConstraint("CK_WorkWorkspaceDocument_Size", "[Size] BETWEEN 1 AND 10485760");
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceDocuments_Employees_UploadedByEmployeeId",
                        column: x => x.UploadedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceDocuments_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 170, "Restore", (byte)5, (byte)1, "PersonalWorkTasks.Restore", "PERSONALWORKTASKS.RESTORE", false, "PersonalWorkTasks.Restore (Cá nhân)", true, "PersonalWorkTasks", 170 },
                    { 171, "ManageDocuments", (byte)5, (byte)1, "PersonalWorkspaces.ManageDocuments", "PERSONALWORKSPACES.MANAGEDOCUMENTS", false, "PersonalWorkspaces.ManageDocuments (Cá nhân)", true, "PersonalWorkspaces", 171 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkPreferenceAudits_UserId_CreatedAtUtc",
                table: "WorkPreferenceAudits",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceDocuments_StoredName",
                table: "WorkWorkspaceDocuments",
                column: "StoredName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceDocuments_UploadedByEmployeeId",
                table: "WorkWorkspaceDocuments",
                column: "UploadedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceDocuments_WorkspaceId_IsArchived_Id",
                table: "WorkWorkspaceDocuments",
                columns: new[] { "WorkspaceId", "IsArchived", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkNotificationPreferences");

            migrationBuilder.DropTable(
                name: "WorkPreferenceAudits");

            migrationBuilder.DropTable(
                name: "WorkReminderCursors");

            migrationBuilder.DropTable(
                name: "WorkWorkspaceDocuments");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 170);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 171);
        }
    }
}
