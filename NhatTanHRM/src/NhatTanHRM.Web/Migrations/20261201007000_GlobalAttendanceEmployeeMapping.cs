using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201007000_GlobalAttendanceEmployeeMapping")]
public sealed class GlobalAttendanceEmployeeMapping : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [AttendanceDeviceMappings]) THROW 50001, 'Existing device mappings require an explicit merge before switching to global IDs.', 1;");
        migrationBuilder.DropTable("AttendanceDeviceMappings");
        migrationBuilder.CreateTable("AttendanceEmployeeMappings", columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
            EmployeeId = table.Column<int>(type: "int", nullable: false),
            DeviceEmployeeCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false,
                collation: "Latin1_General_100_BIN2"),
            EffectiveFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            EffectiveTo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_AttendanceEmployeeMappings", row => row.Id);
            table.CheckConstraint("CK_AttendanceEmployeeMapping_Period", "[EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom]");
            table.ForeignKey("FK_AttendanceEmployeeMappings_Employees_EmployeeId", row => row.EmployeeId,
                "Employees", "EmployeeID", onDelete: ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_AttendanceEmployeeMappings_EmployeeId", "AttendanceEmployeeMappings", "EmployeeId");
        migrationBuilder.CreateIndex("IX_AttendanceEmployeeMappings_DeviceEmployeeCode_EffectiveFrom",
            "AttendanceEmployeeMappings", new[] { "DeviceEmployeeCode", "EffectiveFrom" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [AttendanceEmployeeMappings]) THROW 50002, 'Global mappings must be exported before reverting to device mappings.', 1;");
        migrationBuilder.DropTable("AttendanceEmployeeMappings");
        migrationBuilder.CreateTable("AttendanceDeviceMappings", columns: table => new
        {
            Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
            DeviceId = table.Column<int>(type: "int", nullable: false),
            EmployeeId = table.Column<int>(type: "int", nullable: false),
            DeviceEmployeeCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false,
                collation: "Latin1_General_100_BIN2"),
            EffectiveFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
            EffectiveTo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
            IsActive = table.Column<bool>(type: "bit", nullable: false),
            Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
        }, constraints: table =>
        {
            table.PrimaryKey("PK_AttendanceDeviceMappings", row => row.Id);
            table.CheckConstraint("CK_AttendanceDeviceMapping_Period", "[EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom]");
            table.ForeignKey("FK_AttendanceDeviceMappings_AttendanceDevices_DeviceId", row => row.DeviceId,
                "AttendanceDevices", "Id", onDelete: ReferentialAction.Restrict);
            table.ForeignKey("FK_AttendanceDeviceMappings_Employees_EmployeeId", row => row.EmployeeId,
                "Employees", "EmployeeID", onDelete: ReferentialAction.Restrict);
        });
        migrationBuilder.CreateIndex("IX_AttendanceDeviceMappings_EmployeeId", "AttendanceDeviceMappings", "EmployeeId");
        migrationBuilder.CreateIndex("IX_AttendanceDeviceMappings_DeviceId_DeviceEmployeeCode_EffectiveFrom",
            "AttendanceDeviceMappings", new[] { "DeviceId", "DeviceEmployeeCode", "EffectiveFrom" });
    }
}
