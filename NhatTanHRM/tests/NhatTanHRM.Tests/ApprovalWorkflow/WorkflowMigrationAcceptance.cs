using NhatTanHRM.Tests.Shared;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NhatTanHRM.Models;

namespace NhatTanHRM.Tests.Approvals;

internal static class WorkflowMigrationAcceptance
{
    public static async Task RunAsync(BusinessFixture f, Action<string, bool> check)
    {
        await using var db = f.Db();
        var assembly = db.GetService<IMigrationsAssembly>();
        var id = assembly.Migrations.Keys.Single(k => k.EndsWith("_AllowSystemWorkflowReassignment"));
        var migration = assembly.CreateMigration(assembly.Migrations[id], db.Database.ProviderName!);
        var generator = db.GetService<IMigrationsSqlGenerator>();
        var model = db.GetService<IModelRuntimeInitializer>().Initialize(migration.TargetModel, designTime: true);
        // All DDL and probe data stay on the allowlisted fixture and are rolled back.
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            await db.ApprovalActionLogs.Where(l => l.ActorEmployeeId == null).ExecuteDeleteAsync();
            foreach (var command in generator.Generate(migration.DownOperations)) await db.Database.ExecuteSqlRawAsync(command.CommandText);
            check("System audit migration Down restores NOT NULL", await db.Database.SqlQueryRaw<int>("SELECT CONVERT(int,is_nullable) AS [Value] FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.ApprovalActionLogs') AND name=N'ActorEmployeeId'").SingleAsync() == 0);
            foreach (var command in generator.Generate(migration.UpOperations, model)) await db.Database.ExecuteSqlRawAsync(command.CommandText);
            check("System audit migration Up restores nullable column", await db.Database.SqlQueryRaw<int>("SELECT CONVERT(int,is_nullable) AS [Value] FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.ApprovalActionLogs') AND name=N'ActorEmployeeId'").SingleAsync() == 1);
            await tx.RollbackAsync();
        }
        // A real system-account log must prevent destructive downgrade.
        var systemLog = await db.ApprovalActionLogs.AsNoTracking().FirstAsync(l => l.ActorEmployeeId == null);
        var blocked = false;
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            try { foreach (var command in generator.Generate(migration.DownOperations)) await db.Database.ExecuteSqlRawAsync(command.CommandText); }
            catch (SqlException e) when (e.Number == 51031) { blocked = true; }
            await tx.RollbackAsync();
        }
        check("System audit migration Down refuses existing system-account audit", blocked);
        check("Blocked downgrade preserves system-account audit", await db.ApprovalActionLogs.AnyAsync(l => l.Id == systemLog.Id && l.ActorEmployeeId == null));
        var department = await db.Departments.Select(d => d.DepartmentId).FirstAsync();
        ApprovalWorkflow Rule(int? employee = null, int? targetDepartment = null, bool active = true) => new()
        {
            BranchId = f.BranchA, RequestTypeCode = "MIGRATION_PROBE", EmployeeId = employee,
            DepartmentId = targetDepartment, IsActive = active, CreatedBy = "manager", UpdatedBy = "manager"
        };
        async Task Reject(string name, int[] errors, params ApprovalWorkflow[] rules)
        {
            await using var probe = f.Db();
            await using var tx = await probe.Database.BeginTransactionAsync();
            var rejected = false;
            try { probe.AddRange(rules); await probe.SaveChangesAsync(); }
            catch (DbUpdateException error) when (error.InnerException is SqlException sql && errors.Contains(sql.Number)) { rejected = true; }
            await tx.RollbackAsync();
            check(name, rejected);
        }
        await Reject("Department migration enforces unique active branch default", [2601, 2627], Rule(), Rule());
        await Reject("Department migration enforces unique active department default", [2601, 2627], Rule(targetDepartment: department), Rule(targetDepartment: department));
        await Reject("Department migration preserves unique active employee override", [2601, 2627], Rule(f.People["owner"]), Rule(f.People["owner"]));
        await Reject("Department migration rejects combined employee and department target", [547], Rule(f.People["owner"], department));
        await Reject("Department migration rejects missing department FK", [547], Rule(targetDepartment: int.MaxValue));
        await using (var probe = f.Db())
        {
            await using var tx = await probe.Database.BeginTransactionAsync();
            probe.AddRange(Rule(), Rule(targetDepartment: department), Rule(f.People["owner"]), Rule(active: false), Rule(active: false));
            await probe.SaveChangesAsync();
            check("Department migration allows three target sources and inactive history together", await probe.ApprovalWorkflows.CountAsync(w => w.RequestTypeCode == "MIGRATION_PROBE") == 5);
            await tx.RollbackAsync();
        }
    }
}
