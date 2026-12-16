using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class PreserveSaleDraftRanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SaleDraft",
                table: "Documents",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SaleDraft",
                table: "Documents");
        }
    }
}
