using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class AllowIncompleteElectronicDrafts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "PartnerId",
                table: "ElectronicDocuments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "DraftRows",
                table: "ElectronicDocuments",
                type: "nvarchar(max)",
                maxLength: 150000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM ElectronicDocuments WHERE PartnerId IS NULL OR DraftRows IS NOT NULL) THROW 51000, 'Incomplete draft data must be preserved before downgrade.', 1;");
            migrationBuilder.DropColumn(
                name: "DraftRows",
                table: "ElectronicDocuments");

            migrationBuilder.AlterColumn<int>(
                name: "PartnerId",
                table: "ElectronicDocuments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
