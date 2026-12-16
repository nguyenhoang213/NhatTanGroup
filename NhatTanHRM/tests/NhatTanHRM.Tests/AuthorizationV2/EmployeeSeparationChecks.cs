using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class EmployeeSeparationChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        http.HttpContext.User = new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, "manager")], "RAM"));
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("employee-resign-" + Guid.NewGuid()).Options, http);
        db.Branches.Add(new Branch { BranchId = 7, BranchCode = "RAM7", BranchName = "RAM" });
        db.Employees.AddRange(new Employee { EmployeeID = 42, EmployeeCode = "RES42", LastName = "Nhân viên", FirstName = "Liên kết", BranchID = 7, EmploymentStageVersion = [1] },
            new Employee { EmployeeID = 43, EmployeeCode = "RES43", LastName = "Nhân viên", FirstName = "Không tài khoản", BranchID = 7, EmploymentStageVersion = [1] });
        db.Users.Add(new ApplicationUser { Id = "employee-user", UserName = "employee-user", EmployeeID = 42, isActive = true, SecurityStamp = "before-stamp", ConcurrencyStamp = "before-version" });
        await db.SaveChangesAsync();
        var store = new Store();
        var permissions = new PermissionService(db, http, null!, new AuthorizationEngineV2(store));
        var service = new EmployeeSeparationService(db, permissions);
        async Task<bool> Forbidden(Func<Task> action)
        { try { await action(); return false; } catch (UnauthorizedAccessException) { return true; } }
        var form = await service.PrepareAsync("manager", 42, default);
        check("Resignation preview includes current employee and linked account versions", form.RowVersion == "AQ==" && form.AccountId == "employee-user" && form.AccountVersion == "before-version");
        store.AccountEdit = false;
        check("Employee edit alone cannot deactivate a linked account", await Forbidden(async () => { await service.ResignAsync("manager", form, default); }));
        check("Denied resignation leaves employee and account active", (await db.Employees.FindAsync(42))!.isActive && (await db.Users.FindAsync("employee-user"))!.isActive);
        store.AccountEdit = true; store.Branch = 8;
        check("Resignation enforces the employee branch scope", await Forbidden(async () => { await service.PrepareAsync("manager", 42, default); }));
        store.Branch = 7;
        var selfBlocked = false;
        try { await service.PrepareAsync("employee-user", 42, default); } catch (RequestRuleException) { selfBlocked = true; }
        check("Resignation cannot deactivate the currently signed-in account", selfBlocked);
        db.Roles.Add(new IdentityRole { Id = "protected", Name = "SuperAdmin", NormalizedName = "SUPERADMIN" });
        db.UserRoles.Add(new() { UserId = "employee-user", RoleId = "protected" });
        await db.SaveChangesAsync();
        var superBlocked = false;
        try { await service.PrepareAsync("manager", 42, default); } catch (RequestRuleException) { superBlocked = true; }
        check("A fixed SuperAdmin account is protected from employee resignation", superBlocked);
        db.UserRoles.RemoveRange(db.UserRoles); await db.SaveChangesAsync();
        var account = (await db.Users.FindAsync("employee-user"))!;
        account.ConcurrencyStamp = "changed-account"; await db.SaveChangesAsync();
        var conflict = false;
        try { await service.ResignAsync("manager", form, default); } catch (DbUpdateConcurrencyException) { conflict = true; }
        check("A changed linked account rejects stale resignation without changing status", conflict && (await db.Employees.FindAsync(42))!.isActive && (await db.Users.FindAsync("employee-user"))!.isActive);
        form = await service.PrepareAsync("manager", 42, default);
        var employee = (await db.Employees.FindAsync(42))!; employee.EmploymentStageVersion = [2]; await db.SaveChangesAsync();
        conflict = false;
        try { await service.ResignAsync("manager", form, default); } catch (DbUpdateConcurrencyException) { conflict = true; }
        check("A changed employee RowVersion rejects a stale resignation", conflict && (await db.Employees.FindAsync(42))!.isActive);
        form = await service.PrepareAsync("manager", 42, default);
        await service.ResignAsync("manager", form, default);
        account = (await db.Users.FindAsync("employee-user"))!;
        check("Resignation deactivates the employee and linked account together", !(await db.Employees.FindAsync(42))!.isActive && !account.isActive);
        check("Resignation changes the security stamp to invalidate existing login cookies", account.SecurityStamp != "before-stamp" && account.ConcurrencyStamp != "changed-account");
        check("Resignation retains both employee and account audit records", await db.AuditLogs.AnyAsync(row => row.Action == "Resign" && row.EmployeeID == 42) && await db.AuditLogs.AnyAsync(row => row.Action == "Deactivate" && row.EntityID == "employee-user"));
        store.AccountEdit = false;
        var noAccount = await service.PrepareAsync("manager", 43, default);
        await service.ResignAsync("manager", noAccount, default);
        check("An employee without a linked account can resign with employee edit permission", !(await db.Employees.FindAsync(43))!.isActive);
        var returning = await service.PrepareReturnAsync("manager", 42, default);
        store.EmployeeEdit = false;
        check("Return to work requires employee edit permission", await Forbidden(async () => { await service.ReturnToWorkAsync("manager", returning, default); }));
        store.EmployeeEdit = true; store.Branch = 8;
        check("Return to work enforces employee branch scope", await Forbidden(async () => { await service.PrepareReturnAsync("manager", 42, default); }));
        store.Branch = 7;
        returning = await service.PrepareReturnAsync("manager", 42, default);
        var savedVersion = returning.RowVersion;
        returning.RowVersion = "not-base64";
        var invalidVersion = false;
        try { await service.ReturnToWorkAsync("manager", returning, default); } catch (RequestRuleException) { invalidVersion = true; }
        check("Return to work rejects malformed employee versions", invalidVersion && !(await db.Employees.FindAsync(42))!.isActive);
        returning.RowVersion = savedVersion;
        employee = (await db.Employees.FindAsync(42))!; employee.EmploymentStageVersion = [3]; await db.SaveChangesAsync();
        conflict = false;
        try { await service.ReturnToWorkAsync("manager", returning, default); } catch (DbUpdateConcurrencyException) { conflict = true; }
        check("A changed employee RowVersion rejects stale return to work", conflict && !(await db.Employees.FindAsync(42))!.isActive);
        returning = await service.PrepareReturnAsync("manager", 42, default);
        var identityBefore = await db.Users.AsNoTracking().SingleAsync(user => user.Id == "employee-user");
        var employeeBefore = await db.Employees.AsNoTracking().SingleAsync(row => row.EmployeeID == 42);
        await service.ReturnToWorkAsync("manager", returning, default);
        account = (await db.Users.FindAsync("employee-user"))!;
        employee = (await db.Employees.FindAsync(42))!;
        check("Return to work reactivates only the employee with employee edit permission", employee.isActive && !account.isActive && !store.AccountEdit);
        check("Return to work preserves account security, role and concurrency state", account.SecurityStamp == identityBefore.SecurityStamp && account.ConcurrencyStamp == identityBefore.ConcurrencyStamp);
        check("Return to work preserves employment stage, original start date and employee code", employee.EmploymentStage == employeeBefore.EmploymentStage && employee.StartDate == employeeBefore.StartDate && employee.EmployeeCode == employeeBefore.EmployeeCode);
        check("Return to work writes the acting user and before/after business audit", await db.AuditLogs.AnyAsync(row => row.Action == "ReturnToWork" && row.EmployeeID == 42 && row.UserID == "manager" && row.OldValues!.Contains("false") && row.NewValues!.Contains("true")));
        var replayBlocked = false;
        try { await service.ReturnToWorkAsync("manager", returning, default); } catch (RequestRuleException) { replayBlocked = true; }
        check("Repeated return to work creates no duplicate business audit", replayBlocked && await db.AuditLogs.CountAsync(row => row.Action == "ReturnToWork" && row.EmployeeID == 42) == 1);
        await service.ReturnToWorkAsync("manager", await service.PrepareReturnAsync("manager", 43, default), default);
        check("An employee without an account can return to work", (await db.Employees.FindAsync(43))!.isActive);
        var returnEndpoint = EndpointRegistryV2.Find("Employee", "ReturnToWork", "POST")!;
        check("Return to work has explicit V2 mapping and POST anti-forgery", EndpointRegistryV2.Template(returnEndpoint).Operation == "ReturnToWork" && typeof(NhatTanHRM.Controllers.EmployeeController).GetMethods()
            .Single(method => method.Name == "ReturnToWork" && method.IsDefined(typeof(HttpPostAttribute), false)).IsDefined(typeof(ValidateAntiForgeryTokenAttribute), false));
        var actor = (await store.LoadAsync("manager"))!.Account;
        var mismatched = await new EndpointResourceResolverV2(db).ResolveAsync(returnEndpoint, new Dictionary<string, object?> { ["id"] = 42, ["form"] = new EmployeeReturnToWorkForm { Id = 43 } }, actor);
        check("Return to work rejects mismatched route and form employee IDs before action execution", mismatched.Guard == false);
        var endpoint = EndpointRegistryV2.Find("Employee", "Resign", "POST")!;
        check("Resignation endpoint has explicit V2 mapping and POST anti-forgery", EndpointRegistryV2.Template(endpoint).Operation == "Resign" && typeof(NhatTanHRM.Controllers.EmployeeController).GetMethods()
            .Single(method => method.Name == "Resign" && method.IsDefined(typeof(HttpPostAttribute), false)).IsDefined(typeof(ValidateAntiForgeryTokenAttribute), false));
        check("Employee resignation checks use RAM only", db.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory");
    }

    private sealed class Store : IAuthorizationStoreV2
    {
        public bool AccountEdit { get; set; } = true;
        public bool EmployeeEdit { get; set; } = true;
        public int Branch { get; set; } = 7;
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(new(
            new(userId, true, null, 1, true, false, 99, true, 7, null), new(DataScopeV2.CustomBranches, 99, 7, null, new HashSet<int> { Branch }),
            PermissionCatalogV2.All.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code, p.Category, true, true, p.Dependencies)),
            new[] { "Employees.View" }.Concat(EmployeeEdit ? ["Employees.Edit"] : Array.Empty<string>()).Concat(AccountEdit ? ["Accounts.Edit"] : Array.Empty<string>()).ToHashSet(),
            new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1));
    }
}
