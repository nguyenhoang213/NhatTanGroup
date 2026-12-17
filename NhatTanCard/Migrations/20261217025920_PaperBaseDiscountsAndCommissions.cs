using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanCard.Migrations
{
    /// <inheritdoc />
    public partial class PaperBaseDiscountsAndCommissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CommissionUnit",
                table: "Ranges",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalCommissionUnit",
                table: "Ranges",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionExpenseUnit",
                table: "Movements",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionUnit",
                table: "Movements",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "OriginalCommissionUnit",
                table: "Movements",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionExpense",
                table: "Lines",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionIncome",
                table: "Lines",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CompensationRate",
                table: "Lines",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "Rate",
                table: "Discounts",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "decimal(28,6)",
                oldPrecision: 28,
                oldScale: 6);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseRate",
                table: "Discounts",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CommissionUnit",
                table: "Ranges");

            migrationBuilder.DropColumn(
                name: "OriginalCommissionUnit",
                table: "Ranges");

            migrationBuilder.DropColumn(
                name: "CommissionExpenseUnit",
                table: "Movements");

            migrationBuilder.DropColumn(
                name: "CommissionUnit",
                table: "Movements");

            migrationBuilder.DropColumn(
                name: "OriginalCommissionUnit",
                table: "Movements");

            migrationBuilder.DropColumn(
                name: "CommissionExpense",
                table: "Lines");

            migrationBuilder.DropColumn(
                name: "CommissionIncome",
                table: "Lines");

            migrationBuilder.DropColumn(
                name: "CompensationRate",
                table: "Lines");

            migrationBuilder.DropColumn(
                name: "BaseRate",
                table: "Discounts");

            migrationBuilder.AlterColumn<decimal>(
                name: "Rate",
                table: "Discounts",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: false,
                defaultValue: 0m,
                oldClrType: typeof(decimal),
                oldType: "decimal(28,6)",
                oldPrecision: 28,
                oldScale: 6,
                oldNullable: true);
        }
    }
}
