using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261201006000_AddAttendanceIsupEncryptedKey")]
public sealed class AddAttendanceIsupEncryptedKey : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("IsupKeyCiphertext", "AttendanceDevices", type: "nvarchar(2000)",
            maxLength: 2000, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("IsupKeyCiphertext", "AttendanceDevices");
    }
}
