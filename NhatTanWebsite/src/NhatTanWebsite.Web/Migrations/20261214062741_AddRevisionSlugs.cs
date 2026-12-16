using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanWebsite.Migrations
{
    /// <inheritdoc />
    public partial class AddRevisionSlugs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Revisions",
                type: "nvarchar(180)",
                maxLength: 180,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Revisions");
        }
    }
}
