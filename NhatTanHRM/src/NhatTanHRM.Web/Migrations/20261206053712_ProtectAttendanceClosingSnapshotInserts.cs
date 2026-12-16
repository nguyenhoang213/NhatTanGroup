using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class ProtectAttendanceClosingSnapshotInserts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR ALTER TRIGGER dbo.TR_AttendanceClosingResults_Seal
                ON dbo.AttendanceClosingResults AFTER INSERT AS
                BEGIN
                    SET NOCOUNT ON;
                    IF EXISTS(SELECT 1 FROM inserted i
                        JOIN AttendanceClosingVersions v ON v.Id=i.VersionId
                        JOIN AttendanceClosingPeriods p ON p.Id=v.PeriodId
                        WHERE v.Number<=p.LatestVersion OR v.Status<>1)
                        THROW 51044, 'Cannot append rows to a sealed attendance closing version.', 1;
                END;
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS dbo.TR_AttendanceClosingResults_Seal;");

        }
    }
}
