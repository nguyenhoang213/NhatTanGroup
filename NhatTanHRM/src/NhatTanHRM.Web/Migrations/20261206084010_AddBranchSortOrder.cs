using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddBranchSortOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "Branches",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Keep the existing Branch page order while assigning editable persistent numbers.
            migrationBuilder.Sql("""
                WITH ordered AS (
                    SELECT BranchId, ROW_NUMBER() OVER (ORDER BY BranchCode, BranchId) AS DisplayNumber
                    FROM Branches
                )
                UPDATE b SET SortOrder=CONVERT(int,o.DisplayNumber)
                FROM Branches b JOIN ordered o ON o.BranchId=b.BranchId;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "Branches");
        }
    }
}
