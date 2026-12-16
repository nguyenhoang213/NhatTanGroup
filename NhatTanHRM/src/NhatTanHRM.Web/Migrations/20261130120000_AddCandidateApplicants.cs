using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

#nullable disable

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130120000_AddCandidateApplicants")]
public partial class AddCandidateApplicants : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CandidateApplicants",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                CandidateCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Email = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                PhoneNumber = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: true),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                AppliedPosition = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                BranchId = table.Column<int>(type: "int", nullable: true),
                Source = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                AppliedOn = table.Column<DateOnly>(type: "date", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CandidateApplicants", x => x.Id);
                table.CheckConstraint("CK_CandidateApplicants_Status", "[Status] >= 0 AND [Status] <= 6");
                table.ForeignKey("FK_CandidateApplicants_Branches_BranchId", x => x.BranchId,
                    "Branches", "BranchId", onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(name: "IX_CandidateApplicants_CandidateCode", table: "CandidateApplicants", column: "CandidateCode", unique: true);
        migrationBuilder.CreateIndex(name: "IX_CandidateApplicants_Status_AppliedOn", table: "CandidateApplicants", columns: new[] { "Status", "AppliedOn" });
        migrationBuilder.CreateIndex(name: "IX_CandidateApplicants_BranchId", table: "CandidateApplicants", column: "BranchId");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "CandidateApplicants");
}
