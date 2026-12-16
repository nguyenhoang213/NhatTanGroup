using NhatTanHRM.Tests.Shared;
using System.Net;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Approvals;

internal static class SidebarCrudRegression
{
public static async Task RunAsync(string connection,string output)
{
var checks = new List<string>();
void Check(string name, bool condition) { if (!condition) throw new Exception("FAIL: " + name); checks.Add(name); Console.WriteLine("PASS: " + name); }
await using var fixture = await BusinessFixture.CreateAsync(connection);
await using var host = await BusinessHost.StartAsync(fixture);
async Task<(string Html, string? Location)> Send(string user, string url, int expected, HttpContent? content = null, bool csrf = true)
{
    using var response = await host.Send(user, url, content, csrf);
    var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    if ((int)response.StatusCode != expected) Console.WriteLine(html[..Math.Min(html.Length, 1500)]);
    Check($"HTTP {user} {url} => {expected}", (int)response.StatusCode == expected);
    return (html, response.Headers.Location?.ToString());
}
async Task<long> Version() { await using var db = fixture.Db(); return await db.AuthV2PolicyState.Select(s => s.Version).SingleAsync(); }
async Task<int> Audits() { await using var db = fixture.Db(); return await db.AuthV2AuditLogs.CountAsync(); }
FormUrlEncodedContent Definition(long version, string name = "Nhóm thử V2", bool active = true, string reason = "Synthetic phase 6") =>
    BusinessHost.Form(("PolicyVersion", version), ("Name", name), ("Description", "Nhóm dữ liệu tổng hợp"), ("Active", active), ("Reason", reason));
async Task<SidebarPreviewV2> Menu(string user)
{
    await using var db = fixture.Db();
    return (await new SidebarServiceV2(db).BuildAsync(user))!;
}
static SidebarItemV2[] Items(SidebarPreviewV2 menu) => menu.Sections.SelectMany(s => s.Groups).SelectMany(g => g.Items).ToArray();
Check("Business registry unchanged at 207 declarations", EndpointRegistryV2.All.Count == 207 && EndpointRegistryV2.DiscoverMvcDeclarations().Length == 207);
Check("Unique menu keys", SidebarServiceV2.Entries.Select(e => e.Key).Distinct().Count() == SidebarServiceV2.Entries.Count);
Check("No duplicated destinations including personal/review mode", SidebarServiceV2.Entries.Select(e => e.Route).Distinct().Count() == SidebarServiceV2.Entries.Count);
foreach (var entry in SidebarServiceV2.Entries.Where(e => !e.System))
    Check("Registry GET route: " + entry.Key, new[] { entry.Route, entry.CreateFallback }.OfType<SidebarRouteV2>().All(r => EndpointRegistryV2.Find(r.Controller, r.Action, "GET") is not null));

foreach (var url in new[] { "/AuthorizationV2/Sidebar/owner", "/AuthorizationV2/CreateRole", "/AuthorizationV2/EditRole/Employee" })
{
    await Send("", url, 401); await Send("owner", url, 403); await Send("manager", url, 403); await Send("super", url, 200);
}
var superMenu = await Menu("super");
Check("SuperAdmin sees exactly three nonempty areas", superMenu.Sections.Select(s => s.Key).SequenceEqual(new[] { "personal", "management", "system" }) && superMenu.Sections.All(s => s.Groups.All(g => g.Items.Count > 0)));
Check("Account CRUD belongs to management only", superMenu.Sections.Single(s => s.Key == "management").Groups.SelectMany(g => g.Items).Any(i => i.Key == "accounts") && !superMenu.Sections.Single(s => s.Key == "system").Groups.SelectMany(g => g.Items).Any(i => i.Key == "accounts"));
Check("System navigation only V2 configuration and Admin; no duplicate legacy permission pages", superMenu.Sections.Single(s => s.Key == "system").Groups.SelectMany(g => g.Items).All(i => i.Route.Controller is "AuthorizationV2" or "Admin"));
Check("Ordinary account never sees system administration", (await Menu("owner")).Sections.All(s => s.Key != "system"));
Check("Legacy sidebar has been removed", !File.Exists("src/NhatTanHRM.Web/Views/Shared/_Sidebar.cshtml"));
var v = await Version(); var a = await Audits();
await Send("super", "/AuthorizationV2/EditRole", 400);
await Send("super", "/AuthorizationV2/EditRole", 400, Definition(v));
await Send("super", "/AuthorizationV2/DeleteRole", 400, BusinessHost.Form(("PolicyVersion", v), ("Reason", "Missing ID")));
await Send("super", "/AuthorizationV2/CreateRole", 400, Definition(v), false);
await Send("manager", "/AuthorizationV2/CreateRole", 403, Definition(v));
await Send("super", "/AuthorizationV2/CreateRole", 400, Definition(v, "superadmin"));
await Send("super", "/AuthorizationV2/CreateRole", 400, Definition(v, reason: ""));
Check("Rejected role writes leave audit/version unchanged", await Version() == v && await Audits() == a);
var created = await Send("super", "/AuthorizationV2/CreateRole", 302, BusinessHost.Form(("PolicyVersion", v), ("Name", "Nhóm thử V2"), ("Active", true), ("Description", ""), ("Reason", "Empty description allowed")));
var roleId = created.Location!.Split('/').Last();
await using (var db = fixture.Db())
{
    Check("Create persists role metadata without granting legacy or V2 permissions", await db.Roles.AnyAsync(r => r.Id == roleId && r.NormalizedName == "NHÓM THỬ V2") && await db.RoleMetadata.AnyAsync(r => r.RoleId == roleId && r.IsActive) && !await db.AuthV2RoleGrants.AnyAsync(r => r.RoleId == roleId));
}
Check("Create audited once and versioned once", await Version() == v + 1 && await Audits() == a + 1);
await Send("super", "/AuthorizationV2/CreateRole", 400, Definition(await Version()));
await Send("super", "/AuthorizationV2/EditRole/" + roleId, 409, Definition(v, "Tên lỗi thời"));
v = await Version(); a = await Audits();
await Send("super", "/AuthorizationV2/EditRole/" + roleId, 302, Definition(v, "Nhóm đã sửa", false));
await using (var db = fixture.Db()) Check("Edit updates name/normalization/activity together", await db.Roles.AnyAsync(r => r.Id == roleId && r.Name == "Nhóm đã sửa") && await db.RoleMetadata.AnyAsync(r => r.RoleId == roleId && !r.IsActive));
Check("Edit writes one audit/version", await Version() == v + 1 && await Audits() == a + 1);
await Send("super", "/AuthorizationV2/EditRole/SuperAdmin", 400, Definition(await Version(), "Forged"));
await Send("super", "/AuthorizationV2/DeleteRole/SuperAdmin", 400, BusinessHost.Form(("PolicyVersion", await Version()), ("Reason", "protected")));
await Send("super", "/AuthorizationV2/DeleteRole/Employee", 400, BusinessHost.Form(("PolicyVersion", await Version()), ("Reason", "has members")));
var protectedPage = await Send("super", "/AuthorizationV2/EditRole/SuperAdmin", 200);
Check("SuperAdmin definition disables save and delete", !protectedPage.Html.Contains(">Lưu nhóm vai trò<") && protectedPage.Html.Contains("SuperAdmin được bảo vệ"));
await Send("super", "/AuthorizationV2/Role/" + roleId, 302, BusinessHost.Form(("PolicyVersion", await Version()), ("Reason", "Synthetic grants"), ("Codes", "Employees.Create")));
v = await Version(); a = await Audits();
await Send("super", "/AuthorizationV2/DeleteRole/" + roleId, 302, BusinessHost.Form(("PolicyVersion", v), ("Reason", "Synthetic delete")));
await using (var db = fixture.Db())
{
    Check("Delete removes unused role metadata and V2 grants", !await db.Roles.AnyAsync(r => r.Id == roleId) && !await db.RoleMetadata.AnyAsync(r => r.RoleId == roleId) && !await db.AuthV2RoleGrants.AnyAsync(r => r.RoleId == roleId));
    var audit = await db.AuthV2AuditLogs.OrderByDescending(l => l.Id).FirstAsync();
    Check("Delete retains before snapshot and audit target", audit.EntityKey == "RoleDefinition:" + roleId && audit.BeforeJson!.Contains("Permissions") && audit.AfterJson.Contains("Deleted"));
}
Check("Delete audited once and versioned once", await Version() == v + 1 && await Audits() == a + 1);
await Send("super", "/AuthorizationV2/EditRole/" + roleId, 404);
var retained = await Send("super", "/AuthorizationV2/CreateRole", 302, Definition(await Version(), "Nhóm còn cấu hình cũ"));
var retainedId = retained.Location!.Split('/').Last();
await using (var db = fixture.Db())
{
    db.RoleClaims.Add(new Microsoft.AspNetCore.Identity.IdentityRoleClaim<string> { RoleId=retainedId, ClaimType="retention-test", ClaimValue="keep" }); await db.SaveChangesAsync();
}
v = await Version(); a = await Audits();
await Send("super", "/AuthorizationV2/DeleteRole/" + retainedId, 400, BusinessHost.Form(("PolicyVersion", v), ("Reason", "Identity claims must survive")));
await using (var db = fixture.Db()) Check("Retained Identity role claim and empty role survive rejected delete", await db.Roles.AnyAsync(r => r.Id == retainedId) && await db.RoleClaims.AnyAsync(s => s.RoleId == retainedId));
Check("Rejected delete has no audit/version side effects", await Version() == v && await Audits() == a);

// Configure only synthetic owner: remove default contribution and role grants to isolate effective sources.
await using (var db = fixture.Db())
{
    db.DefaultPermissions.RemoveRange(db.DefaultPermissions);
    db.AuthV2RoleGrants.RemoveRange(db.AuthV2RoleGrants.Where(g => g.RoleId == "Employee"));
    db.AuthV2UserOverrides.RemoveRange(db.AuthV2UserOverrides.Where(o => o.UserId == "owner"));
    var config = new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db)));
    await db.SaveChangesAsync();
}
var empty = await Menu("owner");
Check("All denied removes every item, group and area", empty.Sections.Count == 0);
await using (var db = fixture.Db())
{
    var config = new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db)));
    await config.SetRoleGrantsAsync("super", "Employee", ["Employees.Create", "PersonalSchedule.View", "Leave.View", "Leave.Approve"], "Isolated sidebar fixtures");
}
var partial = await Menu("owner");
Check("Create without View uses real GET create without silently granting View", Items(partial).Single(i => i.Key == "employees").Route.Action == "Create");
Check("No assignment hides approval queue even with review permissions", Items(partial).All(i => i.Key != "approval-inbox"));
Check("Personal permission maps to owner navigation", Items(partial).Any(i => i.Key == "my-schedule"));
long assignedInstance;
await using (var db = fixture.Db())
{
    var request = new WorkRequest { Kind = WorkRequestKind.Leave, Status = WorkRequestStatus.Pending,
        EmployeeId = fixture.People["outsider"], BranchId = fixture.BranchB, LeaveTypeId = fixture.LeaveType,
        StartsAt = new DateTime(2026, 12, 15), EndsAt = new DateTime(2026, 12, 16), Reason = "Synthetic sidebar assignment" };
    var workflow = new ApprovalWorkflow { BranchId = fixture.BranchB, RequestTypeCode = ApprovalRequestTypes.Leave,
        CreatedBy = "super", UpdatedBy = "super" };
    var instance = new ApprovalInstance { Workflow = workflow, WorkRequest = request, RequestTypeCode = ApprovalRequestTypes.Leave,
        RequesterEmployeeId = fixture.People["outsider"], BranchId = fixture.BranchB, CurrentStep = 1, TotalSteps = 2,
        Steps = [new() { StepOrder = 1, Status = ApprovalStepStatus.Pending,
            Approvers = [new() { UserId = "owner", EmployeeId = fixture.People["owner"] }] },
            new() { StepOrder = 2, Status = ApprovalStepStatus.Waiting,
                Approvers = [new() { UserId = "second", EmployeeId = fixture.People["second"] }] }] };
    db.Add(instance); await db.SaveChangesAsync(); assignedInstance = instance.Id;
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetScopeAsync("super", "owner", DataScopeV2.OwnBranch, [], "Cross branch assigned menu");
}
Check("Current cross-branch assignment opens exact queue with effective permissions", Items(await Menu("owner")).Any(i => i.Key == "approval-inbox"));
await using (var db = fixture.Db())
{
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetOverridesAsync("super", "owner", new Dictionary<string, OverrideEffectV2> { ["Leave.View"] = OverrideEffectV2.Deny }, "Deny assigned read");
}
Check("Assignment cannot bypass User Deny on required View", Items(await Menu("owner")).All(i => i.Key != "approval-inbox"));
await using (var db = fixture.Db())
{
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetOverridesAsync("super", "owner", new Dictionary<string, OverrideEffectV2>(), "Restore assigned read");
    var instance = await db.ApprovalInstances.Include(i => i.Steps).SingleAsync(i => i.Id == assignedInstance);
    instance.CurrentStep = 2; instance.Steps.Single(s => s.StepOrder == 1).Status = ApprovalStepStatus.Approved;
    instance.Steps.Single(s => s.StepOrder == 2).Status = ApprovalStepStatus.Pending; await db.SaveChangesAsync();
}
Check("Historical assignment does not expose current approval queue", Items(await Menu("owner")).All(i => i.Key != "approval-inbox"));
await using (var db = fixture.Db())
{
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetScopeAsync("super", "owner", DataScopeV2.All, [], "Restore menu scope");
}
await using (var db = fixture.Db())
{
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetOverridesAsync("super", "owner", new Dictionary<string, OverrideEffectV2> { ["PersonalSchedule.View"] = OverrideEffectV2.Deny }, "Deny sidebar");
}
Check("User Deny removes inherited sidebar entry on next request", Items(await Menu("owner")).All(i => i.Key != "my-schedule"));
await using (var db = fixture.Db())
{
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetRoleGrantsAsync("super", "Employee", ["Employees.View", "AttendanceDevices.View"], "Scope menu");
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetScopeAsync("super", "owner", DataScopeV2.OwnBranch, [], "Scope menu");
}
var scoped = Items(await Menu("owner"));
Check("Sidebar uses executing V2 scoped collection rules", scoped.Any(i => i.Key == "employees") && scoped.Any(i => i.Key == "devices"));
await using (var db = fixture.Db()) { var user = await db.Users.SingleAsync(u => u.Id == "owner"); user.LockoutEnd = DateTimeOffset.UtcNow.AddHours(1); await db.SaveChangesAsync(); }
Check("Locked target has no menu", (await Menu("owner")).Sections.Count == 0);
await using (var db = fixture.Db()) { var user = await db.Users.SingleAsync(u => u.Id == "owner"); user.LockoutEnd = null; user.isActive = false; await db.SaveChangesAsync(); }
Check("Inactive target has no menu", (await Menu("owner")).Sections.Count == 0);
await using(var db=fixture.Db())
{
 (await db.Users.SingleAsync(u=>u.Id=="owner")).isActive=true; await db.SaveChangesAsync();
 db.UserRoles.Add(new(){UserId="owner",RoleId="Reviewer"}); var rejected=false;
 try{await db.SaveChangesAsync();}catch(DbUpdateException){rejected=true;}
 Check("SQL rejects multiple roles after cleanup",rejected);
}

await Send("super", "/AuthorizationV2/Sidebar/missing", 404);
await File.WriteAllTextAsync(Path.Combine(output, "test-evidence.json"), JsonSerializer.Serialize(new { CompletedAt = DateTimeOffset.UtcNow, fixture.Database, Count = checks.Count, Checks = checks }));
Console.WriteLine("SIDEBAR_REGRESSION_PASS=" + checks.Count);

}
}
