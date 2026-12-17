using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class ElectronicDirectPairsAndCommissionProducts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "DirectGroupKey",
                table: "ElectronicDocuments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductIdsJson",
                table: "CommissionPolicies",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateIndex(
                name: "IX_ElectronicDocuments_CompanyId_DirectGroupKey_Outgoing",
                table: "ElectronicDocuments",
                columns: new[] { "CompanyId", "DirectGroupKey", "Outgoing" },
                unique: true,
                filter: "[DirectGroupKey] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM ElectronicDocuments WHERE DirectGroupKey IS NOT NULL) OR EXISTS (SELECT 1 FROM CommissionPolicies WHERE ProductIdsJson <> N'[]') THROW 51000, 'Paired voucher and policy product data must be preserved before downgrade.', 1;");
            migrationBuilder.DropIndex(
                name: "IX_ElectronicDocuments_CompanyId_DirectGroupKey_Outgoing",
                table: "ElectronicDocuments");

            migrationBuilder.DropColumn(
                name: "DirectGroupKey",
                table: "ElectronicDocuments");

            migrationBuilder.DropColumn(
                name: "ProductIdsJson",
                table: "CommissionPolicies");
        }
    }
}
