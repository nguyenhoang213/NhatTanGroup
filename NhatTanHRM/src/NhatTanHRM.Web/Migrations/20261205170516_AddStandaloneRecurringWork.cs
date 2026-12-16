using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddStandaloneRecurringWork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkRecurringSchedule_Rule",
                table: "WorkRecurringSchedules");

            migrationBuilder.AddColumn<DateTime>(
                name: "AssignmentNoticeDueAtUtc",
                table: "WorkTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecurringPeriodUtc",
                table: "WorkTasks",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RecurringScheduleId",
                table: "WorkTasks",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<long>(
                name: "TemplateVersionId",
                table: "WorkRecurringSchedules",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<string>(
                name: "BlueprintJson",
                table: "WorkRecurringSchedules",
                type: "nvarchar(max)",
                maxLength: 1048576,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "CreationMode",
                table: "WorkRecurringSchedules",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddColumn<bool>(
                name: "IncludeChildren",
                table: "WorkRecurringSchedules",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxOccurrences",
                table: "WorkRecurringSchedules",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonthDay",
                table: "WorkRecurringSchedules",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "SkipIfPreviousIncomplete",
                table: "WorkRecurringSchedules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UseMonthEnd",
                table: "WorkRecurringSchedules",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "DocumentIdsJson",
                table: "WorkRecurringOccurrences",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkRecurringTemplateFiles",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ScheduleId = table.Column<int>(type: "int", nullable: false),
                    OriginalName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoredName = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    UploadedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkRecurringTemplateFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WorkRecurringTemplateFiles_WorkRecurringSchedules_ScheduleId",
                        column: x => x.ScheduleId,
                        principalTable: "WorkRecurringSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_AssignmentNoticeDueAtUtc",
                table: "WorkTasks",
                column: "AssignmentNoticeDueAtUtc",
                filter: "[AssignmentNoticeDueAtUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WorkTasks_RecurringScheduleId_RecurringPeriodUtc",
                table: "WorkTasks",
                columns: new[] { "RecurringScheduleId", "RecurringPeriodUtc" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkRecurringSchedule_Definition",
                table: "WorkRecurringSchedules",
                sql: "([TemplateVersionId] IS NOT NULL OR [BlueprintJson] IS NOT NULL) AND [CreationMode] IN (1,2) AND ([MaxOccurrences] IS NULL OR [MaxOccurrences] BETWEEN 1 AND 10000)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkRecurringSchedule_Rule",
                table: "WorkRecurringSchedules",
                sql: "[Frequency] BETWEEN 1 AND 6 AND [Interval] BETWEEN 1 AND 366 AND [Weekdays] BETWEEN 0 AND 127 AND ([Frequency]<>2 OR [Weekdays]>0) AND [CatchUp] BETWEEN 1 AND 3 AND [MissingDay] BETWEEN 1 AND 2 AND [GraceMinutes] BETWEEN 1 AND 1440");

            migrationBuilder.CreateIndex(
                name: "IX_WorkRecurringTemplateFiles_ScheduleId_IsArchived",
                table: "WorkRecurringTemplateFiles",
                columns: new[] { "ScheduleId", "IsArchived" });

            migrationBuilder.AddForeignKey(
                name: "FK_WorkTasks_WorkRecurringSchedules_RecurringScheduleId",
                table: "WorkTasks",
                column: "RecurringScheduleId",
                principalTable: "WorkRecurringSchedules",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkTasks_WorkRecurringSchedules_RecurringScheduleId",
                table: "WorkTasks");

            migrationBuilder.DropTable(
                name: "WorkRecurringTemplateFiles");

            migrationBuilder.DropIndex(
                name: "IX_WorkTasks_AssignmentNoticeDueAtUtc",
                table: "WorkTasks");

            migrationBuilder.DropIndex(
                name: "IX_WorkTasks_RecurringScheduleId_RecurringPeriodUtc",
                table: "WorkTasks");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkRecurringSchedule_Definition",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkRecurringSchedule_Rule",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "AssignmentNoticeDueAtUtc",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "RecurringPeriodUtc",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "RecurringScheduleId",
                table: "WorkTasks");

            migrationBuilder.DropColumn(
                name: "BlueprintJson",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "CreationMode",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "IncludeChildren",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "MaxOccurrences",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "MonthDay",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "SkipIfPreviousIncomplete",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "UseMonthEnd",
                table: "WorkRecurringSchedules");

            migrationBuilder.DropColumn(
                name: "DocumentIdsJson",
                table: "WorkRecurringOccurrences");

            migrationBuilder.AlterColumn<long>(
                name: "TemplateVersionId",
                table: "WorkRecurringSchedules",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkRecurringSchedule_Rule",
                table: "WorkRecurringSchedules",
                sql: "[Frequency] BETWEEN 1 AND 5 AND [Interval] BETWEEN 1 AND 366 AND [Weekdays] BETWEEN 0 AND 127 AND ([Frequency]<>2 OR [Weekdays]>0) AND [CatchUp] BETWEEN 1 AND 3 AND [MissingDay] BETWEEN 1 AND 2 AND [GraceMinutes] BETWEEN 1 AND 1440");
        }
    }
}
