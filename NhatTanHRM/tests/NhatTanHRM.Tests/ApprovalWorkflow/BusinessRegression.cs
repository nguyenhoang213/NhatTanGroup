using NhatTanHRM.Tests.Shared;
using System.Net;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Approvals;

internal static class BusinessRegression
{
 public static async Task RunAsync(string connection,string output)
 {
 var checks=new List<string>();
 void Check(string name,bool condition){if(!condition)throw new Exception("FAIL: "+name);checks.Add(name);Console.WriteLine("PASS: "+name);}
await using var fixture = await BusinessFixture.CreateAsync(connection);
await BusinessHttpTests.RunAsync(fixture, Check);
await using var host = await BusinessHost.StartAsync(fixture);
async Task<HttpResponseMessage> Send(string user, string url, int expected, HttpContent? body = null)
{
    var response = await host.Send(user, url, body);
    if ((int)response.StatusCode != expected) Console.WriteLine("ACTUAL=" + response.StatusCode + " " + (await response.Content.ReadAsStringAsync())[..Math.Min(2000, (await response.Content.ReadAsStringAsync()).Length)]);
    Check($"HTTP {user} {url} => {expected}", (int)response.StatusCode == expected); return response;
}
await using (var db = fixture.Db())
{
    var config = new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db)));
    await config.SetRoleGrantsAsync("super", "Employee", ["Employees.View", "Employees.Create", "Employees.Edit", "Employees.Export", "Schedules.View", "Schedules.Save", "Schedules.Plan", "Schedules.History", "WorkManagement.View"], "V2 enforcement fixture");
    await config.SetScopeAsync("super", "owner", DataScopeV2.OwnBranch, [], "Branch scope");
}
await Send("", "/Employee/Index", 401);
using (var response = await Send("owner", "/Employee/Index", 200))
{
    var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    Check("V2 Sidebar is installed in executing layout", html.Contains("data-authorization-bundle=\"V2\"") && html.Contains("Điều hướng nhanh V2"));
    Check("Employee list filters before rendering", html.Contains("P4-owner") && !html.Contains("P4-outsider") && !html.Contains("P4-first"));
    Check("Non-SuperAdmin cannot see configuration links", !html.Contains("data-menu-key=\"roles\"") && !html.Contains("data-menu-key=\"defaults\""));
}
using (var response = await Send("owner", "/Employee/ExportToExcel", 200))
{
    using var stream = new MemoryStream(await response.Content.ReadAsByteArrayAsync()); using var workbook = new XLWorkbook(stream);
    var codes = workbook.Worksheet(1).CellsUsed().Select(c => c.GetString()).ToHashSet();
    Check("Excel observes same branch scope", codes.Contains("P4-owner") && !codes.Contains("P4-outsider") && !codes.Contains("P4-first"));
}
await Send("owner", "/Employee/Edit/" + fixture.People["outsider"], 403);
await Send("owner", "/Employee/Edit/" + fixture.People["owner"], 403, BusinessHost.Form(("Employee.EmployeeID", fixture.People["owner"]), ("Employee.BranchID", fixture.BranchB)));
await Send("owner", "/WorkSchedule/CopyPeople", 200);
await Send("owner", "/AuthorizationV2/Defaults", 403);
await Send("super", "/RoleManagement/Index", 404);
await Send("super", "/RoleManagement/Create", 404, BusinessHost.Form(("Name", "Forbidden legacy configuration")));
await Send("super", "/AuthorizationV2/Defaults", 200);
await using (var db = fixture.Db())
{
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetOverridesAsync("super", "owner",
        new Dictionary<string, OverrideEffectV2> { ["Employees.View"] = OverrideEffectV2.Deny }, "Immediate deny");
}
await Send("owner", "/Employee/Index", 403);
await Send("owner", "/Employee/ExportToExcel", 403);
using (var response = await Send("owner", "/Employee/Create", 200))
{
    var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    Check("Create-only menu does not auto-grant View", html.Contains("Tạo mới · Nhân viên") && !html.Contains("asp-action"));
}
var uploadDirectory = Path.Combine(fixture.Root, "wwwroot", "uploads", "employee-documents");
Directory.CreateDirectory(uploadDirectory);
foreach (var name in new[] { "owner", "outsider" })
{
    await File.WriteAllTextAsync(Path.Combine(uploadDirectory, "p7-" + name + ".txt"), "Synthetic private file " + name);
    await using var db = fixture.Db();
    db.EmployeeDocuments.Add(new() { EmployeeID = fixture.People[name], DocumentName = "Synthetic private document", DocumentType = "Test",
        FileName = "p7-" + name + ".txt", FilePath = "/uploads/employee-documents/p7-" + name + ".txt" });
    await db.SaveChangesAsync();
}
await Send("", "/uploads/employee-documents/p7-owner.txt", 401);
using (var response = await Send("owner", "/uploads/employee-documents/p7-owner.txt", 200))
    Check("Historical static upload URL uses ownership and private no-store caching", response.Headers.CacheControl?.NoStore == true);
await Send("owner", "/uploads/employee-documents/p7-outsider.txt", 404);
await Send("super", "/uploads/employee-documents/p7-outsider.txt", 200);
await using (var db = fixture.Db())
{
    var user = await db.Users.SingleAsync(u => u.Id == "owner"); user.isActive = false; await db.SaveChangesAsync();
}
var declarations = EndpointRegistryV2.All.Where(e => EndpointRegistryV2.Template(e).Family != "Account").ToArray();
foreach (var entry in declarations)
{
    using var denied = await Send("owner", "/" + entry.Controller + "/" + entry.Action, 403,
        entry.Verb == "POST" ? BusinessHost.Form(("id", 1)) : null);
}
Check("Every non-infrastructure business declaration rejects disabled identity", declarations.Length > 200);
await using (var db = fixture.Db())
{
    var user = await db.Users.SingleAsync(u => u.Id == "owner"); user.isActive = true; await db.SaveChangesAsync();
}
await using (var db = fixture.Db())
{
    var department = new Department { DepartmentCode = "P7", DepartmentName = "Synthetic shared department" };
    db.Add(department); await db.SaveChangesAsync();
    foreach (var employee in await db.Employees.ToListAsync()) employee.DepartmentID = department.DepartmentId;
    await db.SaveChangesAsync();
    var config = new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db)));
    await config.SetOverridesAsync("super", "owner", new Dictionary<string, OverrideEffectV2>(), "Restore View for scoped collection tests");
    await config.SetScopeAsync("super", "owner", DataScopeV2.OwnDepartment, [], "Department AND branch");
}
using (var response = await Send("owner", "/Employee/Index", 200))
{
    var html = await response.Content.ReadAsStringAsync();
    Check("Same department in other branch is excluded", html.Contains("P4-owner") && !html.Contains("P4-outsider"));
}
await using (var db = fixture.Db())
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetScopeAsync("super", "owner", DataScopeV2.CustomBranches, [fixture.BranchB], "Custom branch");
using (var response = await Send("owner", "/Employee/Index", 200))
{
    var html = await response.Content.ReadAsStringAsync();
    Check("CustomBranches does not implicitly include actor home branch", !html.Contains("P4-owner") && html.Contains("P4-outsider"));
}
await Send("owner", "/MyProfile/Index", 200);
await using (var db = fixture.Db())
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetScopeAsync("super", "owner", DataScopeV2.Self, [], "Self management scope");
using (var response = await Send("owner", "/Employee/Index", 200))
{
    var html = await response.Content.ReadAsStringAsync();
    Check("Self management list contains only actor", html.Contains("P4-owner") && !html.Contains("P4-manager") && !html.Contains("P4-outsider"));
}
await using (var db = fixture.Db())
{
    var rejected = false;
    db.UserRoles.Add(new() { UserId = "owner", RoleId = "Reviewer" });
    try { await db.SaveChangesAsync(); } catch (DbUpdateException) { rejected = true; }
    Check("SQL unique index prevents adding a second role", rejected);
}

await using (var db = fixture.Db())
    await new AuthorizationConfigurationV2(db, new(new EfAuthorizationStoreV2(db))).SetScopeAsync("super", "owner", DataScopeV2.OwnBranch, [], "Race guard fixture");
await using (var guarded = fixture.Db())
{
    var state = (await new EfAuthorizationStoreV2(guarded).LoadAsync("owner"))!;
    guarded.ConfigureAuthorizationScopeV2(state, "Employee", "Edit");
    var row = await guarded.Employees.SingleAsync(e => e.EmployeeID == fixture.People["manager"]);
    await using (var moved = fixture.Db()) { var other = await moved.Employees.SingleAsync(e => e.EmployeeID == row.EmployeeID); other.BranchID = fixture.BranchB; await moved.SaveChangesAsync(); }
    row.FirstName = "Forbidden out-of-scope overwrite";
    var rejected = false; try { await guarded.SaveChangesAsync(); } catch (UnauthorizedAccessException) { rejected = true; }
    Check("Persisted scope recheck blocks a record moved after initial authorization", rejected);
}
await using (var restore = fixture.Db())
{
    var row = await restore.Employees.SingleAsync(e => e.EmployeeID == fixture.People["manager"]);
    Check("Rejected write does not overwrite concurrent business change", row.BranchID == fixture.BranchB && row.FirstName != "Forbidden out-of-scope overwrite");
    row.BranchID = fixture.BranchA; await restore.SaveChangesAsync();
}
await File.WriteAllTextAsync(Path.Combine(output, "test-evidence.json"), JsonSerializer.Serialize(new { VerifiedAt = DateTimeOffset.UtcNow, fixture.Database, Count = checks.Count, Checks = checks }));
Console.WriteLine("BUSINESS_REGRESSION_PASS=" + checks.Count);

 }
}
