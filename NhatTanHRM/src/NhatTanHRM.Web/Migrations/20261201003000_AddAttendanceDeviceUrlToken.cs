using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201003000_AddAttendanceDeviceUrlToken")]
public sealed class AddAttendanceDeviceUrlToken : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("IntakeTokenHash", "AttendanceDevices", type: "nvarchar(64)",
            maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>("IntakeTokenCreatedAt", "AttendanceDevices",
            type: "datetimeoffset", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("IntakeTokenHash", "AttendanceDevices");
        migrationBuilder.DropColumn("IntakeTokenCreatedAt", "AttendanceDevices");
    }
}
