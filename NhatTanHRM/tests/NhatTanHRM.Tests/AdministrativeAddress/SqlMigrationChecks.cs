using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using NhatTanHRM.Data;

namespace NhatTanHRM.Tests.AdministrativeAddress;

internal static class SqlMigrationChecks
{
    public static async Task Run(string root)
    {
        var path = Path.Combine(root, "artifacts", "work-acceptance", "connection.local.txt");
        if (!File.Exists(path)) throw new InvalidOperationException("No existing isolated test connection. No database will be created.");
        var connection = new SqlConnectionStringBuilder((await File.ReadAllTextAsync(path)).Trim());
        if (!Regex.IsMatch(connection.InitialCatalog, "^HRM_AuthorizationV2Test_[0-9]{8}_[a-f0-9]{8}$"))
            throw new InvalidOperationException("Migration checks may only access an existing isolated test database, never HRM_DB.");
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection.ConnectionString).Options, new Microsoft.AspNetCore.Http.HttpContextAccessor());
        if (!await db.Database.CanConnectAsync()) throw new InvalidOperationException("Existing isolated test database unavailable. No create/restore/Production migration permitted.");
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
        Console.WriteLine("Existing isolated database: " + connection.InitialCatalog + "; pending migrations: " + pending.Length);
        // Stop here when only inventory is requested. No DDL or business writes.
        if (!Environment.GetCommandLineArgs().Contains("--migrate-isolated")) return;
        var all = db.Database.GetMigrations().ToArray();
        var target = all.Single(x => x.EndsWith("_MoveAdministrativeAddressesToJson", StringComparison.Ordinal));
        var assembly = db.GetService<IMigrationsAssembly>();
        var migration = assembly.CreateMigration(assembly.Migrations[target], db.Database.ProviderName!);
        var moduleGuard = migration.UpOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>().Single(x => x.Sql.Contains("51005", StringComparison.Ordinal)).Sql;
        var moduleRejected = false;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            // SQL Server permits deferred table resolution in a procedure, so this also tests a
            // dynamic/deferred dependency after the legacy tables have been removed from the fixture.
            await db.Database.ExecuteSqlRawAsync("CREATE PROCEDURE dbo.AA_AddressDependencyFixture AS SELECT WardCode FROM dbo.Wards;");
            try { await db.Database.ExecuteSqlRawAsync(moduleGuard); }
            catch (SqlException error) when (error.Number == 51005) { moduleRejected = true; }
            await transaction.RollbackAsync();
        }
        if (!moduleRejected) throw new Exception("SQL module dependency was not rejected");
        File.WriteAllText(Path.Combine(root, "artifacts", "administrative-address", "migration-dependency-test.json"), JsonSerializer.Serialize(new { Passed = moduleRejected, TransactionRolledBack = true, ProductionModified = false }));
        var existingColumns = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.columns WHERE object_id=OBJECT_ID(N'EmployeeProfiles') AND name=N'PermanentAddressSnapshot'").SingleAsync();
        if (existingColumns > 0)
        {
            // Repeat the final data-copy SQL in a rolled-back transaction on the already upgraded
            // fixture. Reconstructed tables contain only public catalog data, no copied business data.
            await using var transaction = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE Provinces(ProvinceCode nvarchar(10) NOT NULL PRIMARY KEY,ProvinceName nvarchar(100) NOT NULL);
                CREATE TABLE Wards(WardCode nvarchar(10) NOT NULL PRIMARY KEY,WardName nvarchar(100) NOT NULL,ProvinceCode nvarchar(10) NOT NULL);
                """);
            async Task Fill(string table, string file, string[] columns, string[] keys)
            {
                using var data = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"src", "NhatTanHRM.Web","Data","AdministrativeAddress",file)));
                var values = new System.Data.DataTable(); foreach (var column in columns) values.Columns.Add(column,typeof(string));
                foreach (var unit in data.RootElement.EnumerateArray()) values.Rows.Add(keys.Select(key => (object)unit.GetProperty(key).GetString()!).ToArray());
                using var bulk = new SqlBulkCopy((SqlConnection)db.Database.GetDbConnection(),SqlBulkCopyOptions.Default,(SqlTransaction)transaction.GetDbTransaction()) { DestinationTableName = table };
                foreach (var column in columns) bulk.ColumnMappings.Add(column,column);
                await bulk.WriteToServerAsync(values);
            }
            await Fill("Provinces","new-provinces.json",["ProvinceCode","ProvinceName"],["code","fullName"]);
            await Fill("Wards","new-wards.json",["WardCode","WardName","ProvinceCode"],["code","fullName","provinceCode"]);
            var profileCount = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM EmployeeProfiles").SingleAsync();
            var candidateCount = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM CandidateApplicants").SingleAsync();
            foreach (var sql in migration.UpOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>())
                await db.Database.ExecuteSqlRawAsync(sql.Sql);
            if (profileCount != await db.EmployeeProfiles.CountAsync() || candidateCount != await db.CandidateApplicants.CountAsync()) throw new Exception("Data phase row count changed");
            var preserved = await db.EmployeeProfiles.AsNoTracking().SingleAsync(x => x.Employee.EmployeeCode == "AA_MIG_1");
            if (preserved.PermanentAddressDetail != "  12/3, giữ nguyên  " ||
                NhatTanHRM.Models.AdministrativeAddressSnapshot.Read(preserved.PermanentAddressSnapshot)?.AddressDetail != preserved.PermanentAddressDetail)
                throw new Exception("Final migration SQL did not preserve original detail");
            await transaction.RollbackAsync();
            // Reject codes accepted by SQL's padding-insensitive comparison but absent from JSON.
            await using var invalid = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE Provinces(ProvinceCode nvarchar(10) NOT NULL PRIMARY KEY,ProvinceName nvarchar(100) NOT NULL);
                CREATE TABLE Wards(WardCode nvarchar(10) NOT NULL PRIMARY KEY,WardName nvarchar(100) NOT NULL,ProvinceCode nvarchar(10) NOT NULL);
                INSERT Provinces VALUES(N'01',N'Hà Nội'); INSERT Wards VALUES(N'00004',N'Ba Đình',N'01');
                UPDATE EmployeeProfiles SET PermanentProvinceCode=N'01 ' WHERE EmployeeID=(SELECT EmployeeID FROM Employees WHERE EmployeeCode=N'AA_MIG_1');
                """);
            var rejected = false;
            try { await db.Database.ExecuteSqlRawAsync(migration.UpOperations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.SqlOperation>().Single(x => x.Sql.Contains("51001",StringComparison.Ordinal)).Sql); }
            catch (SqlException e) when (e.Number == 51001) { rejected = true; }
            await invalid.RollbackAsync();
            if (!rejected) throw new Exception("Non-canonical administrative code was accepted");
            File.WriteAllText(Path.Combine(root,"artifacts","administrative-address","migration-final-data-test.json"),JsonSerializer.Serialize(new {
                ProfileRows = profileCount, CandidateRows = candidateCount, FinalDataPhasePassed = true, NonCanonicalCodeRejected = rejected, TransactionRolledBack = true, ProductionModified = false }));
            Console.WriteLine("Final data phase passed with rollback; business rows: " + profileCount + "/" + candidateCount);
            return;
        }
        var previous = all[Array.IndexOf(all, target) - 1];
        // This existing test fixture was built with EnsureCreated and has no EF history.
        // Execute the EXACT generated Up operations, not fake migration history or replay initial migrations.
        var commands = db.GetService<IMigrationsSqlGenerator>().Generate(migration.UpOperations, db.GetService<IDesignTimeModel>().Model);
        await db.Database.OpenConnectionAsync();
        var sqlConnection = (SqlConnection)db.Database.GetDbConnection();
        async Task FillCatalog(string table, string file, string[] columns, string[] keys)
        {
            var count = table == "Provinces"
                ? await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Provinces").SingleAsync()
                : await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Wards").SingleAsync();
            if (count != 0) return;
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "src", "NhatTanHRM.Web", "Data", "AdministrativeAddress", file)));
            var values = new System.Data.DataTable(); foreach (var col in columns) values.Columns.Add(col, typeof(string));
            foreach (var unit in document.RootElement.EnumerateArray()) values.Rows.Add(keys.Select(key => (object)unit.GetProperty(key).GetString()!).ToArray());
            using var bulk = new SqlBulkCopy(sqlConnection) { DestinationTableName = table };
            foreach (var col in columns) bulk.ColumnMappings.Add(col, col);
            await bulk.WriteToServerAsync(values);
        }
        await FillCatalog("Provinces", "new-provinces.json", ["ProvinceCode", "ProvinceName"], ["code", "fullName"]);
        await FillCatalog("Wards", "new-wards.json", ["WardCode", "WardName", "ProvinceCode"], ["code", "fullName", "provinceCode"]);
        // Test-only rows in the existing isolated database. No employee information is copied from HRM_DB.
        await db.Database.ExecuteSqlRawAsync("""
            IF NOT EXISTS(SELECT 1 FROM Employees WHERE EmployeeCode=N'AA_MIG_1')
            BEGIN
                DECLARE @id int;
                INSERT Employees(EmployeeCode,FirstName,LastName,Gender,isActive) VALUES(N'AA_MIG_1',N'Migration',N'Fixture',0,0);
                SET @id=SCOPE_IDENTITY();
                INSERT EmployeeProfiles(EmployeeID,PermanentProvinceCode,PermanentWardCode,PermanentAddressDetail) VALUES(@id,N'01',N'00004',N'  12/3, giữ nguyên  ');
                INSERT Employees(EmployeeCode,FirstName,LastName,Gender,isActive) VALUES(N'AA_MIG_2',N'Null',N'Fixture',0,0);
                SET @id=SCOPE_IDENTITY();
                INSERT EmployeeProfiles(EmployeeID,TemporaryAddressDetail) VALUES(@id,N'Chi tiết tự do chưa có mã');
            END
            """);
        // A mismatched parent must abort the migration and roll back even newly added columns.
        var guarded = false;
        await using (var transaction = (SqlTransaction)await sqlConnection.BeginTransactionAsync())
        {
            try
            {
                await using var bad = sqlConnection.CreateCommand(); bad.Transaction = transaction;
                bad.CommandText = "UPDATE EmployeeProfiles SET PermanentProvinceCode=N'04' WHERE EmployeeID=(SELECT EmployeeID FROM Employees WHERE EmployeeCode=N'AA_MIG_1')";
                await bad.ExecuteNonQueryAsync();
                foreach (var batch in commands)
                {
                    await using var command = sqlConnection.CreateCommand(); command.Transaction = transaction; command.CommandText = batch.CommandText;
                    await command.ExecuteNonQueryAsync();
                }
            }
            catch (SqlException e) when (e.Number == 51001) { guarded = true; }
            finally { await transaction.RollbackAsync(); }
        }
        if (!guarded) throw new Exception("Migration failed to reject an invalid parent");
        var before = await db.Database.SqlQueryRaw<BeforeAddress>("""
            SELECT e.EmployeeProfileID,e.PermanentProvinceCode,e.PermanentWardCode,e.PermanentAddressDetail,
                e.TemporaryProvinceCode,e.TemporaryWardCode,e.TemporaryAddressDetail,
                p.ProvinceName AS PermanentProvinceName,w.WardName AS PermanentWardName,
                tp.ProvinceName AS TemporaryProvinceName,tw.WardName AS TemporaryWardName
            FROM EmployeeProfiles e LEFT JOIN Provinces p ON p.ProvinceCode=e.PermanentProvinceCode LEFT JOIN Wards w ON w.WardCode=e.PermanentWardCode
                LEFT JOIN Provinces tp ON tp.ProvinceCode=e.TemporaryProvinceCode LEFT JOIN Wards tw ON tw.WardCode=e.TemporaryWardCode
            """).ToArrayAsync();
        await using (var transaction = (SqlTransaction)await sqlConnection.BeginTransactionAsync())
        {
            foreach (var batch in commands)
            {
                await using var command = sqlConnection.CreateCommand(); command.Transaction = transaction; command.CommandText = batch.CommandText;
                await command.ExecuteNonQueryAsync();
            }
            await transaction.CommitAsync();
        }
        var after = await db.EmployeeProfiles.AsNoTracking().ToArrayAsync();
        if (before.Length != after.Length) throw new Exception("Profile count changed");
        foreach (var old in before)
        {
            var profile = after.Single(x => x.EmployeeProfileID == old.EmployeeProfileID);
            var p = NhatTanHRM.Models.AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)!;
            var t = NhatTanHRM.Models.AdministrativeAddressSnapshot.Read(profile.TemporaryAddressSnapshot)!;
            if (profile.PermanentProvinceCode != old.PermanentProvinceCode || profile.PermanentWardCode != old.PermanentWardCode || profile.PermanentAddressDetail != old.PermanentAddressDetail ||
                profile.TemporaryProvinceCode != old.TemporaryProvinceCode || profile.TemporaryWardCode != old.TemporaryWardCode || profile.TemporaryAddressDetail != old.TemporaryAddressDetail ||
                p.ProvinceName != old.PermanentProvinceName || p.WardName != old.PermanentWardName || p.AddressDetail != old.PermanentAddressDetail ||
                t.ProvinceName != old.TemporaryProvinceName || t.WardName != old.TemporaryWardName || t.AddressDetail != old.TemporaryAddressDetail)
                throw new Exception("Address preservation failed");
        }
        var tables = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name IN ('Provinces','Wards')").SingleAsync();
        if (tables != 0) throw new Exception("Cleanup incomplete");
        var report = new { Database = connection.InitialCatalog, BeforeProfiles = before.Length, AfterProfiles = after.Length,
            CatalogTablesRemaining = tables, InvalidParentRollbackPassed = guarded, OriginalColumnsPreserved = true, StoredNamesPreserved = true, ProductionModified = false,
            Execution = "Exact EF-generated migration Up operations on existing EnsureCreated SQL test fixture; no fabricated migration history. Full EF-history upgrade remains separate." };
        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
        File.WriteAllText(Path.Combine(root, "artifacts", "administrative-address", "migration-tests.json"), json);
        Console.WriteLine(json);
    }
    public sealed class BeforeAddress
    {
        public int EmployeeProfileID { get; set; }
        public string? PermanentProvinceCode { get; set; } public string? PermanentWardCode { get; set; } public string? PermanentAddressDetail { get; set; }
        public string? TemporaryProvinceCode { get; set; } public string? TemporaryWardCode { get; set; } public string? TemporaryAddressDetail { get; set; }
        public string? PermanentProvinceName { get; set; } public string? PermanentWardName { get; set; }
        public string? TemporaryProvinceName { get; set; } public string? TemporaryWardName { get; set; }
    }
}
