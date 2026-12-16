using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class CompleteOvertimeWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ActualBreakMinutes",
                table: "WorkRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActualBreakStart",
                table: "WorkRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedEnd",
                table: "WorkRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedStart",
                table: "WorkRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OvertimePayrollSnapshot",
                table: "WorkRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequestedBreakMinutes",
                table: "WorkRequests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RequestedBreakStart",
                table: "WorkRequests",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WorkContent",
                table: "WorkRequests",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CompanyHolidays",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompanyHolidays", x => x.Id);
                    table.CheckConstraint("CK_CompanyHolidays_Dates", "[EndsOn] >= [StartsOn]");
                });

            migrationBuilder.CreateTable(
                name: "OvertimeRateVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    RegularDay = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: false),
                    RestDay = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: false),
                    HolidayDay = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: false),
                    RegularNight = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: false),
                    RegularNightAfterDay = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: false),
                    RestNight = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: false),
                    HolidayNight = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: false),
                    ConfirmedForPayroll = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OvertimeRateVersions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompanyHolidays_IsActive_StartsOn_EndsOn",
                table: "CompanyHolidays",
                columns: new[] { "IsActive", "StartsOn", "EndsOn" });

            migrationBuilder.CreateIndex(
                name: "IX_OvertimeRateVersions_EffectiveFrom_Id",
                table: "OvertimeRateVersions",
                columns: new[] { "EffectiveFrom", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompanyHolidays");

            migrationBuilder.DropTable(
                name: "OvertimeRateVersions");

            migrationBuilder.DropColumn(
                name: "ActualBreakMinutes",
                table: "WorkRequests");

            migrationBuilder.DropColumn(
                name: "ActualBreakStart",
                table: "WorkRequests");

            migrationBuilder.DropColumn(
                name: "ApprovedEnd",
                table: "WorkRequests");

            migrationBuilder.DropColumn(
                name: "ApprovedStart",
                table: "WorkRequests");

            migrationBuilder.DropColumn(
                name: "OvertimePayrollSnapshot",
                table: "WorkRequests");

            migrationBuilder.DropColumn(
                name: "RequestedBreakMinutes",
                table: "WorkRequests");

            migrationBuilder.DropColumn(
                name: "RequestedBreakStart",
                table: "WorkRequests");

            migrationBuilder.DropColumn(
                name: "WorkContent",
                table: "WorkRequests");
        }
    }
}
