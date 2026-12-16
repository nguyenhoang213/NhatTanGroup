using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkTemplatesAndRecurrence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WorkTaskTemplates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkspaceId = table.Column<int>(type: "int", nullable: true),
                    SourceTaskId = table.Column<int>(type: "int", nullable: false),
                    OwnerEmployeeId = table.Column<int>(type: "int", nullable: false),
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CreationKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentVersion = table.Column<int>(type: "int", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskTemplates", x => x.Id);
                    table.CheckConstraint("CK_WorkTaskTemplate_Version", "[CurrentVersion]>0");
                    table.ForeignKey(
                        name: "FK_WorkTaskTemplates_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskTemplates_Employees_OwnerEmployeeId",
                        column: x => x.OwnerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskTemplates_WorkTasks_SourceTaskId",
                        column: x => x.SourceTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskTemplates_WorkWorkspaces_WorkspaceId",
                        column: x => x.WorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskTemplateVersions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    BlueprintJson = table.Column<string>(type: "nvarchar(max)", maxLength: 1048576, nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedByEmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskTemplateVersions", x => x.Id);
                    table.CheckConstraint("CK_WorkTemplateVersion_Number", "[Version]>0");
                    table.ForeignKey(
                        name: "FK_WorkTaskTemplateVersions_Employees_CreatedByEmployeeId",
                        column: x => x.CreatedByEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskTemplateVersions_WorkTaskTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "WorkTaskTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkRecurringSchedules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    OwnerUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    OwnerEmployeeId = table.Column<int>(type: "int", nullable: false),
                    CreationKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TemplateVersionId = table.Column<long>(type: "bigint", nullable: false),
                    DestinationWorkspaceId = table.Column<int>(type: "int", nullable: true),
                    WorkGroupId = table.Column<int>(type: "int", nullable: true),
                    Privacy = table.Column<byte>(type: "tinyint", nullable: false),
                    AssigneeEmployeeId = table.Column<int>(type: "int", nullable: true),
                    ReviewerEmployeeId = table.Column<int>(type: "int", nullable: true),
                    DeadlineOffsetMinutes = table.Column<int>(type: "int", nullable: true),
                    Frequency = table.Column<byte>(type: "tinyint", nullable: false),
                    Interval = table.Column<int>(type: "int", nullable: false),
                    Weekdays = table.Column<int>(type: "int", nullable: false),
                    MissingDay = table.Column<byte>(type: "tinyint", nullable: false),
                    CatchUp = table.Column<byte>(type: "tinyint", nullable: false),
                    GraceMinutes = table.Column<int>(type: "int", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    StartsAtLocal = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAtLocal = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextIndex = table.Column<int>(type: "int", nullable: false),
                    NextRunAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsPaused = table.Column<bool>(type: "bit", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkRecurringSchedules", x => x.Id);
                    table.CheckConstraint("CK_WorkRecurringSchedule_Cursor", "[NextIndex]>=0 AND [Privacy] BETWEEN 1 AND 3 AND ([DeadlineOffsetMinutes] IS NULL OR [DeadlineOffsetMinutes] BETWEEN 0 AND 525600)");
                    table.CheckConstraint("CK_WorkRecurringSchedule_Dates", "[EndsAtLocal] IS NULL OR [EndsAtLocal]>=[StartsAtLocal]");
                    table.CheckConstraint("CK_WorkRecurringSchedule_Rule", "[Frequency] BETWEEN 1 AND 5 AND [Interval] BETWEEN 1 AND 366 AND [Weekdays] BETWEEN 0 AND 127 AND ([Frequency]<>2 OR [Weekdays]>0) AND [CatchUp] BETWEEN 1 AND 3 AND [MissingDay] BETWEEN 1 AND 2 AND [GraceMinutes] BETWEEN 1 AND 1440");
                    table.ForeignKey(
                        name: "FK_WorkRecurringSchedules_AspNetUsers_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkRecurringSchedules_Employees_AssigneeEmployeeId",
                        column: x => x.AssigneeEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkRecurringSchedules_Employees_OwnerEmployeeId",
                        column: x => x.OwnerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkRecurringSchedules_Employees_ReviewerEmployeeId",
                        column: x => x.ReviewerEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkRecurringSchedules_WorkGroups_WorkGroupId",
                        column: x => x.WorkGroupId,
                        principalTable: "WorkGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkRecurringSchedules_WorkTaskTemplateVersions_TemplateVersionId",
                        column: x => x.TemplateVersionId,
                        principalTable: "WorkTaskTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkRecurringSchedules_WorkWorkspaces_DestinationWorkspaceId",
                        column: x => x.DestinationWorkspaceId,
                        principalTable: "WorkWorkspaces",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkTaskSpawns",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    RootTaskId = table.Column<int>(type: "int", nullable: false),
                    TemplateVersionId = table.Column<long>(type: "bigint", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskSpawns", x => x.RequestId);
                    table.ForeignKey(
                        name: "FK_WorkTaskSpawns_AspNetUsers_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskSpawns_WorkTaskTemplateVersions_TemplateVersionId",
                        column: x => x.TemplateVersionId,
                        principalTable: "WorkTaskTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskSpawns_WorkTasks_RootTaskId",
                        column: x => x.RootTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorkRecurringOccurrences",
                columns: table => new
                {
                    ScheduleId = table.Column<int>(type: "int", nullable: false),
                    ScheduledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FromIndex = table.Column<int>(type: "int", nullable: false),
                    ThroughIndex = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    RootTaskId = table.Column<int>(type: "int", nullable: true),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkRecurringOccurrences", x => new { x.ScheduleId, x.ScheduledAtUtc });
                    table.CheckConstraint("CK_WorkOccurrence_Index", "[FromIndex]>=0 AND [ThroughIndex]>=[FromIndex]");
                    table.CheckConstraint("CK_WorkOccurrence_Status", "([Status]=1 AND [RootTaskId] IS NOT NULL) OR ([Status]=2 AND [RootTaskId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_WorkRecurringOccurrences_WorkRecurringSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "WorkRecurringSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkRecurringOccurrences_WorkTasks_RootTaskId",
                        column: x => x.RootTaskId,
                        principalTable: "WorkTasks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringOccurrences_RootTaskId",
                table: "WorkRecurringOccurrences",
                column: "RootTaskId",
                unique: true,
                filter: "[RootTaskId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_AssigneeEmployeeId",
                table: "WorkRecurringSchedules",
                column: "AssigneeEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_DestinationWorkspaceId",
                table: "WorkRecurringSchedules",
                column: "DestinationWorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_IsPaused_IsArchived_NextRunAtUtc",
                table: "WorkRecurringSchedules",
                columns: new[] { "IsPaused", "IsArchived", "NextRunAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_OwnerEmployeeId",
                table: "WorkRecurringSchedules",
                column: "OwnerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_OwnerUserId_CreationKey",
                table: "WorkRecurringSchedules",
                columns: new[] { "OwnerUserId", "CreationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_ReviewerEmployeeId",
                table: "WorkRecurringSchedules",
                column: "ReviewerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_TemplateVersionId",
                table: "WorkRecurringSchedules",
                column: "TemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringSchedules_WorkGroupId",
                table: "WorkRecurringSchedules",
                column: "WorkGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskSpawns_CreatedByUserId",
                table: "WorkTaskSpawns",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskSpawns_RootTaskId",
                table: "WorkTaskSpawns",
                column: "RootTaskId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskSpawns_TemplateVersionId",
                table: "WorkTaskSpawns",
                column: "TemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskTemplates_OwnerEmployeeId",
                table: "WorkTaskTemplates",
                column: "OwnerEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskTemplates_OwnerUserId_CreationKey",
                table: "WorkTaskTemplates",
                columns: new[] { "OwnerUserId", "CreationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskTemplates_SourceTaskId",
                table: "WorkTaskTemplates",
                column: "SourceTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskTemplates_WorkspaceId",
                table: "WorkTaskTemplates",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskTemplateVersions_CreatedByEmployeeId",
                table: "WorkTaskTemplateVersions",
                column: "CreatedByEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskTemplateVersions_TemplateId_Version",
                table: "WorkTaskTemplateVersions",
                columns: new[] { "TemplateId", "Version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkRecurringOccurrences");

            migrationBuilder.DropTable(
                name: "WorkTaskSpawns");

            migrationBuilder.DropTable(
                name: "WorkRecurringSchedules");

            migrationBuilder.DropTable(
                name: "WorkTaskTemplateVersions");

            migrationBuilder.DropTable(
                name: "WorkTaskTemplates");
        }
    }
}
