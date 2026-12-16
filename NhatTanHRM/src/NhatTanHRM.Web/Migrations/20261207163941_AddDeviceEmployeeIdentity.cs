using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceEmployeeIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Message",
                table: "BiometricDeviceSyncs",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "AttendanceDeviceEmployeeMappings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    DeviceEmployeeCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    NumericId = table.Column<int>(type: "int", nullable: false),
                    IdentityName = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    AcceptedLegacyName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FromLegacyMapping = table.Column<bool>(type: "bit", nullable: false),
                    State = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    EffectiveFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReservedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceDeviceEmployeeMappings", x => x.Id);
                    table.CheckConstraint("CK_DeviceEmployeeMapping_NumericId", "[NumericId] > 0 AND TRY_CONVERT(int,[DeviceEmployeeCode]) IS NOT NULL AND TRY_CONVERT(int,[DeviceEmployeeCode]) = [NumericId] AND [DeviceEmployeeCode] COLLATE Latin1_General_100_BIN2 NOT LIKE '%[^0-9]%' AND LEN([DeviceEmployeeCode]) > 0");
                    table.ForeignKey(
                        name: "FK_AttendanceDeviceEmployeeMappings_AttendanceDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "AttendanceDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceDeviceEmployeeMappings_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceDeviceEmployeeMappings_DeviceId_EmployeeId",
                table: "AttendanceDeviceEmployeeMappings",
                columns: new[] { "DeviceId", "EmployeeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceDeviceEmployeeMappings_DeviceId_NumericId",
                table: "AttendanceDeviceEmployeeMappings",
                columns: new[] { "DeviceId", "NumericId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceDeviceEmployeeMappings_EmployeeId",
                table: "AttendanceDeviceEmployeeMappings",
                column: "EmployeeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceDeviceEmployeeMappings");

            migrationBuilder.DropColumn(
                name: "Message",
                table: "BiometricDeviceSyncs");
        }
    }
}
