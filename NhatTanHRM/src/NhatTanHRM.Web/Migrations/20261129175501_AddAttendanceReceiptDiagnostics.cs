using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceReceiptDiagnostics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ErrorReason",
                table: "AttendanceEvents",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ErrorReason",
                table: "AttendanceEvents");
        }
    }
}
