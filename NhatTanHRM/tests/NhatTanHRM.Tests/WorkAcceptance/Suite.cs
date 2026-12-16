using NhatTanHRM.Tests.Shared;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

namespace NhatTanHRM.Tests.WorkAcceptance;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


var root=Directory.GetCurrentDirectory();
while(!File.Exists(Path.Combine(root,"NhatTanHRM.slnx")))root=Directory.GetParent(root)?.FullName??throw new Exception("Repository not found");
Directory.SetCurrentDirectory(root);
var output=Path.Combine(root,"artifacts/work-acceptance");Directory.CreateDirectory(output);
var prepare=args.Contains("--prepare");
var supplied=Environment.GetEnvironmentVariable("QUANLYNHANSU_INTEGRATION_CONNECTION");
if(prepare){
    // Explicitly invoked for the user's SQL test acceptance; never copy/restore HRM_DB.
    var name="HRM_AuthorizationV2Test_"+DateTime.Now.ToString("yyyyMMdd")+"_"+Guid.NewGuid().ToString("N")[..8];
    IntegrationDatabase.RequireExistingIsolatedDatabase(name);
    await using var master=new SqlConnection("Server=localhost;Database=master;Integrated Security=True;TrustServerCertificate=True");
    await master.OpenAsync();
    await using var create=master.CreateCommand();create.CommandText=$"CREATE DATABASE [{name}]";await create.ExecuteNonQueryAsync();
    supplied=new SqlConnectionStringBuilder(master.ConnectionString){InitialCatalog=name,ApplicationName="HRM Work Acceptance Test"}.ConnectionString;
    await File.WriteAllTextAsync(Path.Combine(output,"test-database.txt"),name);
    await File.WriteAllTextAsync(Path.Combine(output,"connection.local.txt"),supplied);
    // Historical migrations contain retired deployment permits; do not revive those tools.
    // Generate only the current EF schema in this brand-new, isolated test database.
    await using var db=Open(supplied);await db.Database.EnsureCreatedAsync();
    Console.WriteLine("PREPARED "+name+"; current model schema (no historical activation/cleanup)");
    if(args.Contains("--prepare-only"))return;
}
if(string.IsNullOrEmpty(supplied))throw new Exception("Supply QUANLYNHANSU_INTEGRATION_CONNECTION or explicitly use --prepare for a new empty SQL test database.");
IntegrationDatabase.RequireExistingIsolatedDatabase(new SqlConnectionStringBuilder(supplied).InitialCatalog);
if(args.Contains("--upgrade-recurring-test")){
    if(new SqlConnectionStringBuilder(supplied).InitialCatalog!="HRM_AuthorizationV2Test_20261205_396bb67d")throw new Exception("Only the explicitly authorized existing test database may be upgraded.");
    await using var test=Open(supplied);await test.Database.OpenConnectionAsync();
    var sql=test.Database.GetDbConnection().CreateCommand();sql.CommandText="SELECT COUNT(*) FROM sys.columns WHERE object_id=OBJECT_ID('WorkTasks') AND name='RecurringScheduleId'";
    if(Convert.ToInt32(await sql.ExecuteScalarAsync())==0){
        var assembly=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsAssembly>(test);
        var metadata=assembly.Migrations.Single(m=>m.Key.EndsWith("_AddStandaloneRecurringWork"));
        var migration=assembly.CreateMigration(metadata.Value,test.Database.ProviderName!);
        var generator=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>(test);
        await using var tx=await test.Database.BeginTransactionAsync();
        foreach(var command in generator.Generate(migration.UpOperations,test.Model))await test.Database.ExecuteSqlRawAsync(command.CommandText);
        await tx.CommitAsync();Console.WriteLine("Applied recurring migration operations only to the authorized existing test database (EnsureCreated schema).");
    }
    if(args.Contains("--upgrade-only"))return;
}
if(args.Contains("--upgrade-library-test")){
    if(new SqlConnectionStringBuilder(supplied).InitialCatalog!="HRM_AuthorizationV2Test_20261205_396bb67d")throw new Exception("Only the authorized existing fixture database may be upgraded.");
    await using var test=Open(supplied);await test.Database.OpenConnectionAsync();
    await using var sql=test.Database.GetDbConnection().CreateCommand();sql.CommandText="SELECT COUNT(*) FROM sys.tables WHERE name='WorkLibraryTemplates'";
    if(Convert.ToInt32(await sql.ExecuteScalarAsync())==0){
        var assembly=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsAssembly>(test);
        var migration=assembly.CreateMigration(assembly.Migrations.Single(m=>m.Key.EndsWith("_AddWorkTemplateLibrary")).Value,test.Database.ProviderName!);
        var generator=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>(test);
        await using var tx=await test.Database.BeginTransactionAsync();
        foreach(var command in generator.Generate(migration.UpOperations,test.Model))await test.Database.ExecuteSqlRawAsync(command.CommandText);
        await tx.CommitAsync();Console.WriteLine("Applied library migration operations to the authorized existing fixture database only.");
    }
    if(args.Contains("--upgrade-only"))return;
}
if(args.Contains("--upgrade-attendance-closing-test")){
    if(new SqlConnectionStringBuilder(supplied).InitialCatalog!="HRM_AuthorizationV2Test_20261205_396bb67d")throw new Exception("Only the previously authorized existing fixture database may be upgraded.");
    await using var test=Open(supplied);await test.Database.OpenConnectionAsync();
    await using var sql=test.Database.GetDbConnection().CreateCommand();sql.CommandText="SELECT COUNT(*) FROM sys.tables WHERE name='AttendanceClosingPeriods'";
    if(Convert.ToInt32(await sql.ExecuteScalarAsync())==0){
        var assembly=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsAssembly>(test);
        var migration=assembly.CreateMigration(assembly.Migrations.Single(m=>m.Key.EndsWith("_AddAttendanceClosing")).Value,test.Database.ProviderName!);
        var generator=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>(test);
        await using var tx=await test.Database.BeginTransactionAsync();
        foreach(var command in generator.Generate(migration.UpOperations,test.Model))await test.Database.ExecuteSqlRawAsync(command.CommandText);
        await tx.CommitAsync();Console.WriteLine("Applied only AddAttendanceClosing to the authorized existing test database. HRM_DB unchanged.");
    }
    sql.CommandText="SELECT COUNT(*) FROM sys.triggers WHERE name='TR_AttendanceClosingResults_Seal'";
    if(Convert.ToInt32(await sql.ExecuteScalarAsync())==0){
        var assembly=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsAssembly>(test);
        var migration=assembly.CreateMigration(assembly.Migrations.Single(m=>m.Key.EndsWith("_ProtectAttendanceClosingSnapshotInserts")).Value,test.Database.ProviderName!);
        var generator=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrationsSqlGenerator>(test);
        await using var tx=await test.Database.BeginTransactionAsync();
        foreach(var command in generator.Generate(migration.UpOperations,test.Model))await test.Database.ExecuteSqlRawAsync(command.CommandText);
        await tx.CommitAsync();Console.WriteLine("Protected snapshot inserts in the existing authorized test database only.");
    }
    if(args.Contains("--upgrade-only"))return;
}
if(args.Contains("--library-only"))Environment.SetEnvironmentVariable("WORK_LIBRARY_ONLY","1");
if(args.Contains("--attendance-closing-only")) { await AttendanceClosingAcceptance.Run(supplied,output); return; }
if(args.Contains("--account-roles-only"))Environment.SetEnvironmentVariable("ACCOUNT_ROLES_ONLY","1");
if(args.Contains("--recurring-only"))Environment.SetEnvironmentVariable("WORK_RECURRING_ONLY","1");
await WorkAcceptance.Run(supplied,output,args.Contains("--browser-only") || args.Contains("--settings-only") || args.Contains("--enhancements-only"),args.Contains("--settings-only"),args.Contains("--enhancements-only"));

static ApplicationDbContext Open(string connection)=>new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options,new HttpContextAccessor());

    }
}

