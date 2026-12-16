using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanWebsite.Migrations
{
    /// <inheritdoc />
    public partial class AddDraftSlugConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublishedAt",
                table: "Contents",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Contents_Module_Language_DraftSlug",
                table: "Contents",
                columns: new[] { "Module", "Language", "DraftSlug" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Contents_Module_Language_DraftSlug",
                table: "Contents");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "Contents");
        }
    }
}
