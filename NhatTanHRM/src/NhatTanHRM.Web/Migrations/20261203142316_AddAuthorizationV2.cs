using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthorizationV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuthV2AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    EntityKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    PolicyVersion = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuthV2AuditLogs_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2BackfillBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceChecksum = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    MappingVersion = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ItemCount = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2BackfillBatches", x => x.Id);
                    table.CheckConstraint("CK_AuthV2Backfill_Count", "[ItemCount] >= 0");
                    table.ForeignKey(
                        name: "FK_AuthV2BackfillBatches_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2Permissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CodeNormalized = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Category = table.Column<byte>(type: "tinyint", nullable: false),
                    ModuleCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ActionCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ActionType = table.Column<byte>(type: "tinyint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DefaultEligible = table.Column<bool>(type: "bit", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2Permissions", x => x.Id);
                    table.CheckConstraint("CK_AuthV2Permissions_Action", "[ActionType] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_AuthV2Permissions_Category", "[Category] IN (1,2)");
                    table.CheckConstraint("CK_AuthV2Permissions_Code", "LEN([Code]) > 0 AND [CodeNormalized] = UPPER([Code]) COLLATE Latin1_General_100_BIN2");
                });

            migrationBuilder.CreateTable(
                name: "AuthV2PolicyState",
                columns: table => new
                {
                    Slot = table.Column<byte>(type: "tinyint", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2PolicyState", x => x.Slot);
                    table.CheckConstraint("CK_AuthV2PolicyState_Slot", "[Slot] = 1");
                    table.CheckConstraint("CK_AuthV2PolicyState_Version", "[Version] >= 1");
                    table.ForeignKey(
                        name: "FK_AuthV2PolicyState_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2SuperAdmin",
                columns: table => new
                {
                    Slot = table.Column<byte>(type: "tinyint", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2SuperAdmin", x => x.Slot);
                    table.CheckConstraint("CK_AuthV2SuperAdmin_Slot", "[Slot] = 1");
                    table.ForeignKey(
                        name: "FK_AuthV2SuperAdmin_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2UserScopes",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2UserScopes", x => x.UserId);
                    table.CheckConstraint("CK_AuthV2Scopes_Kind", "[Kind] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_AuthV2UserScopes_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthV2UserScopes_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2BackfillItems",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ItemKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AfterJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DeltaJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2BackfillItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuthV2BackfillItems_AuthV2BackfillBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "AuthV2BackfillBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2PermissionDependencies",
                columns: table => new
                {
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    RequiredPermissionId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2PermissionDependencies", x => new { x.PermissionId, x.RequiredPermissionId });
                    table.CheckConstraint("CK_AuthV2Dependencies_NotSelf", "[PermissionId] <> [RequiredPermissionId]");
                    table.ForeignKey(
                        name: "FK_AuthV2PermissionDependencies_AuthV2Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "AuthV2Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthV2PermissionDependencies_AuthV2Permissions_RequiredPermissionId",
                        column: x => x.RequiredPermissionId,
                        principalTable: "AuthV2Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2RoleGrants",
                columns: table => new
                {
                    RoleId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2RoleGrants", x => new { x.RoleId, x.PermissionId })
                        .Annotation("SqlServer:Clustered", false);
                    table.ForeignKey(
                        name: "FK_AuthV2RoleGrants_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthV2RoleGrants_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthV2RoleGrants_AuthV2Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "AuthV2Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2UserOverrides",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    Effect = table.Column<byte>(type: "tinyint", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2UserOverrides", x => new { x.UserId, x.PermissionId })
                        .Annotation("SqlServer:Clustered", false);
                    table.CheckConstraint("CK_AuthV2Overrides_Effect", "[Effect] IN (1,2)");
                    table.ForeignKey(
                        name: "FK_AuthV2UserOverrides_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthV2UserOverrides_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthV2UserOverrides_AuthV2Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "AuthV2Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DefaultPermissions",
                columns: table => new
                {
                    PermissionId = table.Column<int>(type: "int", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DefaultPermissions", x => x.PermissionId);
                    table.ForeignKey(
                        name: "FK_DefaultPermissions_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DefaultPermissions_AuthV2Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "AuthV2Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthV2UserScopeBranches",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    BranchId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthV2UserScopeBranches", x => new { x.UserId, x.BranchId })
                        .Annotation("SqlServer:Clustered", false);
                    table.ForeignKey(
                        name: "FK_AuthV2UserScopeBranches_AuthV2UserScopes_UserId",
                        column: x => x.UserId,
                        principalTable: "AuthV2UserScopes",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthV2UserScopeBranches_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "BranchId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 1, "Manage", (byte)5, (byte)2, "Dashboard.Manage", "DASHBOARD.MANAGE", true, "Dashboard.Manage (Quản lý)", true, "Dashboard", 1 },
                    { 2, "View", (byte)1, (byte)2, "Employees.View", "EMPLOYEES.VIEW", true, "Employees.View (Quản lý)", true, "Employees", 2 },
                    { 3, "Create", (byte)2, (byte)2, "Employees.Create", "EMPLOYEES.CREATE", true, "Employees.Create (Quản lý)", true, "Employees", 3 },
                    { 4, "Edit", (byte)3, (byte)2, "Employees.Edit", "EMPLOYEES.EDIT", true, "Employees.Edit (Quản lý)", true, "Employees", 4 },
                    { 5, "Delete", (byte)4, (byte)2, "Employees.Delete", "EMPLOYEES.DELETE", true, "Employees.Delete (Quản lý)", true, "Employees", 5 },
                    { 6, "Export", (byte)5, (byte)2, "Employees.Export", "EMPLOYEES.EXPORT", true, "Employees.Export (Quản lý)", true, "Employees", 6 },
                    { 7, "DeleteDocument", (byte)5, (byte)2, "Employees.DeleteDocument", "EMPLOYEES.DELETEDOCUMENT", true, "Employees.DeleteDocument (Quản lý)", true, "Employees", 7 },
                    { 8, "View", (byte)1, (byte)2, "Candidates.View", "CANDIDATES.VIEW", true, "Candidates.View (Quản lý)", true, "Candidates", 8 },
                    { 9, "Create", (byte)2, (byte)2, "Candidates.Create", "CANDIDATES.CREATE", true, "Candidates.Create (Quản lý)", true, "Candidates", 9 },
                    { 10, "Edit", (byte)3, (byte)2, "Candidates.Edit", "CANDIDATES.EDIT", true, "Candidates.Edit (Quản lý)", true, "Candidates", 10 },
                    { 11, "Delete", (byte)4, (byte)2, "Candidates.Delete", "CANDIDATES.DELETE", true, "Candidates.Delete (Quản lý)", true, "Candidates", 11 },
                    { 12, "Download", (byte)5, (byte)2, "Candidates.Download", "CANDIDATES.DOWNLOAD", true, "Candidates.Download (Quản lý)", true, "Candidates", 12 },
                    { 13, "Export", (byte)5, (byte)2, "Candidates.Export", "CANDIDATES.EXPORT", true, "Candidates.Export (Quản lý)", true, "Candidates", 13 },
                    { 14, "View", (byte)1, (byte)2, "Contracts.View", "CONTRACTS.VIEW", true, "Contracts.View (Quản lý)", true, "Contracts", 14 },
                    { 15, "Create", (byte)2, (byte)2, "Contracts.Create", "CONTRACTS.CREATE", true, "Contracts.Create (Quản lý)", true, "Contracts", 15 },
                    { 16, "Edit", (byte)3, (byte)2, "Contracts.Edit", "CONTRACTS.EDIT", true, "Contracts.Edit (Quản lý)", true, "Contracts", 16 },
                    { 17, "Delete", (byte)4, (byte)2, "Contracts.Delete", "CONTRACTS.DELETE", true, "Contracts.Delete (Quản lý)", true, "Contracts", 17 },
                    { 18, "Download", (byte)5, (byte)2, "Contracts.Download", "CONTRACTS.DOWNLOAD", true, "Contracts.Download (Quản lý)", true, "Contracts", 18 },
                    { 19, "Export", (byte)5, (byte)2, "Contracts.Export", "CONTRACTS.EXPORT", true, "Contracts.Export (Quản lý)", true, "Contracts", 19 },
                    { 20, "Cancel", (byte)5, (byte)2, "Contracts.Cancel", "CONTRACTS.CANCEL", true, "Contracts.Cancel (Quản lý)", true, "Contracts", 20 },
                    { 21, "Renew", (byte)5, (byte)2, "Contracts.Renew", "CONTRACTS.RENEW", true, "Contracts.Renew (Quản lý)", true, "Contracts", 21 },
                    { 22, "Terminate", (byte)5, (byte)2, "Contracts.Terminate", "CONTRACTS.TERMINATE", true, "Contracts.Terminate (Quản lý)", true, "Contracts", 22 },
                    { 23, "View", (byte)1, (byte)2, "ContractTypes.View", "CONTRACTTYPES.VIEW", true, "ContractTypes.View (Quản lý)", true, "ContractTypes", 23 },
                    { 24, "Create", (byte)2, (byte)2, "ContractTypes.Create", "CONTRACTTYPES.CREATE", true, "ContractTypes.Create (Quản lý)", true, "ContractTypes", 24 },
                    { 25, "Edit", (byte)3, (byte)2, "ContractTypes.Edit", "CONTRACTTYPES.EDIT", true, "ContractTypes.Edit (Quản lý)", true, "ContractTypes", 25 },
                    { 26, "Delete", (byte)4, (byte)2, "ContractTypes.Delete", "CONTRACTTYPES.DELETE", true, "ContractTypes.Delete (Quản lý)", true, "ContractTypes", 26 },
                    { 27, "View", (byte)1, (byte)2, "ProfileChanges.View", "PROFILECHANGES.VIEW", true, "ProfileChanges.View (Quản lý)", true, "ProfileChanges", 27 },
                    { 28, "Approve", (byte)5, (byte)2, "ProfileChanges.Approve", "PROFILECHANGES.APPROVE", true, "ProfileChanges.Approve (Quản lý)", true, "ProfileChanges", 28 },
                    { 29, "Reject", (byte)5, (byte)2, "ProfileChanges.Reject", "PROFILECHANGES.REJECT", true, "ProfileChanges.Reject (Quản lý)", true, "ProfileChanges", 29 },
                    { 30, "View", (byte)1, (byte)2, "Branches.View", "BRANCHES.VIEW", true, "Branches.View (Quản lý)", true, "Branches", 30 },
                    { 31, "Create", (byte)2, (byte)2, "Branches.Create", "BRANCHES.CREATE", true, "Branches.Create (Quản lý)", true, "Branches", 31 },
                    { 32, "Edit", (byte)3, (byte)2, "Branches.Edit", "BRANCHES.EDIT", true, "Branches.Edit (Quản lý)", true, "Branches", 32 },
                    { 33, "Delete", (byte)4, (byte)2, "Branches.Delete", "BRANCHES.DELETE", true, "Branches.Delete (Quản lý)", true, "Branches", 33 },
                    { 34, "View", (byte)1, (byte)2, "Departments.View", "DEPARTMENTS.VIEW", true, "Departments.View (Quản lý)", true, "Departments", 34 },
                    { 35, "Create", (byte)2, (byte)2, "Departments.Create", "DEPARTMENTS.CREATE", true, "Departments.Create (Quản lý)", true, "Departments", 35 },
                    { 36, "Edit", (byte)3, (byte)2, "Departments.Edit", "DEPARTMENTS.EDIT", true, "Departments.Edit (Quản lý)", true, "Departments", 36 },
                    { 37, "Delete", (byte)4, (byte)2, "Departments.Delete", "DEPARTMENTS.DELETE", true, "Departments.Delete (Quản lý)", true, "Departments", 37 },
                    { 38, "View", (byte)1, (byte)2, "Positions.View", "POSITIONS.VIEW", true, "Positions.View (Quản lý)", true, "Positions", 38 },
                    { 39, "Create", (byte)2, (byte)2, "Positions.Create", "POSITIONS.CREATE", true, "Positions.Create (Quản lý)", true, "Positions", 39 },
                    { 40, "Edit", (byte)3, (byte)2, "Positions.Edit", "POSITIONS.EDIT", true, "Positions.Edit (Quản lý)", true, "Positions", 40 },
                    { 41, "Delete", (byte)4, (byte)2, "Positions.Delete", "POSITIONS.DELETE", true, "Positions.Delete (Quản lý)", true, "Positions", 41 },
                    { 42, "View", (byte)1, (byte)2, "Accounts.View", "ACCOUNTS.VIEW", true, "Accounts.View (Quản lý)", true, "Accounts", 42 },
                    { 43, "Create", (byte)2, (byte)2, "Accounts.Create", "ACCOUNTS.CREATE", true, "Accounts.Create (Quản lý)", true, "Accounts", 43 },
                    { 44, "Edit", (byte)3, (byte)2, "Accounts.Edit", "ACCOUNTS.EDIT", true, "Accounts.Edit (Quản lý)", true, "Accounts", 44 },
                    { 45, "Delete", (byte)4, (byte)2, "Accounts.Delete", "ACCOUNTS.DELETE", true, "Accounts.Delete (Quản lý)", true, "Accounts", 45 },
                    { 46, "View", (byte)1, (byte)2, "Shifts.View", "SHIFTS.VIEW", true, "Shifts.View (Quản lý)", true, "Shifts", 46 },
                    { 47, "Create", (byte)2, (byte)2, "Shifts.Create", "SHIFTS.CREATE", true, "Shifts.Create (Quản lý)", true, "Shifts", 47 },
                    { 48, "Edit", (byte)3, (byte)2, "Shifts.Edit", "SHIFTS.EDIT", true, "Shifts.Edit (Quản lý)", true, "Shifts", 48 },
                    { 49, "Delete", (byte)4, (byte)2, "Shifts.Delete", "SHIFTS.DELETE", true, "Shifts.Delete (Quản lý)", true, "Shifts", 49 },
                    { 50, "Status", (byte)5, (byte)2, "Shifts.Status", "SHIFTS.STATUS", true, "Shifts.Status (Quản lý)", true, "Shifts", 50 },
                    { 51, "View", (byte)1, (byte)2, "SchedulePatterns.View", "SCHEDULEPATTERNS.VIEW", true, "SchedulePatterns.View (Quản lý)", true, "SchedulePatterns", 51 },
                    { 52, "Create", (byte)2, (byte)2, "SchedulePatterns.Create", "SCHEDULEPATTERNS.CREATE", true, "SchedulePatterns.Create (Quản lý)", true, "SchedulePatterns", 52 },
                    { 53, "Edit", (byte)3, (byte)2, "SchedulePatterns.Edit", "SCHEDULEPATTERNS.EDIT", true, "SchedulePatterns.Edit (Quản lý)", true, "SchedulePatterns", 53 },
                    { 54, "Delete", (byte)4, (byte)2, "SchedulePatterns.Delete", "SCHEDULEPATTERNS.DELETE", true, "SchedulePatterns.Delete (Quản lý)", true, "SchedulePatterns", 54 },
                    { 55, "View", (byte)1, (byte)2, "Schedules.View", "SCHEDULES.VIEW", true, "Schedules.View (Quản lý)", true, "Schedules", 55 },
                    { 56, "Plan", (byte)5, (byte)2, "Schedules.Plan", "SCHEDULES.PLAN", true, "Schedules.Plan (Quản lý)", true, "Schedules", 56 },
                    { 57, "Save", (byte)5, (byte)2, "Schedules.Save", "SCHEDULES.SAVE", true, "Schedules.Save (Quản lý)", true, "Schedules", 57 },
                    { 58, "History", (byte)5, (byte)2, "Schedules.History", "SCHEDULES.HISTORY", true, "Schedules.History (Quản lý)", true, "Schedules", 58 },
                    { 59, "View", (byte)1, (byte)2, "ManagedAttendance.View", "MANAGEDATTENDANCE.VIEW", true, "ManagedAttendance.View (Quản lý)", true, "ManagedAttendance", 59 },
                    { 60, "View", (byte)1, (byte)2, "AttendanceDevices.View", "ATTENDANCEDEVICES.VIEW", true, "AttendanceDevices.View (Quản lý)", true, "AttendanceDevices", 60 },
                    { 61, "Create", (byte)2, (byte)2, "AttendanceDevices.Create", "ATTENDANCEDEVICES.CREATE", true, "AttendanceDevices.Create (Quản lý)", true, "AttendanceDevices", 61 },
                    { 62, "Edit", (byte)3, (byte)2, "AttendanceDevices.Edit", "ATTENDANCEDEVICES.EDIT", true, "AttendanceDevices.Edit (Quản lý)", true, "AttendanceDevices", 62 },
                    { 63, "Delete", (byte)4, (byte)2, "AttendanceDevices.Delete", "ATTENDANCEDEVICES.DELETE", true, "AttendanceDevices.Delete (Quản lý)", true, "AttendanceDevices", 63 },
                    { 64, "View", (byte)1, (byte)2, "AttendanceMappings.View", "ATTENDANCEMAPPINGS.VIEW", true, "AttendanceMappings.View (Quản lý)", true, "AttendanceMappings", 64 },
                    { 65, "Create", (byte)2, (byte)2, "AttendanceMappings.Create", "ATTENDANCEMAPPINGS.CREATE", true, "AttendanceMappings.Create (Quản lý)", true, "AttendanceMappings", 65 },
                    { 66, "Edit", (byte)3, (byte)2, "AttendanceMappings.Edit", "ATTENDANCEMAPPINGS.EDIT", true, "AttendanceMappings.Edit (Quản lý)", true, "AttendanceMappings", 66 },
                    { 67, "View", (byte)1, (byte)2, "AttendanceEvents.View", "ATTENDANCEEVENTS.VIEW", true, "AttendanceEvents.View (Quản lý)", true, "AttendanceEvents", 67 },
                    { 68, "Export", (byte)5, (byte)2, "AttendanceEvents.Export", "ATTENDANCEEVENTS.EXPORT", true, "AttendanceEvents.Export (Quản lý)", true, "AttendanceEvents", 68 },
                    { 69, "Resolve", (byte)5, (byte)2, "AttendanceEvents.Resolve", "ATTENDANCEEVENTS.RESOLVE", true, "AttendanceEvents.Resolve (Quản lý)", true, "AttendanceEvents", 69 },
                    { 70, "Reprocess", (byte)5, (byte)2, "AttendanceEvents.Reprocess", "ATTENDANCEEVENTS.REPROCESS", true, "AttendanceEvents.Reprocess (Quản lý)", true, "AttendanceEvents", 70 },
                    { 71, "View", (byte)1, (byte)2, "AttendanceExplanation.View", "ATTENDANCEEXPLANATION.VIEW", true, "AttendanceExplanation.View (Quản lý)", true, "AttendanceExplanation", 71 },
                    { 72, "Approve", (byte)5, (byte)2, "AttendanceExplanation.Approve", "ATTENDANCEEXPLANATION.APPROVE", true, "AttendanceExplanation.Approve (Quản lý)", true, "AttendanceExplanation", 72 },
                    { 73, "Reject", (byte)5, (byte)2, "AttendanceExplanation.Reject", "ATTENDANCEEXPLANATION.REJECT", true, "AttendanceExplanation.Reject (Quản lý)", true, "AttendanceExplanation", 73 },
                    { 74, "Download", (byte)5, (byte)2, "AttendanceExplanation.Download", "ATTENDANCEEXPLANATION.DOWNLOAD", true, "AttendanceExplanation.Download (Quản lý)", true, "AttendanceExplanation", 74 },
                    { 75, "Export", (byte)5, (byte)2, "AttendanceExplanation.Export", "ATTENDANCEEXPLANATION.EXPORT", true, "AttendanceExplanation.Export (Quản lý)", true, "AttendanceExplanation", 75 },
                    { 76, "View", (byte)1, (byte)2, "Leave.View", "LEAVE.VIEW", true, "Leave.View (Quản lý)", true, "Leave", 76 },
                    { 77, "Approve", (byte)5, (byte)2, "Leave.Approve", "LEAVE.APPROVE", true, "Leave.Approve (Quản lý)", true, "Leave", 77 },
                    { 78, "Reject", (byte)5, (byte)2, "Leave.Reject", "LEAVE.REJECT", true, "Leave.Reject (Quản lý)", true, "Leave", 78 },
                    { 79, "Cancel", (byte)5, (byte)2, "Leave.Cancel", "LEAVE.CANCEL", true, "Leave.Cancel (Quản lý)", true, "Leave", 79 },
                    { 80, "Download", (byte)5, (byte)2, "Leave.Download", "LEAVE.DOWNLOAD", true, "Leave.Download (Quản lý)", true, "Leave", 80 },
                    { 81, "View", (byte)1, (byte)2, "Overtime.View", "OVERTIME.VIEW", true, "Overtime.View (Quản lý)", true, "Overtime", 81 },
                    { 82, "Approve", (byte)5, (byte)2, "Overtime.Approve", "OVERTIME.APPROVE", true, "Overtime.Approve (Quản lý)", true, "Overtime", 82 },
                    { 83, "Reject", (byte)5, (byte)2, "Overtime.Reject", "OVERTIME.REJECT", true, "Overtime.Reject (Quản lý)", true, "Overtime", 83 },
                    { 84, "Cancel", (byte)5, (byte)2, "Overtime.Cancel", "OVERTIME.CANCEL", true, "Overtime.Cancel (Quản lý)", true, "Overtime", 84 },
                    { 85, "Confirm", (byte)5, (byte)2, "Overtime.Confirm", "OVERTIME.CONFIRM", true, "Overtime.Confirm (Quản lý)", true, "Overtime", 85 },
                    { 86, "Download", (byte)5, (byte)2, "Overtime.Download", "OVERTIME.DOWNLOAD", true, "Overtime.Download (Quản lý)", true, "Overtime", 86 },
                    { 87, "Report", (byte)5, (byte)2, "Overtime.Report", "OVERTIME.REPORT", true, "Overtime.Report (Quản lý)", true, "Overtime", 87 },
                    { 88, "Export", (byte)5, (byte)2, "Overtime.Export", "OVERTIME.EXPORT", true, "Overtime.Export (Quản lý)", true, "Overtime", 88 },
                    { 89, "View", (byte)1, (byte)2, "LeaveTypes.View", "LEAVETYPES.VIEW", true, "LeaveTypes.View (Quản lý)", true, "LeaveTypes", 89 },
                    { 90, "Create", (byte)2, (byte)2, "LeaveTypes.Create", "LEAVETYPES.CREATE", true, "LeaveTypes.Create (Quản lý)", true, "LeaveTypes", 90 },
                    { 91, "Edit", (byte)3, (byte)2, "LeaveTypes.Edit", "LEAVETYPES.EDIT", true, "LeaveTypes.Edit (Quản lý)", true, "LeaveTypes", 91 },
                    { 92, "Delete", (byte)4, (byte)2, "LeaveTypes.Delete", "LEAVETYPES.DELETE", true, "LeaveTypes.Delete (Quản lý)", true, "LeaveTypes", 92 },
                    { 93, "View", (byte)1, (byte)2, "LeaveBalances.View", "LEAVEBALANCES.VIEW", true, "LeaveBalances.View (Quản lý)", true, "LeaveBalances", 93 },
                    { 94, "Edit", (byte)3, (byte)2, "LeaveBalances.Edit", "LEAVEBALANCES.EDIT", true, "LeaveBalances.Edit (Quản lý)", true, "LeaveBalances", 94 },
                    { 95, "View", (byte)1, (byte)2, "OvertimeTypes.View", "OVERTIMETYPES.VIEW", true, "OvertimeTypes.View (Quản lý)", true, "OvertimeTypes", 95 },
                    { 96, "Edit", (byte)3, (byte)2, "OvertimeTypes.Edit", "OVERTIMETYPES.EDIT", true, "OvertimeTypes.Edit (Quản lý)", true, "OvertimeTypes", 96 },
                    { 97, "View", (byte)1, (byte)2, "OvertimeRates.View", "OVERTIMERATES.VIEW", true, "OvertimeRates.View (Quản lý)", true, "OvertimeRates", 97 },
                    { 98, "Create", (byte)2, (byte)2, "OvertimeRates.Create", "OVERTIMERATES.CREATE", true, "OvertimeRates.Create (Quản lý)", true, "OvertimeRates", 98 },
                    { 99, "View", (byte)1, (byte)2, "Holidays.View", "HOLIDAYS.VIEW", true, "Holidays.View (Quản lý)", true, "Holidays", 99 },
                    { 100, "Create", (byte)2, (byte)2, "Holidays.Create", "HOLIDAYS.CREATE", true, "Holidays.Create (Quản lý)", true, "Holidays", 100 },
                    { 101, "Edit", (byte)3, (byte)2, "Holidays.Edit", "HOLIDAYS.EDIT", true, "Holidays.Edit (Quản lý)", true, "Holidays", 101 },
                    { 102, "Assign", (byte)5, (byte)2, "WorkTasks.Assign", "WORKTASKS.ASSIGN", true, "WorkTasks.Assign (Quản lý)", true, "WorkTasks", 102 },
                    { 103, "View", (byte)1, (byte)2, "WorkManagement.View", "WORKMANAGEMENT.VIEW", true, "WorkManagement.View (Quản lý)", true, "WorkManagement", 103 },
                    { 104, "Delete", (byte)4, (byte)2, "WorkManagement.Delete", "WORKMANAGEMENT.DELETE", true, "WorkManagement.Delete (Quản lý)", true, "WorkManagement", 104 },
                    { 105, "View", (byte)1, (byte)2, "WorkReports.View", "WORKREPORTS.VIEW", true, "WorkReports.View (Quản lý)", true, "WorkReports", 105 },
                    { 106, "View", (byte)1, (byte)2, "ApprovalWorkflows.View", "APPROVALWORKFLOWS.VIEW", true, "ApprovalWorkflows.View (Quản lý)", true, "ApprovalWorkflows", 106 },
                    { 107, "Edit", (byte)3, (byte)2, "ApprovalWorkflows.Edit", "APPROVALWORKFLOWS.EDIT", true, "ApprovalWorkflows.Edit (Quản lý)", true, "ApprovalWorkflows", 107 },
                    { 108, "Reassign", (byte)5, (byte)2, "ApprovalWorkflows.Reassign", "APPROVALWORKFLOWS.REASSIGN", true, "ApprovalWorkflows.Reassign (Quản lý)", true, "ApprovalWorkflows", 108 },
                    { 109, "View", (byte)1, (byte)1, "PersonalDashboard.View", "PERSONALDASHBOARD.VIEW", true, "PersonalDashboard.View (Cá nhân)", true, "PersonalDashboard", 109 },
                    { 110, "View", (byte)1, (byte)1, "PersonalProfile.View", "PERSONALPROFILE.VIEW", true, "PersonalProfile.View (Cá nhân)", true, "PersonalProfile", 110 },
                    { 111, "RequestChange", (byte)5, (byte)1, "PersonalProfile.RequestChange", "PERSONALPROFILE.REQUESTCHANGE", true, "PersonalProfile.RequestChange (Cá nhân)", true, "PersonalProfile", 111 },
                    { 112, "View", (byte)1, (byte)1, "PersonalProfileChanges.View", "PERSONALPROFILECHANGES.VIEW", true, "PersonalProfileChanges.View (Cá nhân)", true, "PersonalProfileChanges", 112 },
                    { 113, "View", (byte)1, (byte)1, "PersonalSchedule.View", "PERSONALSCHEDULE.VIEW", true, "PersonalSchedule.View (Cá nhân)", true, "PersonalSchedule", 113 },
                    { 114, "View", (byte)1, (byte)1, "PersonalAttendance.View", "PERSONALATTENDANCE.VIEW", true, "PersonalAttendance.View (Cá nhân)", true, "PersonalAttendance", 114 },
                    { 115, "View", (byte)1, (byte)1, "PersonalContracts.View", "PERSONALCONTRACTS.VIEW", true, "PersonalContracts.View (Cá nhân)", true, "PersonalContracts", 115 },
                    { 116, "Download", (byte)5, (byte)1, "PersonalContracts.Download", "PERSONALCONTRACTS.DOWNLOAD", true, "PersonalContracts.Download (Cá nhân)", true, "PersonalContracts", 116 },
                    { 117, "View", (byte)1, (byte)1, "PersonalLeave.View", "PERSONALLEAVE.VIEW", true, "PersonalLeave.View (Cá nhân)", true, "PersonalLeave", 117 },
                    { 118, "Create", (byte)2, (byte)1, "PersonalLeave.Create", "PERSONALLEAVE.CREATE", true, "PersonalLeave.Create (Cá nhân)", true, "PersonalLeave", 118 },
                    { 119, "Cancel", (byte)5, (byte)1, "PersonalLeave.Cancel", "PERSONALLEAVE.CANCEL", true, "PersonalLeave.Cancel (Cá nhân)", true, "PersonalLeave", 119 },
                    { 120, "Download", (byte)5, (byte)1, "PersonalLeave.Download", "PERSONALLEAVE.DOWNLOAD", true, "PersonalLeave.Download (Cá nhân)", true, "PersonalLeave", 120 },
                    { 121, "View", (byte)1, (byte)1, "PersonalOvertime.View", "PERSONALOVERTIME.VIEW", true, "PersonalOvertime.View (Cá nhân)", true, "PersonalOvertime", 121 },
                    { 122, "Create", (byte)2, (byte)1, "PersonalOvertime.Create", "PERSONALOVERTIME.CREATE", true, "PersonalOvertime.Create (Cá nhân)", true, "PersonalOvertime", 122 },
                    { 123, "Cancel", (byte)5, (byte)1, "PersonalOvertime.Cancel", "PERSONALOVERTIME.CANCEL", true, "PersonalOvertime.Cancel (Cá nhân)", true, "PersonalOvertime", 123 },
                    { 124, "Download", (byte)5, (byte)1, "PersonalOvertime.Download", "PERSONALOVERTIME.DOWNLOAD", true, "PersonalOvertime.Download (Cá nhân)", true, "PersonalOvertime", 124 },
                    { 125, "View", (byte)1, (byte)1, "PersonalAttendanceExplanation.View", "PERSONALATTENDANCEEXPLANATION.VIEW", true, "PersonalAttendanceExplanation.View (Cá nhân)", true, "PersonalAttendanceExplanation", 125 },
                    { 126, "Create", (byte)2, (byte)1, "PersonalAttendanceExplanation.Create", "PERSONALATTENDANCEEXPLANATION.CREATE", true, "PersonalAttendanceExplanation.Create (Cá nhân)", true, "PersonalAttendanceExplanation", 126 },
                    { 127, "Cancel", (byte)5, (byte)1, "PersonalAttendanceExplanation.Cancel", "PERSONALATTENDANCEEXPLANATION.CANCEL", true, "PersonalAttendanceExplanation.Cancel (Cá nhân)", true, "PersonalAttendanceExplanation", 127 },
                    { 128, "Download", (byte)5, (byte)1, "PersonalAttendanceExplanation.Download", "PERSONALATTENDANCEEXPLANATION.DOWNLOAD", true, "PersonalAttendanceExplanation.Download (Cá nhân)", true, "PersonalAttendanceExplanation", 128 },
                    { 129, "View", (byte)1, (byte)1, "PersonalNotifications.View", "PERSONALNOTIFICATIONS.VIEW", true, "PersonalNotifications.View (Cá nhân)", true, "PersonalNotifications", 129 },
                    { 130, "Edit", (byte)3, (byte)1, "PersonalNotifications.Edit", "PERSONALNOTIFICATIONS.EDIT", true, "PersonalNotifications.Edit (Cá nhân)", true, "PersonalNotifications", 130 },
                    { 131, "Subscribe", (byte)5, (byte)1, "PersonalNotifications.Subscribe", "PERSONALNOTIFICATIONS.SUBSCRIBE", true, "PersonalNotifications.Subscribe (Cá nhân)", true, "PersonalNotifications", 131 },
                    { 132, "View", (byte)1, (byte)1, "PersonalWorkTasks.View", "PERSONALWORKTASKS.VIEW", true, "PersonalWorkTasks.View (Cá nhân)", true, "PersonalWorkTasks", 132 },
                    { 133, "Create", (byte)2, (byte)1, "PersonalWorkTasks.Create", "PERSONALWORKTASKS.CREATE", true, "PersonalWorkTasks.Create (Cá nhân)", true, "PersonalWorkTasks", 133 },
                    { 134, "Delete", (byte)4, (byte)1, "PersonalWorkTasks.Delete", "PERSONALWORKTASKS.DELETE", true, "PersonalWorkTasks.Delete (Cá nhân)", true, "PersonalWorkTasks", 134 },
                    { 135, "Progress", (byte)5, (byte)1, "PersonalWorkTasks.Progress", "PERSONALWORKTASKS.PROGRESS", true, "PersonalWorkTasks.Progress (Cá nhân)", true, "PersonalWorkTasks", 135 },
                    { 136, "Checklist", (byte)5, (byte)1, "PersonalWorkTasks.Checklist", "PERSONALWORKTASKS.CHECKLIST", true, "PersonalWorkTasks.Checklist (Cá nhân)", true, "PersonalWorkTasks", 136 },
                    { 137, "Comment", (byte)5, (byte)1, "PersonalWorkTasks.Comment", "PERSONALWORKTASKS.COMMENT", true, "PersonalWorkTasks.Comment (Cá nhân)", true, "PersonalWorkTasks", 137 },
                    { 138, "Attach", (byte)5, (byte)1, "PersonalWorkTasks.Attach", "PERSONALWORKTASKS.ATTACH", true, "PersonalWorkTasks.Attach (Cá nhân)", true, "PersonalWorkTasks", 138 },
                    { 139, "Download", (byte)5, (byte)1, "PersonalWorkTasks.Download", "PERSONALWORKTASKS.DOWNLOAD", true, "PersonalWorkTasks.Download (Cá nhân)", true, "PersonalWorkTasks", 139 },
                    { 140, "SubmitResult", (byte)5, (byte)1, "PersonalWorkTasks.SubmitResult", "PERSONALWORKTASKS.SUBMITRESULT", true, "PersonalWorkTasks.SubmitResult (Cá nhân)", true, "PersonalWorkTasks", 140 },
                    { 141, "SavePreference", (byte)5, (byte)1, "PersonalWorkTasks.SavePreference", "PERSONALWORKTASKS.SAVEPREFERENCE", true, "PersonalWorkTasks.SavePreference (Cá nhân)", true, "PersonalWorkTasks", 141 },
                    { 142, "Review", (byte)5, (byte)1, "PersonalWorkTasks.Review", "PERSONALWORKTASKS.REVIEW", true, "PersonalWorkTasks.Review (Cá nhân)", true, "PersonalWorkTasks", 142 },
                    { 143, "SharedView", (byte)5, (byte)1, "PersonalWorkTasks.SharedView", "PERSONALWORKTASKS.SHAREDVIEW", true, "PersonalWorkTasks.SharedView (Cá nhân)", true, "PersonalWorkTasks", 143 },
                    { 144, "SharedCreate", (byte)5, (byte)1, "PersonalWorkTasks.SharedCreate", "PERSONALWORKTASKS.SHAREDCREATE", true, "PersonalWorkTasks.SharedCreate (Cá nhân)", true, "PersonalWorkTasks", 144 },
                    { 145, "View", (byte)1, (byte)1, "PersonalWorkGroups.View", "PERSONALWORKGROUPS.VIEW", true, "PersonalWorkGroups.View (Cá nhân)", true, "PersonalWorkGroups", 145 },
                    { 146, "Create", (byte)2, (byte)1, "PersonalWorkGroups.Create", "PERSONALWORKGROUPS.CREATE", true, "PersonalWorkGroups.Create (Cá nhân)", true, "PersonalWorkGroups", 146 },
                    { 147, "Edit", (byte)3, (byte)1, "PersonalWorkGroups.Edit", "PERSONALWORKGROUPS.EDIT", true, "PersonalWorkGroups.Edit (Cá nhân)", true, "PersonalWorkGroups", 147 },
                    { 148, "Delete", (byte)4, (byte)1, "PersonalWorkGroups.Delete", "PERSONALWORKGROUPS.DELETE", true, "PersonalWorkGroups.Delete (Cá nhân)", true, "PersonalWorkGroups", 148 }
                });

            migrationBuilder.InsertData(
                table: "AuthV2PermissionDependencies",
                columns: new[] { "PermissionId", "RequiredPermissionId" },
                values: new object[,]
                {
                    { 6, 2 },
                    { 12, 8 },
                    { 13, 8 },
                    { 18, 14 },
                    { 19, 14 },
                    { 58, 55 },
                    { 68, 67 },
                    { 74, 71 },
                    { 75, 71 },
                    { 80, 76 },
                    { 86, 81 },
                    { 87, 81 },
                    { 88, 81 },
                    { 88, 87 },
                    { 116, 115 },
                    { 120, 117 },
                    { 124, 121 },
                    { 128, 125 },
                    { 139, 132 },
                    { 143, 132 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2AuditLogs_ActorUserId",
                table: "AuthV2AuditLogs",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2AuditLogs_CreatedAt_Id",
                table: "AuthV2AuditLogs",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2BackfillBatches_ActorUserId",
                table: "AuthV2BackfillBatches",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2BackfillItems_BatchId_ItemKey",
                table: "AuthV2BackfillItems",
                columns: new[] { "BatchId", "ItemKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2BackfillItems_BatchId_Status",
                table: "AuthV2BackfillItems",
                columns: new[] { "BatchId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2PermissionDependencies_RequiredPermissionId",
                table: "AuthV2PermissionDependencies",
                column: "RequiredPermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2Permissions_Category_ModuleCode_SortOrder",
                table: "AuthV2Permissions",
                columns: new[] { "Category", "ModuleCode", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2Permissions_CodeNormalized",
                table: "AuthV2Permissions",
                column: "CodeNormalized",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2PolicyState_ActorUserId",
                table: "AuthV2PolicyState",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2RoleGrants_ActorUserId",
                table: "AuthV2RoleGrants",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2RoleGrants_PermissionId_RoleId",
                table: "AuthV2RoleGrants",
                columns: new[] { "PermissionId", "RoleId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2SuperAdmin_UserId",
                table: "AuthV2SuperAdmin",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2UserOverrides_ActorUserId",
                table: "AuthV2UserOverrides",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2UserOverrides_PermissionId_UserId",
                table: "AuthV2UserOverrides",
                columns: new[] { "PermissionId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2UserScopeBranches_BranchId_UserId",
                table: "AuthV2UserScopeBranches",
                columns: new[] { "BranchId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuthV2UserScopes_ActorUserId",
                table: "AuthV2UserScopes",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DefaultPermissions_ActorUserId",
                table: "DefaultPermissions",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_DefaultPermissions_UpdatedAt",
                table: "DefaultPermissions",
                column: "UpdatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuthV2AuditLogs");

            migrationBuilder.DropTable(
                name: "AuthV2BackfillItems");

            migrationBuilder.DropTable(
                name: "AuthV2PermissionDependencies");

            migrationBuilder.DropTable(
                name: "AuthV2PolicyState");

            migrationBuilder.DropTable(
                name: "AuthV2RoleGrants");

            migrationBuilder.DropTable(
                name: "AuthV2SuperAdmin");

            migrationBuilder.DropTable(
                name: "AuthV2UserOverrides");

            migrationBuilder.DropTable(
                name: "AuthV2UserScopeBranches");

            migrationBuilder.DropTable(
                name: "DefaultPermissions");

            migrationBuilder.DropTable(
                name: "AuthV2BackfillBatches");

            migrationBuilder.DropTable(
                name: "AuthV2UserScopes");

            migrationBuilder.DropTable(
                name: "AuthV2Permissions");
        }
    }
}
