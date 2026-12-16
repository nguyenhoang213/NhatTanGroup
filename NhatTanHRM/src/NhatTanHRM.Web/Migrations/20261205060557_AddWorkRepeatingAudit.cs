using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkRepeatingAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PolicyJson",
                table: "WorkRecurringOccurrences",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TemplateVersionId",
                table: "WorkRecurringOccurrences",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkTaskRepeatAudits",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TemplateId = table.Column<int>(type: "int", nullable: true),
                    ScheduleId = table.Column<int>(type: "int", nullable: true),
                    BeforeTemplateVersionId = table.Column<long>(type: "bigint", nullable: true),
                    AfterTemplateVersionId = table.Column<long>(type: "bigint", nullable: true),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ActorEmployeeId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    IsBackground = table.Column<bool>(type: "bit", nullable: false),
                    BeforeJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AfterJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkTaskRepeatAudits", x => x.Id);
                    table.CheckConstraint("CK_WorkRepeatAudit_Target", "([TemplateId] IS NOT NULL AND [ScheduleId] IS NULL) OR ([TemplateId] IS NULL AND [ScheduleId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_WorkTaskRepeatAudits_AspNetUsers_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskRepeatAudits_Employees_ActorEmployeeId",
                        column: x => x.ActorEmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskRepeatAudits_WorkRecurringSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "WorkRecurringSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskRepeatAudits_WorkTaskTemplateVersions_AfterTemplateVersionId",
                        column: x => x.AfterTemplateVersionId,
                        principalTable: "WorkTaskTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskRepeatAudits_WorkTaskTemplateVersions_BeforeTemplateVersionId",
                        column: x => x.BeforeTemplateVersionId,
                        principalTable: "WorkTaskTemplateVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorkTaskRepeatAudits_WorkTaskTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "WorkTaskTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringOccurrences_TemplateVersionId",
                table: "WorkRecurringOccurrences",
                column: "TemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskRepeatAudits_ActorEmployeeId",
                table: "WorkTaskRepeatAudits",
                column: "ActorEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskRepeatAudits_ActorUserId",
                table: "WorkTaskRepeatAudits",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskRepeatAudits_AfterTemplateVersionId",
                table: "WorkTaskRepeatAudits",
                column: "AfterTemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskRepeatAudits_BeforeTemplateVersionId",
                table: "WorkTaskRepeatAudits",
                column: "BeforeTemplateVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskRepeatAudits_ScheduleId_CreatedAtUtc",
                table: "WorkTaskRepeatAudits",
                columns: new[] { "ScheduleId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTaskRepeatAudits_TemplateId_CreatedAtUtc",
                table: "WorkTaskRepeatAudits",
                columns: new[] { "TemplateId", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_WorkRecurringOccurrences_WorkTaskTemplateVersions_TemplateVersionId",
                table: "WorkRecurringOccurrences",
                column: "TemplateVersionId",
                principalTable: "WorkTaskTemplateVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkRecurringOccurrences_WorkTaskTemplateVersions_TemplateVersionId",
                table: "WorkRecurringOccurrences");

            migrationBuilder.DropTable(
                name: "WorkTaskRepeatAudits");

            migrationBuilder.DropIndex(
                name: "IX_WorkRecurringOccurrences_TemplateVersionId",
                table: "WorkRecurringOccurrences");

            migrationBuilder.DropColumn(
                name: "PolicyJson",
                table: "WorkRecurringOccurrences");

            migrationBuilder.DropColumn(
                name: "TemplateVersionId",
                table: "WorkRecurringOccurrences");
        }
    }
}
