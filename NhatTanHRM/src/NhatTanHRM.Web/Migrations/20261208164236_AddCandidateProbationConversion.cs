using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class AddCandidateProbationConversion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "EmploymentStage",
                table: "Employees",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);

            migrationBuilder.AddColumn<byte[]>(
                name: "EmploymentStageVersion",
                table: "Employees",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<DateOnly>(
                name: "OfficialFromDate",
                table: "Employees",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ProbationEndDate",
                table: "Employees",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ProbationStartDate",
                table: "Employees",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ConvertedAt",
                table: "CandidateApplicants",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConvertedBy",
                table: "CandidateApplicants",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ConvertedEmployeeId",
                table: "CandidateApplicants",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "CandidateApplicants",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Employees_EmploymentStage",
                table: "Employees",
                sql: "[EmploymentStage] >= 0 AND [EmploymentStage] <= 2 AND ([EmploymentStage] <> 1 OR [ProbationStartDate] IS NOT NULL) AND ([EmploymentStage] <> 2 OR [OfficialFromDate] IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Employees_ProbationDates",
                table: "Employees",
                sql: "([ProbationEndDate] IS NULL OR ([ProbationStartDate] IS NOT NULL AND [ProbationEndDate] >= [ProbationStartDate])) AND ([OfficialFromDate] IS NULL OR ([ProbationStartDate] IS NOT NULL AND [OfficialFromDate] >= [ProbationStartDate]))");

            migrationBuilder.CreateIndex(
                name: "IX_CandidateApplicants_ConvertedEmployeeId",
                table: "CandidateApplicants",
                column: "ConvertedEmployeeId",
                unique: true,
                filter: "[ConvertedEmployeeId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_CandidateApplicants_Employees_ConvertedEmployeeId",
                table: "CandidateApplicants",
                column: "ConvertedEmployeeId",
                principalTable: "Employees",
                principalColumn: "EmployeeID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CandidateApplicants_Employees_ConvertedEmployeeId",
                table: "CandidateApplicants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Employees_EmploymentStage",
                table: "Employees");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Employees_ProbationDates",
                table: "Employees");

            migrationBuilder.DropIndex(
                name: "IX_CandidateApplicants_ConvertedEmployeeId",
                table: "CandidateApplicants");

            migrationBuilder.DropColumn(
                name: "EmploymentStage",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "EmploymentStageVersion",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "OfficialFromDate",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ProbationEndDate",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ProbationStartDate",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ConvertedAt",
                table: "CandidateApplicants");

            migrationBuilder.DropColumn(
                name: "ConvertedBy",
                table: "CandidateApplicants");

            migrationBuilder.DropColumn(
                name: "ConvertedEmployeeId",
                table: "CandidateApplicants");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "CandidateApplicants");
        }
    }
}
