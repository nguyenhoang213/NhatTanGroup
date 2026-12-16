using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceExplanationAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceExplanationAttachments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AttendanceExplanationId = table.Column<long>(type: "bigint", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    StoragePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    UploadedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceExplanationAttachments", x => x.Id);
                    table.CheckConstraint("CK_AttendanceExplanationAttachments_FileSize", "[FileSize] > 0 AND [FileSize] <= 5242880");
                    table.ForeignKey(
                        name: "FK_AttendanceExplanationAttachments_AttendanceExplanations_AttendanceExplanationId",
                        column: x => x.AttendanceExplanationId,
                        principalTable: "AttendanceExplanations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExplanationAttachments_AttendanceExplanationId",
                table: "AttendanceExplanationAttachments",
                column: "AttendanceExplanationId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceExplanationAttachments_StoragePath",
                table: "AttendanceExplanationAttachments",
                column: "StoragePath",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceExplanationAttachments");
        }
    }
}
