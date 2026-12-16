using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddExplicitWorkspaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "WorkspaceId",
                table: "WorkTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "WorkPersonalGroups",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "WorkGroups",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "WorkGroups",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WorkspaceId",
                table: "WorkGroups",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkWorkspaces",
                columns: table => new
                {
                    CreationKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Color = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Icon = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OwnerEmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreatedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaces_Employees_CreatedByEmployeeId",
                        column: x => x.CreatedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaces_Employees_OwnerEmployeeId",
                        column: x => x.OwnerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspaceHistories",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ActorEmployeeId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaceHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceHistories_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspaceMembers",
                columns: table => new
                {
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Role = table.Column<byte>(type: "tinyint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    AddedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RemovedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaceMembers", x => new { x.WorkspaceId, x.EmployeeId });
                    table.CheckConstraint("CK_WorkWorkspaceMember_Role", "[Role] IN (1,2)");
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceMembers_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceMembers_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspaceSettings",
                columns: table => new
                {
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    MembersCanCreateTasks = table.Column<bool>(type: "bit", nullable: false),
                    MembersCanAssignTasks = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaceSettings", x => x.WorkspaceId);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceSettings_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkWorkspaceUserPreferences",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    WorkspaceId = table.Column<int>(type: "int", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsPinned = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkWorkspaceUserPreferences", x => new { x.UserId, x.WorkspaceId })
                        .Annotation("SqlServer:Clustered", false);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceUserPreferences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkWorkspaceUserPreferences_WorkWorkspaces_WorkspaceId",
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
                    { 149, "Create", (byte)2, (byte)1, "PersonalWorkspaces.Create", "PERSONALWORKSPACES.CREATE", false, "PersonalWorkspaces.Create (Cá nhân)", true, "PersonalWorkspaces", 149 },
                    { 150, "Edit", (byte)3, (byte)1, "PersonalWorkspaces.Edit", "PERSONALWORKSPACES.EDIT", false, "PersonalWorkspaces.Edit (Cá nhân)", true, "PersonalWorkspaces", 150 },
                    { 151, "ManageMembers", (byte)5, (byte)1, "PersonalWorkspaces.ManageMembers", "PERSONALWORKSPACES.MANAGEMEMBERS", false, "PersonalWorkspaces.ManageMembers (Cá nhân)", true, "PersonalWorkspaces", 151 },
                    { 152, "ManageRoles", (byte)5, (byte)1, "PersonalWorkspaces.ManageRoles", "PERSONALWORKSPACES.MANAGEROLES", false, "PersonalWorkspaces.ManageRoles (Cá nhân)", true, "PersonalWorkspaces", 152 },
                    { 153, "TransferOwnership", (byte)5, (byte)1, "PersonalWorkspaces.TransferOwnership", "PERSONALWORKSPACES.TRANSFEROWNERSHIP", false, "PersonalWorkspaces.TransferOwnership (Cá nhân)", true, "PersonalWorkspaces", 153 },
                    { 154, "Archive", (byte)5, (byte)1, "PersonalWorkspaces.Archive", "PERSONALWORKSPACES.ARCHIVE", false, "PersonalWorkspaces.Archive (Cá nhân)", true, "PersonalWorkspaces", 154 },
                    { 155, "Restore", (byte)5, (byte)1, "PersonalWorkspaces.Restore", "PERSONALWORKSPACES.RESTORE", false, "PersonalWorkspaces.Restore (Cá nhân)", true, "PersonalWorkspaces", 155 },
                    { 156, "CreateGroup", (byte)5, (byte)1, "PersonalWorkspaces.CreateGroup", "PERSONALWORKSPACES.CREATEGROUP", false, "PersonalWorkspaces.CreateGroup (Cá nhân)", true, "PersonalWorkspaces", 156 },
                    { 157, "EditGroup", (byte)5, (byte)1, "PersonalWorkspaces.EditGroup", "PERSONALWORKSPACES.EDITGROUP", false, "PersonalWorkspaces.EditGroup (Cá nhân)", true, "PersonalWorkspaces", 157 },
                    { 158, "AddMember", (byte)5, (byte)2, "Workspaces.AddMember", "WORKSPACES.ADDMEMBER", false, "Workspaces.AddMember (Quản lý)", true, "Workspaces", 158 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaces_CreatedByEmployeeId_CreationKey",
                table: "WorkWorkspaces",
                columns: new[] { "CreatedByEmployeeId", "CreationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_WorkspaceId_IsArchived_Status_DueAt",
                table: "WorkTasks",
                columns: new[] { "WorkspaceId", "IsArchived", "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkGroups_WorkspaceId_IsArchived_SortOrder",
                table: "WorkGroups",
                columns: new[] { "WorkspaceId", "IsArchived", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceHistories_WorkspaceId_CreatedAtUtc",
                table: "WorkWorkspaceHistories",
                columns: new[] { "WorkspaceId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceMembers_EmployeeId_IsActive_WorkspaceId",
                table: "WorkWorkspaceMembers",
                columns: new[] { "EmployeeId", "IsActive", "WorkspaceId" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaces_CreatedByEmployeeId",
                table: "WorkWorkspaces",
                column: "CreatedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaces_OwnerEmployeeId_IsArchived",
                table: "WorkWorkspaces",
                columns: new[] { "OwnerEmployeeId", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkWorkspaceUserPreferences_WorkspaceId",
                table: "WorkWorkspaceUserPreferences",
                column: "WorkspaceId");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkGroups_WorkWorkspaces_WorkspaceId",
                table: "WorkGroups",
                column: "WorkspaceId",
                principalTable: "WorkWorkspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WorkTasks_WorkWorkspaces_WorkspaceId",
                table: "WorkTasks",
                column: "WorkspaceId",
                principalTable: "WorkWorkspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkGroups_WorkWorkspaces_WorkspaceId",
                table: "WorkGroups");

            migrationBuilder.DropForeignKey(
                name: "FK_WorkTasks_WorkWorkspaces_WorkspaceId",
                table: "WorkTasks");

            migrationBuilder.DropTable(
                name: "WorkWorkspaceHistories");

            migrationBuilder.DropTable(
                name: "WorkWorkspaceMembers");

            migrationBuilder.DropTable(
                name: "WorkWorkspaceSettings");

            migrationBuilder.DropTable(
                name: "WorkWorkspaceUserPreferences");

            migrationBuilder.DropTable(
                name: "WorkWorkspaces");

            migrationBuilder.DropIndex(
                name: "IX_WorkTasks_WorkspaceId_IsArchived_Status_DueAt",
                table: "WorkTasks");

            migrationBuilder.DropIndex(
                name: "IX_WorkGroups_WorkspaceId_IsArchived_SortOrder",
                table: "WorkGroups");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 149);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 150);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 151);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 152);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 153);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 154);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 155);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 156);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 157);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 158);

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "WorkPersonalGroups");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "WorkGroups");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "WorkGroups");

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "WorkGroups");
        }
    }
}
