using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkTaskOperationalRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowReopen",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "DefaultRequiresReview",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequireAcceptance",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequireCancellationReason",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequireCompletedChecklist",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequireCompletedChildren",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequireDeadline",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequireDescription",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequireResult",
                table: "WorkWorkspaceSettings",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<byte>(
                name: "AcceptanceState",
                table: "WorkTasks",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedDueAt",
                table: "WorkTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkflowRulesJson",
                table: "WorkTasks",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkTaskOperationalRequests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkTaskId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    RequestedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    OriginalDueAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ProposedDueAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OriginalAssigneeEmployeeId = table.Column<int>(type: "int", nullable: false),
                    ProposedAssigneeEmployeeId = table.Column<int>(type: "int", nullable: true),
                    OriginalStatus = table.Column<int>(type: "int", nullable: false),
                    DecidedByEmployeeId = table.Column<int>(type: "int", nullable: true),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskOperationalRequests", x => x.Id);
                    table.CheckConstraint("CK_WorkOperational_Decision", "([Status]=0 AND [DecidedAtUtc] IS NULL AND [DecidedByEmployeeId] IS NULL) OR ([Status] IN (1,2,3) AND [DecidedAtUtc] IS NOT NULL AND [DecidedByEmployeeId] IS NOT NULL)");
                    table.CheckConstraint("CK_WorkOperational_Kind", "[Kind] IN (1,2,3)");
                    table.CheckConstraint("CK_WorkOperational_Payload", "([Kind]=1 AND [ProposedDueAt] IS NOT NULL AND [ProposedAssigneeEmployeeId] IS NULL) OR ([Kind]=2 AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NOT NULL) OR ([Kind]=3 AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NULL)");
                    table.CheckConstraint("CK_WorkOperational_Status", "[Status] IN (0,1,2,3)");
                    table.ForeignKey(
                        name: "FK_WorkTaskOperationalRequests_Employees_DecidedByEmployeeId",
                        column: x => x.DecidedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskOperationalRequests_Employees_OriginalAssigneeEmployeeId",
                        column: x => x.OriginalAssigneeEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskOperationalRequests_Employees_ProposedAssigneeEmployeeId",
                        column: x => x.ProposedAssigneeEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskOperationalRequests_Employees_RequestedByEmployeeId",
                        column: x => x.RequestedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskOperationalRequests_WorkTasks_WorkTaskId",
                        column: x => x.WorkTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AuthV2Permissions",
                columns: new[] { "Id", "ActionCode", "ActionType", "Category", "Code", "CodeNormalized", "DefaultEligible", "Description", "IsActive", "ModuleCode", "SortOrder" },
                values: new object[,]
                {
                    { 163, "Accept", (byte)5, (byte)1, "PersonalWorkTasks.Accept", "PERSONALWORKTASKS.ACCEPT", false, "PersonalWorkTasks.Accept (Cá nhân)", true, "PersonalWorkTasks", 163 },
                    { 164, "RequestExtension", (byte)5, (byte)1, "PersonalWorkTasks.RequestExtension", "PERSONALWORKTASKS.REQUESTEXTENSION", false, "PersonalWorkTasks.RequestExtension (Cá nhân)", true, "PersonalWorkTasks", 164 },
                    { 165, "DecideExtension", (byte)5, (byte)1, "PersonalWorkTasks.DecideExtension", "PERSONALWORKTASKS.DECIDEEXTENSION", false, "PersonalWorkTasks.DecideExtension (Cá nhân)", true, "PersonalWorkTasks", 165 },
                    { 166, "RequestTransfer", (byte)5, (byte)1, "PersonalWorkTasks.RequestTransfer", "PERSONALWORKTASKS.REQUESTTRANSFER", false, "PersonalWorkTasks.RequestTransfer (Cá nhân)", true, "PersonalWorkTasks", 166 },
                    { 167, "DecideTransfer", (byte)5, (byte)1, "PersonalWorkTasks.DecideTransfer", "PERSONALWORKTASKS.DECIDETRANSFER", false, "PersonalWorkTasks.DecideTransfer (Cá nhân)", true, "PersonalWorkTasks", 167 },
                    { 168, "RequestReopen", (byte)5, (byte)1, "PersonalWorkTasks.RequestReopen", "PERSONALWORKTASKS.REQUESTREOPEN", false, "PersonalWorkTasks.RequestReopen (Cá nhân)", true, "PersonalWorkTasks", 168 },
                    { 169, "DecideReopen", (byte)5, (byte)1, "PersonalWorkTasks.DecideReopen", "PERSONALWORKTASKS.DECIDEREOPEN", false, "PersonalWorkTasks.DecideReopen (Cá nhân)", true, "PersonalWorkTasks", 169 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkTask_Acceptance",
                table: "WorkTasks",
                sql: "[AcceptanceState] IN (0,1,2,3)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkTaskReview_Rating",
                table: "WorkTaskReviews",
                sql: "[Rating] IS NULL OR [Rating] BETWEEN 1 AND 5");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskOperationalRequests_DecidedByEmployeeId",
                table: "WorkTaskOperationalRequests",
                column: "DecidedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskOperationalRequests_OriginalAssigneeEmployeeId",
                table: "WorkTaskOperationalRequests",
                column: "OriginalAssigneeEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskOperationalRequests_ProposedAssigneeEmployeeId",
                table: "WorkTaskOperationalRequests",
                column: "ProposedAssigneeEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskOperationalRequests_RequestedByEmployeeId",
                table: "WorkTaskOperationalRequests",
                column: "RequestedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskOperationalRequests_WorkTaskId",
                table: "WorkTaskOperationalRequests",
                column: "WorkTaskId",
                unique: true,
                filter: "[Status] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkTaskOperationalRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkTask_Acceptance",
                table: "WorkTasks");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkTaskReview_Rating",
                table: "WorkTaskReviews");

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 163);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 164);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 165);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 166);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 167);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 168);

            migrationBuilder.DeleteData(
                table: "AuthV2Permissions",
                keyColumn: "Id",
                keyValue: 169);

            migrationBuilder.DropColumn(
                name: "AllowReopen",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "DefaultRequiresReview",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "RequireAcceptance",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "RequireCancellationReason",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "RequireCompletedChecklist",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "RequireCompletedChildren",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "RequireDeadline",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "RequireDescription",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "RequireResult",
                table: "WorkWorkspaceSettings");

            migrationBuilder.DropColumn(
                name: "AcceptanceState",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "CompletedDueAt",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "WorkflowRulesJson",
                table: "WorkTasks");
        }
    }
}
