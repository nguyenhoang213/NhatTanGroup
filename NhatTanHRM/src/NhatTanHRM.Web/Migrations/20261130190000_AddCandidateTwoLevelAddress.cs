using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Data;

namespace NhatTanHRM.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130190000_AddCandidateTwoLevelAddress")]
public sealed class AddCandidateTwoLevelAddress : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
IF OBJECT_ID(N'dbo.CandidateApplicants', N'U') IS NULL
    THROW 51020, 'CandidateApplicants table must exist before this migration.', 1;
IF COL_LENGTH(N'dbo.CandidateApplicants', N'ProvinceCode') IS NULL
    ALTER TABLE dbo.CandidateApplicants ADD ProvinceCode nvarchar(10) NULL;
IF COL_LENGTH(N'dbo.CandidateApplicants', N'WardCode') IS NULL
    ALTER TABLE dbo.CandidateApplicants ADD WardCode nvarchar(10) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CandidateApplicants') AND name = N'IX_CandidateApplicants_ProvinceCode')
    CREATE INDEX IX_CandidateApplicants_ProvinceCode ON dbo.CandidateApplicants(ProvinceCode);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.CandidateApplicants') AND name = N'IX_CandidateApplicants_WardCode')
    CREATE INDEX IX_CandidateApplicants_WardCode ON dbo.CandidateApplicants(WardCode);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.CandidateApplicants') AND name = N'FK_CandidateApplicants_Provinces_ProvinceCode')
    ALTER TABLE dbo.CandidateApplicants ADD CONSTRAINT FK_CandidateApplicants_Provinces_ProvinceCode FOREIGN KEY (ProvinceCode) REFERENCES dbo.Provinces(ProvinceCode);
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID(N'dbo.CandidateApplicants') AND name = N'FK_CandidateApplicants_Wards_WardCode')
    ALTER TABLE dbo.CandidateApplicants ADD CONSTRAINT FK_CandidateApplicants_Wards_WardCode FOREIGN KEY (WardCode) REFERENCES dbo.Wards(WardCode);
""");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Khôi phục bản sao lưu nếu cần loại bỏ dữ liệu địa chỉ ứng viên.");
}
