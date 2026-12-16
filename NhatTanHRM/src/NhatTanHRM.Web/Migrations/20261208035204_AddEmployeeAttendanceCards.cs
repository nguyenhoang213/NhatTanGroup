using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeAttendanceCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "CardId",
                table: "BiometricOperations",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EmployeeAttendanceCards",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    DeletionRequested = table.Column<bool>(type: "bit", nullable: false),
                    RegisteredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RegisteredBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeAttendanceCards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeAttendanceCards_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceCardDeviceSyncs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CardId = table.Column<long>(type: "bigint", nullable: false),
                    DeviceId = table.Column<int>(type: "int", nullable: false),
                    DeviceEmployeeCode = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceCardDeviceSyncs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceCardDeviceSyncs_AttendanceDevices_DeviceId",
                        column: x => x.DeviceId,
                        principalTable: "AttendanceDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceCardDeviceSyncs_EmployeeAttendanceCards_CardId",
                        column: x => x.CardId,
                        principalTable: "EmployeeAttendanceCards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BiometricOperations_CardId",
                table: "BiometricOperations",
                column: "CardId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCardDeviceSyncs_CardId_DeviceId",
                table: "AttendanceCardDeviceSyncs",
                columns: new[] { "CardId", "DeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCardDeviceSyncs_DeviceId",
                table: "AttendanceCardDeviceSyncs",
                column: "DeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeAttendanceCards_EmployeeId_Number",
                table: "EmployeeAttendanceCards",
                columns: new[] { "EmployeeId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeAttendanceCards_Number",
                table: "EmployeeAttendanceCards",
                column: "Number",
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_BiometricOperations_EmployeeAttendanceCards_CardId",
                table: "BiometricOperations",
                column: "CardId",
                principalTable: "EmployeeAttendanceCards",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BiometricOperations_EmployeeAttendanceCards_CardId",
                table: "BiometricOperations");

            migrationBuilder.DropTable(
                name: "AttendanceCardDeviceSyncs");

            migrationBuilder.DropTable(
                name: "EmployeeAttendanceCards");

            migrationBuilder.DropIndex(
                name: "IX_BiometricOperations_CardId",
                table: "BiometricOperations");

            migrationBuilder.DropColumn(
                name: "CardId",
                table: "BiometricOperations");
        }
    }
}
