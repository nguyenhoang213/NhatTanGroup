using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class AddElectronicCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ElectronicPartners",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicPartners", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicPartners_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicProducts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Carrier = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Face = table.Column<int>(type: "int", nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicProducts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicProducts_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicFunds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PartnerId = table.Column<int>(type: "int", nullable: false),
                    Outgoing = table.Column<bool>(type: "bit", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Voided = table.Column<bool>(type: "bit", nullable: false),
                    VoidReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VoidedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VoidedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicFunds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicFunds_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicFunds_ElectronicPartners_PartnerId",
                        column: x => x.PartnerId,
                        principalTable: "ElectronicPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicRates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    PartnerId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    Outgoing = table.Column<bool>(type: "bit", nullable: false),
                    EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicRates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicRates_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicRates_ElectronicPartners_PartnerId",
                        column: x => x.PartnerId,
                        principalTable: "ElectronicPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicRates_ElectronicProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "ElectronicProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicTrades",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Outgoing = table.Column<bool>(type: "bit", nullable: false),
                    PartnerId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    Nominal = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    BuyRate = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    SellRate = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Cost = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Revenue = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Voided = table.Column<bool>(type: "bit", nullable: false),
                    VoidReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    VoidedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    VoidedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicTrades", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicTrades_Companies_CompanyId",
                        column: x => x.CompanyId,
                        principalTable: "Companies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicTrades_ElectronicPartners_PartnerId",
                        column: x => x.PartnerId,
                        principalTable: "ElectronicPartners",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicTrades_ElectronicProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "ElectronicProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ElectronicAllocations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PurchaseId = table.Column<int>(type: "int", nullable: false),
                    SaleId = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<long>(type: "bigint", nullable: false),
                    Cost = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ElectronicAllocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ElectronicAllocations_ElectronicTrades_PurchaseId",
                        column: x => x.PurchaseId,
                        principalTable: "ElectronicTrades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ElectronicAllocations_ElectronicTrades_SaleId",
                        column: x => x.SaleId,
                        principalTable: "ElectronicTrades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicAllocations_PurchaseId_SaleId",
                table: "ElectronicAllocations",
                columns: new[] { "PurchaseId", "SaleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicAllocations_SaleId",
                table: "ElectronicAllocations",
                column: "SaleId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFunds_CompanyId_Date",
                table: "ElectronicFunds",
                columns: new[] { "CompanyId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFunds_CompanyId_PartnerId_Outgoing_Kind",
                table: "ElectronicFunds",
                columns: new[] { "CompanyId", "PartnerId", "Outgoing", "Kind" },
                unique: true,
                filter: "[Kind] = 1 AND [Voided] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFunds_CompanyId_RequestKey",
                table: "ElectronicFunds",
                columns: new[] { "CompanyId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicFunds_PartnerId",
                table: "ElectronicFunds",
                column: "PartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicPartners_CompanyId_Code",
                table: "ElectronicPartners",
                columns: new[] { "CompanyId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicProducts_CompanyId_Carrier_Kind_Face",
                table: "ElectronicProducts",
                columns: new[] { "CompanyId", "Carrier", "Kind", "Face" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicRates_CompanyId_PartnerId_ProductId_Outgoing_EffectiveFrom",
                table: "ElectronicRates",
                columns: new[] { "CompanyId", "PartnerId", "ProductId", "Outgoing", "EffectiveFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicRates_PartnerId",
                table: "ElectronicRates",
                column: "PartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicRates_ProductId",
                table: "ElectronicRates",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicTrades_CompanyId_Date",
                table: "ElectronicTrades",
                columns: new[] { "CompanyId", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicTrades_CompanyId_RequestKey",
                table: "ElectronicTrades",
                columns: new[] { "CompanyId", "RequestKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicTrades_PartnerId",
                table: "ElectronicTrades",
                column: "PartnerId");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicTrades_ProductId",
                table: "ElectronicTrades",
                column: "ProductId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ElectronicAllocations");

            migrationBuilder.DropTable(
                name: "ElectronicFunds");

            migrationBuilder.DropTable(
                name: "ElectronicRates");

            migrationBuilder.DropTable(
                name: "ElectronicTrades");

            migrationBuilder.DropTable(
                name: "ElectronicPartners");

            migrationBuilder.DropTable(
                name: "ElectronicProducts");
        }
    }
}
