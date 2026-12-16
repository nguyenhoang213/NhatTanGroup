using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

#nullable disable

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130130000_ExtendCandidateApplicantProfiles")]
public partial class ExtendCandidateApplicantProfiles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "Address", table: "CandidateApplicants", type: "nvarchar(500)", maxLength: 500, nullable: true);
        migrationBuilder.AddColumn<string>(name: "AvatarFileName", table: "CandidateApplicants", type: "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Degree", table: "CandidateApplicants", type: "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "EducationLevel", table: "CandidateApplicants", type: "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<DateOnly>(name: "IdentityIssueDate", table: "CandidateApplicants", type: "date", nullable: true);
        migrationBuilder.AddColumn<string>(name: "IdentityIssuePlace", table: "CandidateApplicants", type: "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "IdentityNumber", table: "CandidateApplicants", type: "nvarchar(20)", maxLength: 20, nullable: true);
        migrationBuilder.AddColumn<string>(name: "Major", table: "CandidateApplicants", type: "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "ResumeFileName", table: "CandidateApplicants", type: "nvarchar(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>(name: "SchoolName", table: "CandidateApplicants", type: "nvarchar(150)", maxLength: 150, nullable: true);

        migrationBuilder.CreateTable(
            name: "CandidateApplicantBranches",
            columns: table => new
            {
                CandidateApplicantId = table.Column<int>(type: "int", nullable: false),
                BranchId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CandidateApplicantBranches", row => new { row.CandidateApplicantId, row.BranchId });
                table.ForeignKey("FK_CandidateApplicantBranches_CandidateApplicants_CandidateApplicantId",
                    row => row.CandidateApplicantId, "CandidateApplicants", "Id", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_CandidateApplicantBranches_Branches_BranchId",
                    row => row.BranchId, "Branches", "BranchId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "CandidateEducations",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                CandidateApplicantId = table.Column<int>(type: "int", nullable: false),
                SchoolName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                EducationLevel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Degree = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                Major = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CandidateEducations", row => row.Id);
                table.ForeignKey("FK_CandidateEducations_CandidateApplicants_CandidateApplicantId",
                    row => row.CandidateApplicantId, "CandidateApplicants", "Id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.Sql("""
            INSERT INTO [CandidateApplicantBranches] ([CandidateApplicantId], [BranchId])
            SELECT [Id], [BranchId]
            FROM [CandidateApplicants]
            WHERE [BranchId] IS NOT NULL;
            """);

        migrationBuilder.CreateIndex(name: "IX_CandidateApplicantBranches_BranchId", table: "CandidateApplicantBranches", column: "BranchId");
        migrationBuilder.CreateIndex(name: "IX_CandidateEducations_CandidateApplicantId", table: "CandidateEducations", column: "CandidateApplicantId");

        migrationBuilder.DropForeignKey(name: "FK_CandidateApplicants_Branches_BranchId", table: "CandidateApplicants");
        migrationBuilder.DropIndex(name: "IX_CandidateApplicants_BranchId", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "BranchId", table: "CandidateApplicants");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "BranchId", table: "CandidateApplicants", type: "int", nullable: true);
        migrationBuilder.CreateIndex(name: "IX_CandidateApplicants_BranchId", table: "CandidateApplicants", column: "BranchId");
        migrationBuilder.AddForeignKey(name: "FK_CandidateApplicants_Branches_BranchId", table: "CandidateApplicants",
            column: "BranchId", principalTable: "Branches", principalColumn: "BranchId", onDelete: ReferentialAction.SetNull);

        migrationBuilder.Sql("""
            UPDATE candidate
            SET [BranchId] = selected.[BranchId]
            FROM [CandidateApplicants] AS candidate
            CROSS APPLY (
                SELECT MIN([BranchId]) AS [BranchId]
                FROM [CandidateApplicantBranches]
                WHERE [CandidateApplicantId] = candidate.[Id]
            ) AS selected;
            """);

        migrationBuilder.DropTable(name: "CandidateApplicantBranches");
        migrationBuilder.DropTable(name: "CandidateEducations");
        migrationBuilder.DropColumn(name: "Address", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "AvatarFileName", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "Degree", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "EducationLevel", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "IdentityIssueDate", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "IdentityIssuePlace", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "IdentityNumber", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "Major", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "ResumeFileName", table: "CandidateApplicants");
        migrationBuilder.DropColumn(name: "SchoolName", table: "CandidateApplicants");
    }
}
