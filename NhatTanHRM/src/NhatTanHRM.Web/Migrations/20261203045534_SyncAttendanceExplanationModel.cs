using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class SyncAttendanceExplanationModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceExplanations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    WorkRequestId = table.Column<int>(type: "int", nullable: false),
                    WorkScheduleId = table.Column<long>(type: "bigint", nullable: false),
                    PeriodIndex = table.Column<int>(type: "int", nullable: false),
                    WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    ExpectedStart = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpectedEnd = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OriginalCheckIn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    OriginalCheckOut = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RequestedCheckIn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RequestedCheckOut = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedCheckIn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ApprovedCheckOut = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ExcuseLateArrival = table.Column<bool>(type: "bit", nullable: false),
                    ExcuseEarlyDeparture = table.Column<bool>(type: "bit", nullable: false),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceExplanations", x => x.Id);
                    table.CheckConstraint("CK_AttendanceExplanations_ApprovedInterval", "[ApprovedCheckIn] IS NULL OR [ApprovedCheckOut] IS NULL OR [ApprovedCheckOut] > [ApprovedCheckIn]");
                    table.CheckConstraint("CK_AttendanceExplanations_ExpectedInterval", "[ExpectedEnd] > [ExpectedStart]");
                    table.CheckConstraint("CK_AttendanceExplanations_PeriodIndex", "[PeriodIndex] >= 0");
                    table.CheckConstraint("CK_AttendanceExplanations_RequestedInterval", "[RequestedCheckIn] IS NULL OR [RequestedCheckOut] IS NULL OR [RequestedCheckOut] > [RequestedCheckIn]");
                    table.ForeignKey(
                        name: "FK_AttendanceExplanations_WorkRequests_WorkRequestId",
                        column: x => x.WorkRequestId,
                        principalTable: "WorkRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceExplanations_WorkSchedules_WorkScheduleId",
                        column: x => x.WorkScheduleId,
                        principalTable: "WorkSchedules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExplanations_WorkDate",
                table: "AttendanceExplanations",
                column: "WorkDate");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExplanations_WorkRequestId",
                table: "AttendanceExplanations",
                column: "WorkRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExplanations_WorkScheduleId_PeriodIndex",
                table: "AttendanceExplanations",
                columns: new[] { "WorkScheduleId", "PeriodIndex" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceExplanations");
        }
    }
}
