using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeSocialInsurance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmployeeSocialInsurances",
                columns: table => new
                {
                    EmployeeSocialInsuranceId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    SocialInsuranceNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    HealthInsuranceNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ParticipationDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InsuranceSalary = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    HospitalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeSocialInsurances", x => x.EmployeeSocialInsuranceId);
                    table.ForeignKey(
                        name: "FK_EmployeeSocialInsurances_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSocialInsurances_EmployeeId",
                table: "EmployeeSocialInsurances",
                column: "EmployeeId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSocialInsurances_SocialInsuranceNumber",
                table: "EmployeeSocialInsurances",
                column: "SocialInsuranceNumber",
                unique: true,
                filter: "[SocialInsuranceNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeeSocialInsurances");
        }
    }
}
