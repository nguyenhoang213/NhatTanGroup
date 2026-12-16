using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201004000_AddAttendanceIsupState")]
public sealed class AddAttendanceIsupState : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("IsupDeviceId", "AttendanceDevices", type: "nvarchar(256)", maxLength: 256, nullable: true);
        migrationBuilder.AddColumn<string>("FirmwareVersion", "AttendanceDevices", type: "nvarchar(80)", maxLength: 80, nullable: true);
        migrationBuilder.AddColumn<bool>("IsupOnline", "AttendanceDevices", type: "bit", nullable: false, defaultValue: false);
        migrationBuilder.AddColumn<DateTimeOffset>("IsupOnlineAt", "AttendanceDevices", type: "datetimeoffset", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>("IsupOfflineAt", "AttendanceDevices", type: "datetimeoffset", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>("IsupLastSeenAt", "AttendanceDevices", type: "datetimeoffset", nullable: true);
        migrationBuilder.CreateIndex("IX_AttendanceDevices_IsupDeviceId", "AttendanceDevices", "IsupDeviceId",
            unique: true, filter: "[IsupDeviceId] IS NOT NULL");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_AttendanceDevices_IsupDeviceId", "AttendanceDevices");
        migrationBuilder.DropColumn("IsupDeviceId", "AttendanceDevices");
        migrationBuilder.DropColumn("FirmwareVersion", "AttendanceDevices");
        migrationBuilder.DropColumn("IsupOnline", "AttendanceDevices");
        migrationBuilder.DropColumn("IsupOnlineAt", "AttendanceDevices");
        migrationBuilder.DropColumn("IsupOfflineAt", "AttendanceDevices");
        migrationBuilder.DropColumn("IsupLastSeenAt", "AttendanceDevices");
    }
}
