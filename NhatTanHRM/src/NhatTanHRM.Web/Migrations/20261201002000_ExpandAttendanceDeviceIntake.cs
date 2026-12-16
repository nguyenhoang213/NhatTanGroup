using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201002000_ExpandAttendanceDeviceIntake")]
public sealed class ExpandAttendanceDeviceIntake : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<int>("BranchId", "AttendanceDevices", type: "int", nullable: true,
            oldClrType: typeof(int), oldType: "int");
        migrationBuilder.AddColumn<bool>("IsRegistered", "AttendanceDevices", type: "bit", nullable: false,
            defaultValue: true);
        migrationBuilder.AddColumn<DateTimeOffset>("LastHeartbeatAt", "AttendanceDevices", type: "datetimeoffset",
            nullable: true);
        migrationBuilder.AddColumn<int>("ObservedIntervalSeconds", "AttendanceDevices", type: "int", nullable: true);
        migrationBuilder.AddColumn<string>("RawPayload", "AttendanceEvents", type: "nvarchar(max)", nullable: true);
        migrationBuilder.CreateTable("AttendanceConnectionLogs", columns: table => new
        {
            Id = table.Column<long>(type: "bigint", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
            DeviceId = table.Column<int>(type: "int", nullable: true),
            DeviceCode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
            SourceIp = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: true),
            ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
            ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            Authenticated = table.Column<bool>(type: "bit", nullable: false),
            Accepted = table.Column<bool>(type: "bit", nullable: false),
            Result = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
            RawPayload = table.Column<string>(type: "nvarchar(max)", nullable: true)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_AttendanceConnectionLogs", row => row.Id);
            table.ForeignKey("FK_AttendanceConnectionLogs_AttendanceDevices_DeviceId", row => row.DeviceId,
                "AttendanceDevices", "Id", onDelete: ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_AttendanceConnectionLogs_DeviceId_ReceivedAt", "AttendanceConnectionLogs",
            new[] { "DeviceId", "ReceivedAt" });
        migrationBuilder.CreateIndex("IX_AttendanceConnectionLogs_ReceivedAt", "AttendanceConnectionLogs", "ReceivedAt");
        migrationBuilder.CreateIndex("IX_AttendanceDevices_MacAddress", "AttendanceDevices", "MacAddress");
        migrationBuilder.CreateIndex("IX_AttendanceDevices_SerialNumber", "AttendanceDevices", "SerialNumber");
        migrationBuilder.Sql("UPDATE AttendanceDevices SET MacAddress = UPPER(REPLACE(REPLACE(REPLACE(MacAddress, ':', ''), '-', ''), '.', '')) WHERE MacAddress IS NOT NULL AND LEN(REPLACE(REPLACE(REPLACE(MacAddress, ':', ''), '-', ''), '.', '')) = 12;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("AttendanceConnectionLogs");
        migrationBuilder.DropIndex("IX_AttendanceDevices_MacAddress", "AttendanceDevices");
        migrationBuilder.DropIndex("IX_AttendanceDevices_SerialNumber", "AttendanceDevices");
        migrationBuilder.DropColumn("IsRegistered", "AttendanceDevices");
        migrationBuilder.DropColumn("LastHeartbeatAt", "AttendanceDevices");
        migrationBuilder.DropColumn("ObservedIntervalSeconds", "AttendanceDevices");
        migrationBuilder.DropColumn("RawPayload", "AttendanceEvents");
        migrationBuilder.AlterColumn<int>("BranchId", "AttendanceDevices", type: "int", nullable: false,
            defaultValue: 0, oldClrType: typeof(int), oldType: "int", oldNullable: true);
    }
}
