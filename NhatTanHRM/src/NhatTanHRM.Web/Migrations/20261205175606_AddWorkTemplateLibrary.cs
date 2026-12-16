using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkTemplateLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkLibraryTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Scope = table.Column<byte>(type: "tinyint", nullable: false),
                    WorkspaceId = table.Column<int>(type: "int", nullable: true),
                    OwnerEmployeeId = table.Column<int>(type: "int", nullable: false),
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    CurrentVersion = table.Column<int>(type: "int", nullable: false),
                    CreationKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkLibraryTemplates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkLibraryTemplates_Employees_OwnerEmployeeId",
                        column: x => x.OwnerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkLibraryTemplates_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkLibraryDocuments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateId = table.Column<int>(type: "int", nullable: false),
                    OriginalName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoredName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkLibraryDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkLibraryDocuments_WorkLibraryTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "WorkLibraryTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkLibraryUsages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    ActorEmployeeId = table.Column<int>(type: "int", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RootTaskId = table.Column<int>(type: "int", nullable: true),
                    ScheduleId = table.Column<int>(type: "int", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkLibraryUsages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkLibraryUsages_WorkLibraryTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "WorkLibraryTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkLibraryVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", maxLength: 1048576, nullable: false),
                    ActorEmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkLibraryVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkLibraryVersions_WorkLibraryTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "WorkLibraryTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 176, "UseTemplates", (byte)5, (byte)1, "PersonalWorkTasks.UseTemplates", "PERSONALWORKTASKS.USETEMPLATES", false, "PersonalWorkTasks.UseTemplates (Cá nhân)", true, "PersonalWorkTasks", 176 },
                    { 177, "ManageTemplates", (byte)5, (byte)1, "PersonalWorkTasks.ManageTemplates", "PERSONALWORKTASKS.MANAGETEMPLATES", false, "PersonalWorkTasks.ManageTemplates (Cá nhân)", true, "PersonalWorkTasks", 177 },
                    { 178, "ShareTemplates", (byte)5, (byte)1, "PersonalWorkTasks.ShareTemplates", "PERSONALWORKTASKS.SHARETEMPLATES", false, "PersonalWorkTasks.ShareTemplates (Cá nhân)", true, "PersonalWorkTasks", 178 },
                    { 179, "ArchiveTemplates", (byte)5, (byte)1, "PersonalWorkTasks.ArchiveTemplates", "PERSONALWORKTASKS.ARCHIVETEMPLATES", false, "PersonalWorkTasks.ArchiveTemplates (Cá nhân)", true, "PersonalWorkTasks", 179 },
                    { 180, "RestoreTemplates", (byte)5, (byte)1, "PersonalWorkTasks.RestoreTemplates", "PERSONALWORKTASKS.RESTORETEMPLATES", false, "PersonalWorkTasks.RestoreTemplates (Cá nhân)", true, "PersonalWorkTasks", 180 },
                    { 181, "DeleteTemplates", (byte)5, (byte)1, "PersonalWorkTasks.DeleteTemplates", "PERSONALWORKTASKS.DELETETEMPLATES", false, "PersonalWorkTasks.DeleteTemplates (Cá nhân)", true, "PersonalWorkTasks", 181 },
                    { 182, "PublishTemplates", (byte)5, (byte)1, "PersonalWorkTasks.PublishTemplates", "PERSONALWORKTASKS.PUBLISHTEMPLATES", false, "PersonalWorkTasks.PublishTemplates (Cá nhân)", true, "PersonalWorkTasks", 182 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryDocuments_StoredName",
                table: "WorkLibraryDocuments",
                column: "StoredName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryDocuments_TemplateId",
                table: "WorkLibraryDocuments",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryTemplates_Kind_Scope_WorkspaceId_IsArchived",
                table: "WorkLibraryTemplates",
                columns: new[] { "Kind", "Scope", "WorkspaceId", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryTemplates_OwnerEmployeeId",
                table: "WorkLibraryTemplates",
                column: "OwnerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryTemplates_OwnerUserId_CreationKey",
                table: "WorkLibraryTemplates",
                columns: new[] { "OwnerUserId", "CreationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryTemplates_WorkspaceId",
                table: "WorkLibraryTemplates",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryUsages_ActorEmployeeId_RequestId_Action",
                table: "WorkLibraryUsages",
                columns: new[] { "ActorEmployeeId", "RequestId", "Action" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryUsages_TemplateId_Id",
                table: "WorkLibraryUsages",
                columns: new[] { "TemplateId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkLibraryVersions_TemplateId_Version",
                table: "WorkLibraryVersions",
                columns: new[] { "TemplateId", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkLibraryDocuments");

            migrationBuilder.DropTable(
                name: "WorkLibraryUsages");

            migrationBuilder.DropTable(
                name: "WorkLibraryVersions");

            migrationBuilder.DropTable(
                name: "WorkLibraryTemplates");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 176);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 177);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 178);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 179);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 180);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 181);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 182);
        }
    }
}
