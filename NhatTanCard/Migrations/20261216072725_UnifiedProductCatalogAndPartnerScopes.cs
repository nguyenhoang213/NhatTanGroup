using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class UnifiedProductCatalogAndPartnerScopes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Active",
                table: "Products",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "Products",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ScopeCompanyId",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CardScope",
                table: "Partners",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<bool>(
                name: "CostKnown",
                table: "ElectronicTrades",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CatalogKey",
                table: "ElectronicProducts",
                type: "uniqueidentifier",
                nullable: false,
                defaultValueSql: "NEWID()");

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "ElectronicProducts",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "ElectronicProducts",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ScopeCompanyId",
                table: "ElectronicProducts",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TrackStock",
                table: "ElectronicProducts",
                type: "bit",
                nullable: false,
                defaultValue: true);

            // Retain the original company restriction of every existing electronic record.
            migrationBuilder.Sql("EXEC(N'UPDATE [ElectronicProducts] SET [ScopeCompanyId] = [CompanyId];');");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ScopeCompanyId",
                table: "Products",
                column: "ScopeCompanyId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicProducts_CompanyId_CatalogKey",
                table: "ElectronicProducts",
                columns: new[] { "CompanyId", "CatalogKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicProducts_CompanyId_Code",
                table: "ElectronicProducts",
                columns: new[] { "CompanyId", "Code" },
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicProducts_ScopeCompanyId",
                table: "ElectronicProducts",
                column: "ScopeCompanyId");

            migrationBuilder.AddForeignKey(
                name: "FK_ElectronicProducts_Companies_ScopeCompanyId",
                table: "ElectronicProducts",
                column: "ScopeCompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Companies_ScopeCompanyId",
                table: "Products",
                column: "ScopeCompanyId",
                principalTable: "Companies",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [Partners] WHERE [CardScope] <> 3)
                    OR EXISTS (SELECT 1 FROM [Products] WHERE [Name] IS NOT NULL OR [ScopeCompanyId] IS NOT NULL OR [Active] = 0)
                    OR EXISTS (SELECT 1 FROM [ElectronicProducts] WHERE [Code] IS NOT NULL OR [Name] IS NOT NULL OR [TrackStock] = 0 OR [ScopeCompanyId] IS NULL)
                    OR EXISTS (SELECT 1 FROM [ElectronicTrades] WHERE [CostKnown] = 0)
                    THROW 51020, N'Review and preserve catalog scope and cost metadata before downgrade.', 1;
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_ElectronicProducts_Companies_ScopeCompanyId",
                table: "ElectronicProducts");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Companies_ScopeCompanyId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_ScopeCompanyId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicProducts_CompanyId_CatalogKey",
                table: "ElectronicProducts");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicProducts_CompanyId_Code",
                table: "ElectronicProducts");

            migrationBuilder.DropIndex(
                name: "IX_ElectronicProducts_ScopeCompanyId",
                table: "ElectronicProducts");

            migrationBuilder.DropColumn(
                name: "Active",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ScopeCompanyId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CardScope",
                table: "Partners");

            migrationBuilder.DropColumn(
                name: "CostKnown",
                table: "ElectronicTrades");

            migrationBuilder.DropColumn(
                name: "CatalogKey",
                table: "ElectronicProducts");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "ElectronicProducts");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "ElectronicProducts");

            migrationBuilder.DropColumn(
                name: "ScopeCompanyId",
                table: "ElectronicProducts");

            migrationBuilder.DropColumn(
                name: "TrackStock",
                table: "ElectronicProducts");
        }
    }
}
