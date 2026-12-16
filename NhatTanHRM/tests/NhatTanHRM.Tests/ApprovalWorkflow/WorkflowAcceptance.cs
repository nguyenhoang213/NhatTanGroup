using NhatTanHRM.Tests.Shared;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.Approvals;

public static class WorkflowAcceptance
{
    public static async Task RunAsync(bool serve)
    {
        var output = Path.GetFullPath("artifacts/approval-workflow"); Directory.CreateDirectory(output);
        var connection=Environment.GetEnvironmentVariable("QUANLYNHANSU_INTEGRATION_CONNECTION")??throw new InvalidOperationException("SQL/HTTP acceptance requires an explicitly supplied existing isolated database. No database is created; never use HRM_DB.");
        IntegrationDatabase.RequireExistingIsolatedDatabase(new SqlConnectionStringBuilder(connection).InitialCatalog);
        var reuse = Environment.GetEnvironmentVariable("QUANLYNHANSU_REUSE_FIXTURE") == "1";
        if (reuse && new SqlConnectionStringBuilder(connection).InitialCatalog != "HRM_AuthorizationV2Test_20261205_396bb67d")
            throw new InvalidOperationException("Reuse is restricted to the authorized existing fixture database.");
        await using var f = reuse ? new BusinessFixture(connection) : await BusinessFixture.CreateAsync(connection);
        if (reuse)
        {
            await using var existing = f.Db();
            foreach (var person in await existing.Employees.Where(e => e.EmployeeCode.StartsWith("P4-")).ToArrayAsync()) f.People[person.EmployeeCode[3..]] = person.EmployeeID;
            if (f.People.Count != 5) throw new InvalidOperationException("Unexpected fixture identity set.");
            f.BranchA = await existing.Branches.Where(b => b.BranchCode == "P4-A").Select(b => b.BranchId).SingleAsync();
            f.BranchB = await existing.Branches.Where(b => b.BranchCode == "P4-B").Select(b => b.BranchId).SingleAsync();
            f.LeaveType = await existing.LeaveTypes.Where(t => t.Code == "P4").Select(t => t.Id).SingleAsync();
            var existingGrants = (await existing.AuthV2RoleGrants.Select(g => new { g.RoleId, g.PermissionId }).ToArrayAsync()).Select(g => (g.RoleId, g.PermissionId)).ToHashSet();
            foreach (var role in new[] { "Admin", "Reviewer" })
                foreach (var permission in PermissionCatalogV2.All)
                    if (!existingGrants.Contains((role, permission.Id)))
                        existing.AuthV2RoleGrants.Add(new() { RoleId = role, PermissionId = permission.Id, ActorUserId = "super", UpdatedAt = DateTimeOffset.UtcNow });
            var secondRole = await existing.UserRoles.SingleAsync(r => r.UserId == "second");
            if (secondRole.RoleId != "Reviewer") { existing.UserRoles.Remove(secondRole); await existing.SaveChangesAsync(); existing.UserRoles.Add(new() { UserId = "second", RoleId = "Reviewer" }); }
            var state = await existing.AuthV2PolicyState.SingleAsync(); state.Version++;
            await existing.SaveChangesAsync();
        }
        var checks = new List<string>();
        void Check(string name, bool ok) { if (!ok) throw new Exception("FAIL: " + name); checks.Add(name); Console.WriteLine("PASS: " + name); }
        if (!reuse) await using (var db = f.Db())
        {
            var migrations = db.GetService<IMigrationsAssembly>();
            var id = migrations.Migrations.Keys.Single(key => key.EndsWith("_AddDepartmentApprovalWorkflows"));
            var migration = migrations.CreateMigration(migrations.Migrations[id], db.Database.ProviderName!);
            var sql = db.GetService<IMigrationsSqlGenerator>();
            var systemId = migrations.Migrations.Keys.Single(key => key.EndsWith("_AllowSystemWorkflowReassignment"));
            var systemMigration = migrations.CreateMigration(migrations.Migrations[systemId], db.Database.ProviderName!);
            await using var tx = await db.Database.BeginTransactionAsync();
            foreach (var command in sql.Generate(systemMigration.DownOperations)) await db.Database.ExecuteSqlRawAsync(command.CommandText);
            foreach (var command in sql.Generate(migration.DownOperations)) await db.Database.ExecuteSqlRawAsync(command.CommandText);
            Check("Department migration down restores prior workflow schema on isolated DB", await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.ApprovalWorkflows') AND name=N'DepartmentId'").SingleAsync() == 0);
            var model = db.GetService<IModelRuntimeInitializer>().Initialize(migration.TargetModel, designTime: true);
            foreach (var command in sql.Generate(migration.UpOperations, model)) await db.Database.ExecuteSqlRawAsync(command.CommandText);
            var systemModel = db.GetService<IModelRuntimeInitializer>().Initialize(systemMigration.TargetModel, designTime: true);
            foreach (var command in sql.Generate(systemMigration.UpOperations, systemModel)) await db.Database.ExecuteSqlRawAsync(command.CommandText);
            Check("Both new migrations apply in order from prior schema", await db.Database.SqlQueryRaw<int>("SELECT CONVERT(int,is_nullable) AS [Value] FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.ApprovalActionLogs') AND name=N'ActorEmployeeId'").SingleAsync() == 1);
            Check("Department migration installs enabled target check and restrictive FK", await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.check_constraints WHERE name=N'CK_ApprovalWorkflow_Target' AND is_disabled=0 AND is_not_trusted=0").SingleAsync() == 1 && await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.foreign_keys WHERE name=N'FK_ApprovalWorkflows_Departments_DepartmentId' AND delete_referential_action=0 AND is_disabled=0").SingleAsync() == 1);
            Check("Department migration up installs column and filtered unique index", await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.ApprovalWorkflows') AND name=N'IX_ApprovalWorkflows_BranchId_RequestTypeCode_DepartmentId' AND is_unique=1").SingleAsync() == 1);
            Check("Migration leaves fixture employee and attendance data unchanged", await db.Employees.CountAsync() == 5 && !await db.AttendanceEvents.AnyAsync());
            await tx.CommitAsync();
        }
        await BusinessHttpTests.RunAsync(f, Check);
        await using var host = await BusinessHost.StartAsync(f);
        async Task<string> Send(string user, string url, int expected = 200, HttpContent? body = null, bool csrf = true)
        {
            using var response = await host.Send(user, url, body, csrf);
            var html = await response.Content.ReadAsStringAsync();
            if ((int)response.StatusCode != expected) await File.WriteAllTextAsync(Path.Combine(output, "unexpected-response.html"), html);
            Check($"HTTP {user} {url.Split('?')[0]} => {expected}", (int)response.StatusCode == expected);
            return WebUtility.HtmlDecode(html);
        }
        async Task<T> Service<T>(Func<ApplicationDbContext, ApprovalWorkflowService, Task<T>> action)
        {
            await using var scope = host.App.Services.CreateAsyncScope();
            return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), scope.ServiceProvider.GetRequiredService<ApprovalWorkflowService>());
        }
        await using (var db = f.Db()) Check("Runtime model matches final migration snapshot", !db.Database.HasPendingModelChanges());
        await using (var db = f.Db()) Check("Workflow audit supports system accounts without employee mapping", await db.Database.SqlQueryRaw<int>("SELECT CONVERT(int,is_nullable) AS [Value] FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.ApprovalActionLogs') AND name=N'ActorEmployeeId'").SingleAsync() == 1);
        int department;
        await using (var db = f.Db())
        {
            var d = new Department { DepartmentCode = "WF-DEP-" + Guid.NewGuid().ToString("N")[..8], DepartmentName = "Phòng ban kiểm thử" }; db.Add(d); await db.SaveChangesAsync(); department = d.DepartmentId;
            var employee = await db.Employees.SingleAsync(e => e.EmployeeID == f.People["owner"]); employee.DepartmentID = department; await db.SaveChangesAsync();
        }
        // A permission failure for a later selected type must be visible, with no partial save.
        string configurationBefore;
        await using (var db = f.Db())
        {
            configurationBefore = JsonSerializer.Serialize(await db.ApprovalWorkflows.AsNoTracking()
                .Where(w => w.BranchId == f.BranchA && w.EmployeeId == f.People["owner"])
                .OrderBy(w => w.Id).Select(w => new { w.Id, w.IsActive, w.UpdatedAt }).ToArrayAsync());
            db.AuthV2UserOverrides.Add(new() { UserId = "first", PermissionId = PermissionCatalogV2.Find("ProfileChanges.View")!.Id,
                Effect = OverrideEffectV2.Deny, Reason = "Workflow failure feedback test", ActorUserId = "super", UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await Send("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"),
            ("employeeId", f.People["owner"]), ("requestTypes", "LEAVE"), ("requestTypes", "PROFILE_CHANGE"), ("level1", f.People["first"]), ("level2", f.People["second"])));
        var failedConfiguration = await Send("manager", $"/Branch/Edit/{f.BranchA}?tab=workflow&requestType=LEAVE");
        Check("Multi-type validation failure shows a visible alert with failed request type", failedConfiguration.Contains("role=\"alert\"") &&
            failedConfiguration.Contains("ÄÆ¡n thay Ä‘á»•i thÃ´ng tin cÃ¡ nhÃ¢n") && failedConfiguration.Contains("KhÃ´ng loáº¡i yÃªu cáº§u nÃ o"));
        await using (var db = f.Db())
        {
            Check("Later type failure rolls back every selected type", configurationBefore == JsonSerializer.Serialize(await db.ApprovalWorkflows.AsNoTracking()
                .Where(w => w.BranchId == f.BranchA && w.EmployeeId == f.People["owner"])
                .OrderBy(w => w.Id).Select(w => new { w.Id, w.IsActive, w.UpdatedAt }).ToArrayAsync()));
            db.AuthV2UserOverrides.Remove(await db.AuthV2UserOverrides.SingleAsync(o => o.UserId == "first" && o.PermissionId == PermissionCatalogV2.Find("ProfileChanges.View")!.Id));
            await db.SaveChangesAsync();
        }
        // Real configuration endpoints: multi-type, department, individual override and reset.
        await Send("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"),
            ("departmentId", department), ("requestTypes", "LEAVE"), ("requestTypes", "OVERTIME"), ("level1", f.People["manager"]), ("level2", f.People["second"])));
        var savedConfiguration = await Send("manager", $"/Branch/Edit/{f.BranchA}?tab=workflow&requestType=LEAVE");
        Check("Saved configuration shows success feedback", savedConfiguration.Contains("ÄÃ£ lÆ°u cáº¥u hÃ¬nh quy trÃ¬nh duyá»‡t.") && savedConfiguration.Contains("role=\"status\""));
        await Service(async (db, service) =>
        {
            var resolved = await service.ResolveAsync(f.BranchA, f.People["owner"], "LEAVE", default);
            Check("Department overrides branch default", resolved?.DepartmentId == department && resolved.EmployeeId == null);
            Check("Multiple request types saved atomically", await db.ApprovalWorkflows.CountAsync(w => w.DepartmentId == department && w.IsActive) == 2);
            return true;
        });
        await Send("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"),
            ("employeeId", f.People["owner"]), ("level1", f.People["first"]), ("level2", f.People["second"])));
        await Service(async (db, service) => { Check("Employee overrides department and branch", (await service.ResolveAsync(f.BranchA, f.People["owner"], "LEAVE", default))?.EmployeeId == f.People["owner"]); return true; });
        var panel = await Send("manager", $"/Branch/WorkflowPanel/{f.BranchA}?requestType=LEAVE");
        Check("Actual effective source and department configuration rendered", panel.Contains("PhÃ²ng ban") && panel.Contains("RiÃªng nhÃ¢n viÃªn") && panel.Contains("PhÃ²ng ban kiá»ƒm thá»­"));
        await Send("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"), ("employeeId", f.People["owner"]), ("reset", true)));
        await Service(async (db, service) => { Check("Employee reset inherits department", (await service.ResolveAsync(f.BranchA, f.People["owner"], "LEAVE", default))?.DepartmentId == department); return true; });
        await Send("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"), ("departmentId", department), ("reset", true)));
        await Service(async (db, service) => { var rule = await service.ResolveAsync(f.BranchA, f.People["owner"], "LEAVE", default); Check("Department reset inherits branch", rule is { EmployeeId: null, DepartmentId: null }); return true; });
        await Send("owner", "/Branch/SaveWorkflow", 403, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"), ("level1", f.People["first"]), ("level2", f.People["second"])));
        await Send("manager", "/Branch/SaveWorkflowBulk", 400, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"),
            ("employeeIds", f.People["outsider"]), ("level1", f.People["first"]), ("level2", f.People["second"])));
        await Send("manager", "/Branch/SaveWorkflowBulk", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"),
            ("employeeIds", f.People["owner"]), ("employeeIds", f.People["manager"]), ("level1", f.People["first"]), ("level2", f.People["second"])));
        await using (var db = f.Db()) Check("Bulk config targets only selected branch employees", await db.ApprovalWorkflows.CountAsync(w => w.IsActive && w.EmployeeId != null && w.RequestTypeCode == "LEAVE") == 2);
        // Seed independent pending requests; real HTTP decisions still execute actual services.
        async Task<(int Id, long Instance)> NewRequest(string type, int[] first, int[] second)
        {
            return await Service(async (db, service) =>
            {
                await using var tx = await db.Database.BeginTransactionAsync();
                await service.SaveAsync(f.BranchA, f.People["owner"], type, new(first, second), "manager", default);
                int? workId = null, profileId = null;
                if (type == "PROFILE_CHANGE")
                {
                    var r = new EmployeeChangeRequest { EmployeeID = f.People["owner"], Details = [new() { FieldKey = "FirstName", OldValue = "\"owner\"", NewValue = "\"Workflow final only\"" }] }; db.Add(r); await db.SaveChangesAsync(); profileId = r.RequestID;
                }
                else
                {
                    var r = new WorkRequest { EmployeeId = f.People["owner"], BranchId = f.BranchA, Kind = WorkRequestKind.Leave, LeaveTypeId = f.LeaveType, LeaveUnit = RequestUnit.Day, FullDay = true,
                        StartsAt = DateTime.Today.AddDays(200 + checks.Count), EndsAt = DateTime.Today.AddDays(201 + checks.Count), Status = WorkRequestStatus.Pending, Reason = "Workflow acceptance", EvidencePdf = "%PDF-fixture"u8.ToArray() };
                    db.Add(r); await db.SaveChangesAsync(); workId = r.Id;
                }
                var instance = await service.CreateInstanceAsync(type, f.People["owner"], f.BranchA, department, workId, profileId, default);
                await db.SaveChangesAsync(); await tx.CommitAsync(); return (workId ?? profileId!.Value, instance.Id);
            });
        }
        string Decide(string type) => type == "PROFILE_CHANGE" ? "/EmployeeChangeRequests/Approve" : "/WorkRequests/Decide";
        var one = await NewRequest("LEAVE", [], [f.People["first"], f.People["manager"]]);
        await Send("first", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", one.Id), ("actionName", "approve"), ("quantity", 1)));
        await using (var db = f.Db()) Check("Empty first level goes to mandatory second-level ANY approval", await db.ApprovalInstances.AnyAsync(i => i.Id == one.Instance && i.Status == ApprovalInstanceStatus.Approved) && await db.ApprovalActionLogs.CountAsync(l => l.InstanceId == one.Instance && l.Action == "Approve") == 1);
        var profileOne = await NewRequest("PROFILE_CHANGE", [], [f.People["first"], f.People["manager"]]);
        await Send("first", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", profileOne.Id), ("reviewNote", "Má»™t cáº¥p")));
        await using (var db = f.Db()) Check("Profile skips empty first level and applies change only after second approval", await db.Employees.AnyAsync(e => e.EmployeeID == f.People["owner"] && e.FirstName == "Workflow final only") && await db.ApprovalInstances.AnyAsync(i => i.Id == profileOne.Instance && i.Status == ApprovalInstanceStatus.Approved) && await db.ApprovalActionLogs.CountAsync(l => l.InstanceId == profileOne.Instance && l.Action == "Approve") == 1);
        var profileRejected = await NewRequest("PROFILE_CHANGE", [f.People["first"]], [f.People["second"]]);
        await using (var locked = f.Db())
        {
            await using var tx = await locked.Database.BeginTransactionAsync();
            await locked.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={"profile-change:" + profileRejected.Id}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=0; IF @r<0 THROW 51030, 'Fixture lock failed', 1;");
            await Send("first", "/EmployeeChangeRequests/Approve", 409, BusinessHost.Form(("id", profileRejected.Id), ("reviewNote", "Timeout approval")));
            await Send("first", "/EmployeeChangeRequests/Reject", 409, BusinessHost.Form(("id", profileRejected.Id), ("reviewNote", "Timeout rejection")));
            await using var verify = f.Db();
            Check("Profile lock timeout leaves snapshot and employee unchanged", !await verify.ApprovalActionLogs.AnyAsync(l => l.InstanceId == profileRejected.Instance) && await verify.Employees.AnyAsync(e => e.EmployeeID == f.People["owner"] && e.FirstName == "Workflow final only"));
            await tx.RollbackAsync();
        }
        await using (var db = f.Db()) { var detail = await db.EmployeeChangeRequestDetails.SingleAsync(d => d.RequestID == profileRejected.Id); detail.NewValue = "\"Must not apply rejected profile\""; await db.SaveChangesAsync(); }
        await Send("first", "/EmployeeChangeRequests/Reject", 302, BusinessHost.Form(("id", profileRejected.Id), ("reviewNote", "Tá»« chá»‘i há»“ sÆ¡")));
        await using (var db = f.Db()) Check("Rejected profile skips second level and preserves employee", await db.Employees.AnyAsync(e => e.EmployeeID == f.People["owner"] && e.FirstName == "Workflow final only") && await db.ApprovalInstances.AnyAsync(i => i.Id == profileRejected.Instance && i.Status == ApprovalInstanceStatus.Rejected && i.Steps.Any(s => s.StepOrder == 2 && s.Status == ApprovalStepStatus.Skipped)));
        var rejected = await NewRequest("LEAVE", [f.People["first"], f.People["manager"]], [f.People["second"]]);
        await Send("first", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", rejected.Id), ("actionName", "reject"), ("note", "KhÃ´ng phÃ¹ há»£p")));
        await using (var db = f.Db()) Check("Rejection skips next level and applies no leave quantity", await db.ApprovalInstances.AnyAsync(i => i.Id == rejected.Instance && i.Status == ApprovalInstanceStatus.Rejected && i.Steps.Any(s => s.StepOrder == 2 && s.Status == ApprovalStepStatus.Skipped)) && await db.WorkRequests.AnyAsync(r => r.Id == rejected.Id && r.LeaveQuantity == null));
        await Send("first", "/ApprovalInbox/Index?queue=rejected");
        await Send("first", "/ApprovalInbox/Index?queue=approved");
        var pending = await NewRequest("LEAVE", [f.People["first"]], [f.People["second"]]);
        await using (var locked = f.Db())
        {
            await using var tx = await locked.Database.BeginTransactionAsync();
            await locked.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={"work-request:" + pending.Id}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=0; IF @r<0 THROW 51030, 'Fixture lock failed', 1;");
            await Send("first", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", pending.Id), ("actionName", "approve"), ("quantity", 1)));
            await using var verify = f.Db();
            Check("Lock timeout preserves pending request and emits no decision", !await verify.ApprovalActionLogs.AnyAsync(l => l.InstanceId == pending.Instance) && await verify.WorkRequests.AnyAsync(r => r.Id == pending.Id && r.Status == WorkRequestStatus.Pending));
            await tx.RollbackAsync();
        }
        await Send("outsider", $"/WorkRequests/Details/{pending.Id}", 403);
        await Send("owner", "/WorkRequests/Decide", 403, BusinessHost.Form(("id", pending.Id), ("actionName", "approve")));
        await Send("second", "/WorkRequests/Decide", 403, BusinessHost.Form(("id", pending.Id), ("actionName", "approve")));
        await Send("first", "/WorkRequests/Decide", 400, BusinessHost.Form(("id", pending.Id), ("actionName", "approve")), csrf: false);
        await Send("manager", "/ApprovalInbox/Reassign", 302, BusinessHost.Form(("instanceId", pending.Instance), ("oldEmployeeId", f.People["first"]), ("newEmployeeId", f.People["manager"]), ("reason", "Thay ngÆ°á»i váº¯ng máº·t")));
        await Send("first", "/WorkRequests/Decide", 403, BusinessHost.Form(("id", pending.Id), ("actionName", "approve")));
        await using (var db = f.Db()) Check("Reassign records audit and exact current snapshot", await db.ApprovalActionLogs.AnyAsync(l => l.InstanceId == pending.Instance && l.Action == "Reassign") && await db.Set<ApprovalInstanceApprover>().AnyAsync(a => a.InstanceStep.InstanceId == pending.Instance && a.UserId == "manager"));
        var timeline = await Send("manager", $"/WorkRequests/Details/{pending.Id}");
        Check("Timeline includes reassignment reason and Vietnamese level status", timeline.Contains("Thay ngÆ°á»i váº¯ng máº·t") && timeline.Contains("Chá» duyá»‡t") && timeline.Contains("Cáº¥p 2"));
        await Send("outsider", "/ApprovalInbox/Reassign", 403, BusinessHost.Form(("instanceId", pending.Instance), ("oldEmployeeId", f.People["manager"]), ("newEmployeeId", f.People["first"]), ("reason", "forged")));
        var systemTransfer = await NewRequest("LEAVE", [], [f.People["first"]]);
        await Send("super", "/ApprovalInbox/Reassign", 302, BusinessHost.Form(("instanceId", systemTransfer.Instance), ("oldEmployeeId", f.People["first"]), ("newEmployeeId", f.People["manager"]), ("reason", "Quáº£n trá»‹ chuyá»ƒn ngÆ°á»i duyá»‡t")));
        await using (var db = f.Db()) Check("SuperAdmin can reassign without inventing employee identity", await db.ApprovalActionLogs.AnyAsync(l => l.InstanceId == systemTransfer.Instance && l.Action == "Reassign" && l.ActorUserId == "super" && l.ActorEmployeeId == null));
        // Independent connections + HTTP requests race at the first level. First decision wins.
        foreach (var profile in new[] { false, true })
        {
            var type = profile ? "PROFILE_CHANGE" : "LEAVE";
            var race = await NewRequest(type, [f.People["first"], f.People["manager"]], [f.People["second"]]);
            await using (var a = f.Db()) await using (var b = f.Db())
            {
                await a.Database.OpenConnectionAsync(); await b.Database.OpenConnectionAsync();
                Check("Race fixture has independent SQL connections " + type, a.Database.GetDbConnection() != b.Database.GetDbConnection());
            }
            var bodies = new[] { BusinessHost.Form(("id", race.Id), ("actionName", "approve"), ("quantity", 1), ("reviewNote", "ok")), BusinessHost.Form(("id", race.Id), ("actionName", "approve"), ("quantity", 1), ("reviewNote", "ok")) };
            var responses = await Task.WhenAll(host.Send("first", Decide(type), bodies[0]), host.Send("manager", Decide(type), bodies[1]));
            Check("Concurrent HTTP handlers finish safely " + type, responses.All(r => r.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Forbidden));
            foreach (var r in responses) r.Dispose();
            await using (var db = f.Db()) Check("Concurrent same-level approvals advance once " + type, await db.ApprovalActionLogs.CountAsync(l => l.InstanceId == race.Instance && l.Action == "Approve") == 1 && await db.ApprovalInstances.AnyAsync(i => i.Id == race.Instance && i.CurrentStep == 2 && i.Status == ApprovalInstanceStatus.Pending));
            await Send("second", Decide(type), 302, BusinessHost.Form(("id", race.Id), ("actionName", "approve"), ("quantity", 1), ("reviewNote", "final")));
        }
        // Flag changes control only new requests; existing snapshots must survive.
        host.App.Configuration["ApprovalWorkflow:Enabled:LEAVE"] = "false";
        await Send("manager", "/WorkRequests/Decide", 302, BusinessHost.Form(("id", pending.Id), ("actionName", "approve"), ("quantity", 1)));
        await using (var db = f.Db()) Check("Disabling new snapshots cannot bypass existing second level", await db.ApprovalInstances.AnyAsync(i => i.Id == pending.Instance && i.CurrentStep == 2 && i.Status == ApprovalInstanceStatus.Pending) && await db.WorkRequests.AnyAsync(r => r.Id == pending.Id && r.Status == WorkRequestStatus.Pending));
        host.App.Configuration["ApprovalWorkflow:Enabled:LEAVE"] = "true";
        await Send("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "LEAVE"),
            ("employeeId", f.People["owner"]), ("level1", f.People["manager"]), ("level2", f.People["second"])));
        await using (var db = f.Db()) Check("Configuration changes cannot alter an existing request snapshot", await db.ApprovalInstances.AnyAsync(i => i.Id == pending.Instance && i.TotalSteps == 2 && i.Steps.Any(s => s.StepOrder == 2 && s.Approvers.Any(a => a.UserId == "second"))));
        var mixedRace = await NewRequest("LEAVE", [f.People["first"], f.People["manager"]], [f.People["second"]]);
        var mixedResponses = await Task.WhenAll(
            host.Send("first", "/WorkRequests/Decide", BusinessHost.Form(("id", mixedRace.Id), ("actionName", "approve"), ("quantity", 1))),
            host.Send("manager", "/WorkRequests/Decide", BusinessHost.Form(("id", mixedRace.Id), ("actionName", "reject"), ("note", "Concurrent rejection"))));
        Check("Concurrent approve/reject HTTP responses are controlled", mixedResponses.All(r => r.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Forbidden));
        foreach (var response in mixedResponses) response.Dispose();
        await using (var db = f.Db()) Check("Concurrent approve/reject produces one decision without final business effect", await db.ApprovalActionLogs.CountAsync(l => l.InstanceId == mixedRace.Instance && l.StepOrder == 1) == 1 && await db.WorkRequests.AnyAsync(r => r.Id == mixedRace.Id && r.LeaveQuantity == null));
        var reassignRace = await NewRequest("LEAVE", [f.People["first"]], [f.People["second"]]);
        var transferResponses = await Task.WhenAll(
            host.Send("first", "/WorkRequests/Decide", BusinessHost.Form(("id", reassignRace.Id), ("actionName", "approve"), ("quantity", 1))),
            host.Send("super", "/ApprovalInbox/Reassign", BusinessHost.Form(("instanceId", reassignRace.Instance), ("oldEmployeeId", f.People["first"]), ("newEmployeeId", f.People["manager"]), ("reason", "Concurrent transfer"))));
        Check("Concurrent approval/reassignment never returns server error", transferResponses.All(r => r.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Forbidden or HttpStatusCode.Conflict));
        foreach (var response in transferResponses) response.Dispose();
        await using (var db = f.Db()) Check("Approval/reassignment race has one winning action", await db.ApprovalActionLogs.CountAsync(l => l.InstanceId == reassignRace.Instance) == 1 && await db.WorkRequests.AnyAsync(r => r.Id == reassignRace.Id && r.Status == WorkRequestStatus.Pending));
        // The profile request is submitted through its actual multipart MVC action.
        await Send("manager", "/Branch/SaveWorkflow", 302, BusinessHost.Form(("id", f.BranchA), ("requestType", "PROFILE_CHANGE"),
            ("employeeId", f.People["owner"]), ("level1", f.People["first"]), ("level2", f.People["second"])));
        int fileRequest; string pendingPath;
        using (var form = new MultipartFormDataContent())
        {
            form.Add(new StringContent("Synthetic"), "Employee.LastName");
            form.Add(new StringContent("Workflow multipart profile"), "Employee.FirstName");
            form.Add(new StringContent("TÃ i liá»‡u kiá»ƒm thá»­"), "NewDocuments[0].DocumentName");
            form.Add(new StringContent("Test"), "NewDocuments[0].DocumentType");
            var pdf = new ByteArrayContent("%PDF-1.4 workflow test document"u8.ToArray()); pdf.Headers.ContentType = new("application/pdf");
            form.Add(pdf, "NewDocuments[0].File", "workflow.pdf");
            await Send("owner", "/MyProfile/RequestChange", 302, form);
        }
        await using (var db = f.Db())
        {
            var request = await db.EmployeeChangeRequests.Include(r => r.Details).OrderByDescending(r => r.RequestID).FirstAsync(); fileRequest = request.RequestID;
            using var json = JsonDocument.Parse(request.Details.Single(d => d.FieldKey == "Document.Add").NewValue!); pendingPath = json.RootElement.GetProperty("FilePath").GetString()!;
            Check("Profile multipart submission snapshots two levels", await db.ApprovalInstances.AnyAsync(i => i.EmployeeChangeRequestId == fileRequest && i.TotalSteps == 2));
        }
        await Send("first", pendingPath);
        await Send("outsider", pendingPath, 404);
        var ownerProfile = await Send("owner", $"/MyProfile/RequestDetails/{fileRequest}");
        Check("Profile requester sees snapshot timeline and both levels", ownerProfile.Contains("Tiáº¿n Ä‘á»™ duyá»‡t") && ownerProfile.Contains("Cáº¥p 1") && ownerProfile.Contains("Cáº¥p 2"));
        await Send("first", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", fileRequest), ("reviewNote", "Cáº¥p má»™t")));
        await using (var db = f.Db()) Check("Profile first level retains pending file without publishing document", File.Exists(Path.Combine(f.Root, "wwwroot", pendingPath.TrimStart('/'))) && !await db.EmployeeDocuments.AnyAsync(d => d.FileName == "workflow.pdf"));
        await Send("second", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", fileRequest), ("reviewNote", "Cáº¥p cuá»‘i")));
        await using (var db = f.Db()) Check("Profile final level moves file and applies employee/document once", !File.Exists(Path.Combine(f.Root, "wwwroot", pendingPath.TrimStart('/'))) && await db.EmployeeDocuments.CountAsync(d => d.FileName == "workflow.pdf") == 1 && await db.Employees.AnyAsync(e => e.EmployeeID == f.People["owner"] && e.FirstName == "Workflow multipart profile"));
        await Send("second", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", fileRequest)));
        await using (var db = f.Db()) Check("Replayed final profile approval cannot duplicate physical document", await db.EmployeeDocuments.CountAsync(d => d.FileName == "workflow.pdf") == 1);
        // Failure after moving a file must restore it and roll back both the workflow and profile.
        var failed = await NewRequest("PROFILE_CHANGE", [f.People["first"]], [f.People["second"]]);
        var rollbackPath = $"/uploads/pending-employee-documents/{f.People["owner"]}/rollback.pdf";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(f.Root, "wwwroot", rollbackPath.TrimStart('/')))!);
        await File.WriteAllTextAsync(Path.Combine(f.Root, "wwwroot", rollbackPath.TrimStart('/')), "%PDF-rollback");
        await using (var db = f.Db())
        {
            db.EmployeeChangeRequestDetails.Add(new() { RequestID = failed.Id, FieldKey = "Document.Add", NewValue = JsonSerializer.Serialize(new { StoredFileName = "rollback.pdf", FilePath = rollbackPath, DocumentName = "rollback", FileName = "rollback.pdf" }) });
            await db.SaveChangesAsync();
            db.EmployeeChangeRequestDetails.Add(new() { RequestID = failed.Id, FieldKey = "UnsupportedFixtureField", NewValue = "null" }); await db.SaveChangesAsync();
        }
        await Send("first", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", failed.Id)));
        await Send("second", "/EmployeeChangeRequests/Approve", 302, BusinessHost.Form(("id", failed.Id)));
        await using (var db = f.Db()) Check("Failed final profile apply restores moved file and rolls back step/action", File.Exists(Path.Combine(f.Root, "wwwroot", rollbackPath.TrimStart('/'))) && await db.ApprovalInstances.AnyAsync(i => i.Id == failed.Instance && i.Status == ApprovalInstanceStatus.Pending && i.CurrentStep == 2) && !await db.EmployeeDocuments.AnyAsync(d => d.FileName == "rollback.pdf") && await db.ApprovalActionLogs.CountAsync(l => l.InstanceId == failed.Instance && l.Action == "Approve") == 1);
        await using (var db = f.Db()) Check("No duplicate notification event per user", !await db.Notifications.GroupBy(n => new { n.UserId, n.EventKey }).AnyAsync(g => g.Count() > 1));
        var branchHtml = await Send("manager", $"/Branch/Edit/{f.BranchA}?tab=workflow");
        Check("Branch three tabs and versioned workflow script", branchHtml.Contains("ThÃ´ng tin chung") && branchHtml.Contains("NhÃ¢n viÃªn") && branchHtml.Contains("Quy trÃ¬nh duyá»‡t") && branchHtml.Contains("branch-workflow.js?v="));
        await WorkflowLifecycleAcceptance.RunAsync(f, host, Check);
        await WorkflowMigrationAcceptance.RunAsync(f, Check);
        await WorkflowInboxAcceptance.RunAsync(f, host, Check);
        await File.WriteAllTextAsync(Path.Combine(output, "acceptance.json"), JsonSerializer.Serialize(new { VerifiedAt = DateTimeOffset.UtcNow, Database = f.Database, FixtureRoot = f.Root, Checks = checks, Passed = checks.Count, ProductionDatabaseAccessed = false, WorkerStarted = false }));
        Console.WriteLine("WORKFLOW_ACCEPTANCE_PASS=" + checks.Count);
        if (serve)
        {
            await File.WriteAllTextAsync(Path.Combine(output, "preview.json"), JsonSerializer.Serialize(new { Url = host.Client.BaseAddress!.ToString(), Database = f.Database, BranchId = f.BranchA, PendingId = pending.Id }));
            Console.WriteLine("WORKFLOW_PREVIEW_READY=" + host.Client.BaseAddress);
            await Task.Delay(Timeout.Infinite);
        }
    }
}

