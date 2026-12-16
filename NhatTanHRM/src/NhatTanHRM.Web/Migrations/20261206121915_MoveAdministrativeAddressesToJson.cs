using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhatTanHRM.Migrations
{
    /// <inheritdoc />
    public partial class MoveAdministrativeAddressesToJson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "AddressRowVersion",
                table: "EmployeeProfiles",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<string>(
                name: "PermanentAddressSnapshot",
                table: "EmployeeProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TemporaryAddressSnapshot",
                table: "EmployeeProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AddressSnapshot",
                table: "CandidateApplicants",
                type: "nvarchar(max)",
                nullable: true);
            BackfillAndVerify(migrationBuilder);

            migrationBuilder.DropForeignKey(
                name: "FK_CandidateApplicants_Provinces_ProvinceCode",
                table: "CandidateApplicants");

            migrationBuilder.DropForeignKey(
                name: "FK_CandidateApplicants_Wards_WardCode",
                table: "CandidateApplicants");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Provinces_PermanentProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Provinces_TemporaryProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Wards_PermanentWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeProfiles_Wards_TemporaryWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropTable(
                name: "Wards");

            migrationBuilder.DropTable(
                name: "Provinces");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_PermanentProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_PermanentWardCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_TemporaryProvinceCode",
                table: "EmployeeProfiles");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeProfiles_TemporaryWardCode",
                table: "EmployeeProfiles");


        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Automatic downgrade would discard address snapshots and recreate empty catalogs. Use a separately reviewed forward migration.");
        }

        private static void BackfillAndVerify(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS(SELECT 1 FROM sys.sql_expression_dependencies WHERE referenced_entity_name IN (N'Provinces',N'Wards'))
                    OR EXISTS(SELECT 1 FROM sys.sql_modules WHERE definition LIKE N'%Provinces%' OR definition LIKE N'%Wards%')
                    THROW 51005, 'SQL module still references administrative catalogs. Convert it before dropping catalog tables.', 1;
                """);
            migrationBuilder.Sql("""
                CREATE TABLE #AdministrativeAddressCounts(ProfileCount bigint NOT NULL,CandidateCount bigint NOT NULL);
                INSERT #AdministrativeAddressCounts SELECT (SELECT COUNT_BIG(*) FROM EmployeeProfiles),(SELECT COUNT_BIG(*) FROM CandidateApplicants);
                IF EXISTS (SELECT 1 FROM sys.foreign_keys f WHERE f.referenced_object_id IN (OBJECT_ID(N'Provinces'),OBJECT_ID(N'Wards'))
                    AND f.parent_object_id NOT IN (OBJECT_ID(N'EmployeeProfiles'),OBJECT_ID(N'CandidateApplicants'),OBJECT_ID(N'Wards')))
                    THROW 51000, 'Unknown administrative catalog dependency. Keep old tables and investigate.', 1;
                IF EXISTS (SELECT 1 FROM EmployeeProfiles e LEFT JOIN Provinces pp ON pp.ProvinceCode=e.PermanentProvinceCode
                    LEFT JOIN Wards pw ON pw.WardCode=e.PermanentWardCode LEFT JOIN Provinces tp ON tp.ProvinceCode=e.TemporaryProvinceCode
                    LEFT JOIN Wards tw ON tw.WardCode=e.TemporaryWardCode
                    WHERE (e.PermanentProvinceCode IS NOT NULL AND (pp.ProvinceCode IS NULL OR CONVERT(varbinary(20),e.PermanentProvinceCode)<>CONVERT(varbinary(20),pp.ProvinceCode)))
                    OR (e.PermanentWardCode IS NOT NULL AND (pw.WardCode IS NULL OR CONVERT(varbinary(20),e.PermanentWardCode)<>CONVERT(varbinary(20),pw.WardCode) OR e.PermanentProvinceCode IS NULL OR pw.ProvinceCode<>e.PermanentProvinceCode))
                    OR (e.TemporaryProvinceCode IS NOT NULL AND (tp.ProvinceCode IS NULL OR CONVERT(varbinary(20),e.TemporaryProvinceCode)<>CONVERT(varbinary(20),tp.ProvinceCode)))
                    OR (e.TemporaryWardCode IS NOT NULL AND (tw.WardCode IS NULL OR CONVERT(varbinary(20),e.TemporaryWardCode)<>CONVERT(varbinary(20),tw.WardCode) OR e.TemporaryProvinceCode IS NULL OR tw.ProvinceCode<>e.TemporaryProvinceCode)))
                    THROW 51001, 'Unmatched employee addresses. Keep catalogs; no guessing or historical normalization.', 1;
                IF EXISTS (SELECT 1 FROM CandidateApplicants c LEFT JOIN Provinces p ON p.ProvinceCode=c.ProvinceCode LEFT JOIN Wards w ON w.WardCode=c.WardCode
                    WHERE (c.ProvinceCode IS NOT NULL AND (p.ProvinceCode IS NULL OR CONVERT(varbinary(20),c.ProvinceCode)<>CONVERT(varbinary(20),p.ProvinceCode)))
                    OR (c.WardCode IS NOT NULL AND (w.WardCode IS NULL OR CONVERT(varbinary(20),c.WardCode)<>CONVERT(varbinary(20),w.WardCode) OR c.ProvinceCode IS NULL OR w.ProvinceCode<>c.ProvinceCode)))
                    THROW 51002, 'Unmatched candidate addresses. Keep old catalogs.', 1;
                """);
            foreach (var kind in new[] { "Permanent", "Temporary" })
            {
                // Fixed, source-defined identifiers, never user input. Original code/detail columns are untouched.
                migrationBuilder.Sql($"""
                    UPDATE e SET {kind}AddressSnapshot=(SELECT e.{kind}ProvinceCode AS provinceCode, p.ProvinceName AS provinceName,
                        e.{kind}WardCode AS wardCode, w.WardName AS wardName, e.{kind}AddressDetail AS addressDetail,
                        CONCAT_WS(N', ',NULLIF(e.{kind}AddressDetail,N''),w.WardName,p.ProvinceName) AS fullAddress,
                        N'sql-catalog-before-json' AS addressDataVersion,
                        JSON_QUERY((SELECT e.{kind}ProvinceCode AS provinceCode,p.ProvinceName AS provinceName,
                            e.{kind}WardCode AS wardCode,w.WardName AS wardName,e.{kind}AddressDetail AS addressDetail,
                            CONCAT_WS(N', ',NULLIF(e.{kind}AddressDetail,N''),w.WardName,p.ProvinceName) AS fullAddress
                            FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER)) AS originalAddress
                        FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER)
                    FROM EmployeeProfiles e LEFT JOIN Provinces p ON p.ProvinceCode=e.{kind}ProvinceCode LEFT JOIN Wards w ON w.WardCode=e.{kind}WardCode;
                    IF EXISTS (SELECT 1 FROM EmployeeProfiles e LEFT JOIN Provinces p ON p.ProvinceCode=e.{kind}ProvinceCode LEFT JOIN Wards w ON w.WardCode=e.{kind}WardCode
                        WHERE ISJSON(e.{kind}AddressSnapshot)<>1 OR
                        ISNULL(JSON_VALUE(e.{kind}AddressSnapshot,'$.provinceCode'),N'') COLLATE Latin1_General_100_BIN2<>ISNULL(e.{kind}ProvinceCode,N'') COLLATE Latin1_General_100_BIN2 OR
                        ISNULL(JSON_VALUE(e.{kind}AddressSnapshot,'$.wardCode'),N'') COLLATE Latin1_General_100_BIN2<>ISNULL(e.{kind}WardCode,N'') COLLATE Latin1_General_100_BIN2 OR
                        ISNULL(JSON_VALUE(e.{kind}AddressSnapshot,'$.provinceName'),N'') COLLATE Latin1_General_100_BIN2<>ISNULL(p.ProvinceName,N'') COLLATE Latin1_General_100_BIN2 OR
                        ISNULL(JSON_VALUE(e.{kind}AddressSnapshot,'$.wardName'),N'') COLLATE Latin1_General_100_BIN2<>ISNULL(w.WardName,N'') COLLATE Latin1_General_100_BIN2 OR
                        ISNULL(JSON_VALUE(e.{kind}AddressSnapshot,'$.addressDetail'),N'') COLLATE Latin1_General_100_BIN2<>ISNULL(e.{kind}AddressDetail,N'') COLLATE Latin1_General_100_BIN2)
                        THROW 51003, 'Address snapshot verification failed. Old catalog tables are retained.', 1;
                    """);
            }
            migrationBuilder.Sql("""
                UPDATE c SET AddressSnapshot=(SELECT c.ProvinceCode AS provinceCode,p.ProvinceName AS provinceName,c.WardCode AS wardCode,w.WardName AS wardName,
                    c.Address AS addressDetail,CONCAT_WS(N', ',NULLIF(c.Address,N''),w.WardName,p.ProvinceName) AS fullAddress,N'sql-catalog-before-json' AS addressDataVersion
                    FOR JSON PATH,INCLUDE_NULL_VALUES,WITHOUT_ARRAY_WRAPPER)
                FROM CandidateApplicants c LEFT JOIN Provinces p ON p.ProvinceCode=c.ProvinceCode LEFT JOIN Wards w ON w.WardCode=c.WardCode;
                IF EXISTS (SELECT 1 FROM CandidateApplicants WHERE ISJSON(AddressSnapshot)<>1 OR
                    ISNULL(JSON_VALUE(AddressSnapshot,'$.addressDetail'),N'') COLLATE Latin1_General_100_BIN2<>ISNULL(Address,N'') COLLATE Latin1_General_100_BIN2)
                    THROW 51004, 'Candidate snapshot verification failed.', 1;
                IF EXISTS(SELECT 1 FROM #AdministrativeAddressCounts WHERE ProfileCount<>(SELECT COUNT_BIG(*) FROM EmployeeProfiles)
                    OR CandidateCount<>(SELECT COUNT_BIG(*) FROM CandidateApplicants))
                    THROW 51006, 'Business row count changed during conversion. Catalog tables are retained.', 1;
                DROP TABLE #AdministrativeAddressCounts;
                """);
        }
    }
}
