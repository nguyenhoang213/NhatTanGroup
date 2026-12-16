using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class OptimizeAttendanceReadIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_AttendanceEvents_EmployeeId_Kind_OccurredAt",
                table: "AttendanceEvents",
                columns: new[] { "EmployeeId", "Kind", "OccurredAt" },
                filter: "[EmployeeId] IS NOT NULL AND [OccurredAt] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "Status", "BranchId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AttendanceEvents_EmployeeId_Kind_OccurredAt",
                table: "AttendanceEvents");

        }
    }
}
