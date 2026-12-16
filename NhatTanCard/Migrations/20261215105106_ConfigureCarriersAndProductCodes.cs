using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class ConfigureCarriersAndProductCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Products",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Active",
                table: "Carriers",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "Carriers",
                type: "int",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.UpdateData(
                table: "Carriers",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "Active", "SortOrder" },
                values: new object[] { true, 100 });

            migrationBuilder.UpdateData(
                table: "Carriers",
                keyColumn: "Id",
                keyValue: 2,
                columns: new[] { "Active", "SortOrder" },
                values: new object[] { true, 100 });

            migrationBuilder.UpdateData(
                table: "Carriers",
                keyColumn: "Id",
                keyValue: 3,
                columns: new[] { "Active", "SortOrder" },
                values: new object[] { true, 100 });

            migrationBuilder.UpdateData(
                table: "Carriers",
                keyColumn: "Id",
                keyValue: 4,
                columns: new[] { "Active", "SortOrder" },
                values: new object[] { true, 100 });

            migrationBuilder.Sql("""
                UPDATE [Products]
                SET [Code] = CONCAT(
                    CASE [CarrierId]
                        WHEN 1 THEN 'VT'
                        WHEN 2 THEN 'VN'
                        WHEN 3 THEN 'MB'
                        WHEN 4 THEN 'VNM'
                        ELSE CONCAT('N', [CarrierId], '-')
                    END,
                    CASE WHEN [Face] % 1000 = 0 THEN CONVERT(varchar(12), [Face] / 1000)
                         ELSE CONCAT([Face], 'D') END)
                WHERE [Code] IS NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Code",
                table: "Products",
                column: "Code",
                unique: true,
                filter: "[Code] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_Code",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Active",
                table: "Carriers");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "Carriers");
        }
    }
}
