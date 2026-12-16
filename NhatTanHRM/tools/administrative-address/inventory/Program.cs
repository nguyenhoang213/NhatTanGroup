using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

// Explicit catalog export and aggregate-only inventory. Never migrates, seeds or writes SQL.
var root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "NhatTanHRM.slnx"))) root = Directory.GetParent(root)?.FullName ?? throw new Exception("Repository not found");
Directory.SetCurrentDirectory(root);
var output = Path.Combine(root, "artifacts", "administrative-address");
Directory.CreateDirectory(output);
await using var db = new ApplicationDbContextFactory().CreateDbContext([]);
using var metadata = db.SuspendAuthorizationScopeV2();
if (args.Contains("--verify-live-migration"))
{
    // Read-only comparison. Actual values remain in this process's RAM, never a backup/export.
    var beforeProfiles = await db.Database.SqlQueryRaw<LiveProfileAddress>("""
        SELECT e.EmployeeProfileID,e.PermanentProvinceCode,e.PermanentWardCode,e.PermanentAddressDetail,
            e.TemporaryProvinceCode,e.TemporaryWardCode,e.TemporaryAddressDetail,
            p.ProvinceName AS PermanentProvinceName,w.WardName AS PermanentWardName,
            tp.ProvinceName AS TemporaryProvinceName,tw.WardName AS TemporaryWardName
        FROM EmployeeProfiles e LEFT JOIN Provinces p ON p.ProvinceCode=e.PermanentProvinceCode LEFT JOIN Wards w ON w.WardCode=e.PermanentWardCode
            LEFT JOIN Provinces tp ON tp.ProvinceCode=e.TemporaryProvinceCode LEFT JOIN Wards tw ON tw.WardCode=e.TemporaryWardCode
        """).ToArrayAsync();
    var beforeCandidates = await db.Database.SqlQueryRaw<LiveCandidateAddress>("""
        SELECT c.Id,c.ProvinceCode,c.WardCode,c.Address,p.ProvinceName,w.WardName FROM CandidateApplicants c
        LEFT JOIN Provinces p ON p.ProvinceCode=c.ProvinceCode LEFT JOIN Wards w ON w.WardCode=c.WardCode
        """).ToArrayAsync();
    var beforeGrants = await db.Database.SqlQueryRaw<long>("SELECT COUNT_BIG(*) AS Value FROM AuthV2RoleGrants").SingleAsync();
    var beforeOverrides = await db.Database.SqlQueryRaw<long>("SELECT COUNT_BIG(*) AS Value FROM AuthV2UserOverrides").SingleAsync();
    var beforeEmployees = await db.Employees.CountAsync();
    Console.WriteLine($"Read-only baseline retained in RAM: {beforeProfiles.Length} profiles, {beforeCandidates.Length} candidates. Waiting for verification signal.");
    if (Console.ReadLine() != "verify") throw new Exception("Verification not requested; no SQL changes performed by this tool.");
    var after = await db.EmployeeProfiles.AsNoTracking().ToArrayAsync();
    if (after.Length != beforeProfiles.Length) throw new Exception("Profile count changed");
    foreach (var old in beforeProfiles)
    {
        var profile = after.Single(x => x.EmployeeProfileID == old.EmployeeProfileID);
        var p = NhatTanHRM.Models.AdministrativeAddressSnapshot.Read(profile.PermanentAddressSnapshot)!;
        var t = NhatTanHRM.Models.AdministrativeAddressSnapshot.Read(profile.TemporaryAddressSnapshot)!;
        if (profile.PermanentProvinceCode != old.PermanentProvinceCode || profile.PermanentWardCode != old.PermanentWardCode || profile.PermanentAddressDetail != old.PermanentAddressDetail ||
            profile.TemporaryProvinceCode != old.TemporaryProvinceCode || profile.TemporaryWardCode != old.TemporaryWardCode || profile.TemporaryAddressDetail != old.TemporaryAddressDetail ||
            p.ProvinceCode != old.PermanentProvinceCode || p.WardCode != old.PermanentWardCode || p.AddressDetail != old.PermanentAddressDetail ||
            p.ProvinceName != old.PermanentProvinceName || p.WardName != old.PermanentWardName ||
            t.ProvinceCode != old.TemporaryProvinceCode || t.WardCode != old.TemporaryWardCode || t.AddressDetail != old.TemporaryAddressDetail ||
            t.ProvinceName != old.TemporaryProvinceName || t.WardName != old.TemporaryWardName)
            throw new Exception("Address preservation mismatch; no personal values are logged.");
    }
    var candidates = await db.CandidateApplicants.AsNoTracking().ToArrayAsync();
    if (candidates.Length != beforeCandidates.Length) throw new Exception("Candidate count changed");
    foreach (var old in beforeCandidates)
    {
        var c = candidates.Single(x => x.Id == old.Id); var snapshot = NhatTanHRM.Models.AdministrativeAddressSnapshot.Read(c.AddressSnapshot)!;
        if (c.ProvinceCode != old.ProvinceCode || c.WardCode != old.WardCode || c.Address != old.Address || snapshot.ProvinceName != old.ProvinceName || snapshot.WardName != old.WardName || snapshot.AddressDetail != old.Address)
            throw new Exception("Candidate address preservation mismatch");
    }
    var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
    var tables = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name IN ('Provinces','Wards')").SingleAsync();
    var grants = await db.Database.SqlQueryRaw<long>("SELECT COUNT_BIG(*) AS Value FROM AuthV2RoleGrants").SingleAsync();
    var overrides = await db.Database.SqlQueryRaw<long>("SELECT COUNT_BIG(*) AS Value FROM AuthV2UserOverrides").SingleAsync();
    if (pending.Length != 0 || tables != 0 || grants != beforeGrants || overrides != beforeOverrides || await db.Employees.CountAsync() != beforeEmployees)
        throw new Exception("Migration, counts or permission comparison failed");
    var resultText = JsonSerializer.Serialize(new { Database = db.Database.GetDbConnection().Database, ProfilesBefore = beforeProfiles.Length, ProfilesAfter = after.Length,
        CandidatesBefore = beforeCandidates.Length, CandidatesAfter = candidates.Length, AddressCodesNamesAndDetailsPreserved = true,
        GrantsAndOverridesPreserved = true, PendingMigrations = pending, CatalogTablesRemaining = tables, PersonalValuesExported = false,
        AppliedBySeparateOrdinaryEfCommand = true }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
    await File.WriteAllTextAsync(Path.Combine(output,"live-migration-comparison.json"),resultText);
    Console.WriteLine(resultText);
    return;
}
if (args.Contains("--existing-test-databases"))
{
    var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(db.Database.GetConnectionString()) { InitialCatalog = "master" };
    await using var sql = new Microsoft.Data.SqlClient.SqlConnection(builder.ConnectionString);
    await sql.OpenAsync();
    await using var command = sql.CreateCommand();
    command.CommandText = "SELECT name FROM sys.databases WHERE name LIKE N'HRM[_]AuthorizationV2Test[_]%' AND state=0";
    var names = new List<string>();
    await using (var reader = await command.ExecuteReaderAsync()) while (await reader.ReadAsync()) names.Add(reader.GetString(0));
    foreach (var name in names)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(name,"^HRM_AuthorizationV2Test_[0-9]{8}_[a-f0-9]{8}$")) continue;
        builder.InitialCatalog = name;
        await using var candidate = new Microsoft.Data.SqlClient.SqlConnection(builder.ConnectionString);
        await candidate.OpenAsync();
        await using var history = candidate.CreateCommand();
        history.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE name=N'__EFMigrationsHistory'";
        var entries = new List<string>();
        if (Convert.ToInt32(await history.ExecuteScalarAsync()) > 0)
        {
            history.CommandText = "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId";
            await using var reader = await history.ExecuteReaderAsync();
            while(await reader.ReadAsync()) entries.Add(reader.GetString(0));
        }
        Console.WriteLine(JsonSerializer.Serialize(new { Database = name, AppliedHistoryCount = entries.Count, LastMigration = entries.LastOrDefault(),
            Pending = db.Database.GetMigrations().Except(entries).ToArray(), ReadOnly = true }));
    }
    return;
}
if (args.Contains("--migration-status"))
{
    var deploymentStatus = new { Database = db.Database.GetDbConnection().Database,
        PendingMigrations = (await db.Database.GetPendingMigrationsAsync()).ToArray(),
        EmployeeProfiles = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM EmployeeProfiles").SingleAsync(),
        CatalogTables = await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sys.tables WHERE name IN ('Provinces','Wards')").SingleAsync(),
        ReadOnly = true };
    var text = JsonSerializer.Serialize(deploymentStatus, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
    await File.WriteAllTextAsync(Path.Combine(output, "hrm-deployment-status.json"), text);
    Console.WriteLine(text);
    return;
}
if (args.Contains("--dependencies-only"))
{
    var dependencies = await db.Database.SqlQueryRaw<ModuleDependencyRow>("""
        SELECT DISTINCT o.name AS ObjectName,o.type_desc AS ObjectType FROM sys.objects o
        LEFT JOIN sys.sql_modules m ON m.object_id=o.object_id
        WHERE EXISTS(SELECT 1 FROM sys.sql_expression_dependencies d WHERE d.referencing_id=o.object_id AND
            (d.referenced_id IN (OBJECT_ID(N'Provinces'),OBJECT_ID(N'Wards')) OR d.referenced_entity_name IN (N'Provinces',N'Wards')))
            OR m.definition LIKE N'%Provinces%' OR m.definition LIKE N'%Wards%'
        """).ToArrayAsync();
    await File.WriteAllTextAsync(Path.Combine(output, "sql-module-dependencies.json"), JsonSerializer.Serialize(dependencies));
    Console.WriteLine("SQL modules referencing catalogs: " + dependencies.Length);
    return;
}
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
var watch = Stopwatch.StartNew();
var provinces = await db.Database.SqlQueryRaw<ProvinceRow>("SELECT ProvinceCode, ProvinceName FROM Provinces ORDER BY ProvinceCode").ToArrayAsync();
var wards = await db.Database.SqlQueryRaw<WardRow>("SELECT WardCode, WardName, ProvinceCode FROM Wards ORDER BY WardCode").ToArrayAsync();
watch.Stop();
await File.WriteAllTextAsync(Path.Combine(output, "sql-provinces.json"), JsonSerializer.Serialize(provinces, json));
await File.WriteAllTextAsync(Path.Combine(output, "sql-wards.json"), JsonSerializer.Serialize(wards, json));
var foreignKeys = await db.Database.SqlQueryRaw<ForeignKeyRow>("""
    SELECT f.name AS ForeignKeyName, t.name AS SourceTable, c.name AS SourceColumn,
        rt.name AS TargetTable, rc.name AS TargetColumn
    FROM sys.foreign_keys f JOIN sys.foreign_key_columns fc ON fc.constraint_object_id=f.object_id
    JOIN sys.tables t ON t.object_id=fc.parent_object_id JOIN sys.columns c ON c.object_id=t.object_id AND c.column_id=fc.parent_column_id
    JOIN sys.tables rt ON rt.object_id=fc.referenced_object_id JOIN sys.columns rc ON rc.object_id=rt.object_id AND rc.column_id=fc.referenced_column_id
    WHERE rt.name IN ('Provinces','Wards') ORDER BY t.name,c.name
    """).ToArrayAsync();
var profileCounts = await db.Database.SqlQueryRaw<ProfileCountRow>("""
    SELECT COUNT(*) AS TotalProfiles,
        COALESCE(SUM(CASE WHEN p.PermanentProvinceCode IS NOT NULL AND pp.ProvinceCode IS NULL THEN 1 ELSE 0 END),0) AS MissingPermanentProvince,
        COALESCE(SUM(CASE WHEN p.PermanentWardCode IS NOT NULL AND pw.WardCode IS NULL THEN 1 ELSE 0 END),0) AS MissingPermanentWard,
        COALESCE(SUM(CASE WHEN p.TemporaryProvinceCode IS NOT NULL AND tp.ProvinceCode IS NULL THEN 1 ELSE 0 END),0) AS MissingTemporaryProvince,
        COALESCE(SUM(CASE WHEN p.TemporaryWardCode IS NOT NULL AND tw.WardCode IS NULL THEN 1 ELSE 0 END),0) AS MissingTemporaryWard,
        COALESCE(SUM(CASE WHEN pw.WardCode IS NOT NULL AND (p.PermanentProvinceCode IS NULL OR pw.ProvinceCode<>p.PermanentProvinceCode) THEN 1 ELSE 0 END),0) AS PermanentParentMismatch,
        COALESCE(SUM(CASE WHEN tw.WardCode IS NOT NULL AND (p.TemporaryProvinceCode IS NULL OR tw.ProvinceCode<>p.TemporaryProvinceCode) THEN 1 ELSE 0 END),0) AS TemporaryParentMismatch
    FROM EmployeeProfiles p LEFT JOIN Provinces pp ON pp.ProvinceCode=p.PermanentProvinceCode LEFT JOIN Wards pw ON pw.WardCode=p.PermanentWardCode
    LEFT JOIN Provinces tp ON tp.ProvinceCode=p.TemporaryProvinceCode LEFT JOIN Wards tw ON tw.WardCode=p.TemporaryWardCode
    """).SingleAsync();
var candidateCounts = await db.Database.SqlQueryRaw<CandidateCountRow>("""
    SELECT COUNT(*) AS TotalCandidates,
        COALESCE(SUM(CASE WHEN c.ProvinceCode IS NOT NULL AND p.ProvinceCode IS NULL THEN 1 ELSE 0 END),0) AS MissingProvince,
        COALESCE(SUM(CASE WHEN c.WardCode IS NOT NULL AND w.WardCode IS NULL THEN 1 ELSE 0 END),0) AS MissingWard,
        COALESCE(SUM(CASE WHEN w.WardCode IS NOT NULL AND (c.ProvinceCode IS NULL OR w.ProvinceCode<>c.ProvinceCode) THEN 1 ELSE 0 END),0) AS ParentMismatch
    FROM CandidateApplicants c LEFT JOIN Provinces p ON p.ProvinceCode=c.ProvinceCode LEFT JOIN Wards w ON w.WardCode=c.WardCode
    """).SingleAsync();
var timings = new List<double>();
if (provinces.Length > 0)
    for (var n = 0; n < 20; n++)
    {
        var code = provinces[n % provinces.Length].ProvinceCode;
        var timer = Stopwatch.StartNew();
        _ = await db.Database.SqlQuery<WardRow>($"SELECT WardCode, WardName, ProvinceCode FROM Wards WHERE ProvinceCode={code}").ToListAsync();
        timings.Add(timer.Elapsed.TotalMilliseconds);
    }
var result = new { Database = db.Database.GetDbConnection().Database, ExtractedAt = DateTimeOffset.UtcNow,
    Provinces = provinces.Length, Wards = wards.Length, ForeignKeys = foreignKeys, Profiles = profileCounts, Candidates = candidateCounts,
    CatalogReadMilliseconds = watch.Elapsed.TotalMilliseconds, WardLookupSamples = timings.Count,
    WardLookupMeanMilliseconds = timings.Count == 0 ? 0 : timings.Average(),
    Note = "Read-only SQL export of public catalogs; business records represented by counts only. Baseline is not a production load benchmark." };
await File.WriteAllTextAsync(Path.Combine(output, "sql-inventory.json"), JsonSerializer.Serialize(result, json));
Console.WriteLine(JsonSerializer.Serialize(result, json));

public sealed class ForeignKeyRow { public string ForeignKeyName { get; set; } = ""; public string SourceTable { get; set; } = ""; public string SourceColumn { get; set; } = ""; public string TargetTable { get; set; } = ""; public string TargetColumn { get; set; } = ""; }
public sealed class ProfileCountRow { public int TotalProfiles { get; set; } public int MissingPermanentProvince { get; set; } public int MissingPermanentWard { get; set; } public int MissingTemporaryProvince { get; set; } public int MissingTemporaryWard { get; set; } public int PermanentParentMismatch { get; set; } public int TemporaryParentMismatch { get; set; } }
public sealed class CandidateCountRow { public int TotalCandidates { get; set; } public int MissingProvince { get; set; } public int MissingWard { get; set; } public int ParentMismatch { get; set; } }

public sealed class ProvinceRow { public string ProvinceCode { get; set; } = ""; public string ProvinceName { get; set; } = ""; }
public sealed class WardRow { public string WardCode { get; set; } = ""; public string WardName { get; set; } = ""; public string ProvinceCode { get; set; } = ""; }
public sealed class ModuleDependencyRow { public string ObjectName { get; set; } = ""; public string ObjectType { get; set; } = ""; }
public sealed class LiveProfileAddress
{
    public int EmployeeProfileID { get; set; }
    public string? PermanentProvinceCode { get; set; } public string? PermanentWardCode { get; set; } public string? PermanentAddressDetail { get; set; }
    public string? TemporaryProvinceCode { get; set; } public string? TemporaryWardCode { get; set; } public string? TemporaryAddressDetail { get; set; }
    public string? PermanentProvinceName { get; set; } public string? PermanentWardName { get; set; }
    public string? TemporaryProvinceName { get; set; } public string? TemporaryWardName { get; set; }
}
public sealed class LiveCandidateAddress
{
    public int Id { get; set; } public string? ProvinceCode { get; set; } public string? WardCode { get; set; } public string? Address { get; set; }
    public string? ProvinceName { get; set; } public string? WardName { get; set; }
}
