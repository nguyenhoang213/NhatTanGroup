using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201005000_RemoveAttendanceHttpPushStorage")]
public sealed class RemoveAttendanceHttpPushStorage : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("AttendanceConnectionLogs");
        migrationBuilder.DropColumn("IntakeTokenHash", "AttendanceDevices");
        migrationBuilder.DropColumn("IntakeTokenCreatedAt", "AttendanceDevices");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("IntakeTokenHash", "AttendanceDevices", type: "nvarchar(64)",
            maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>("IntakeTokenCreatedAt", "AttendanceDevices",
            type: "datetimeoffset", nullable: true);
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
    }
}
