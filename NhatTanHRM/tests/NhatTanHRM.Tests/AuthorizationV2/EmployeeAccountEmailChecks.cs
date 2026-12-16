using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class EmployeeAccountEmailChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        // EF's RAM provider only: no SQL connection, database creation or migrations.
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        http.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, "email-actor"), new(ClaimTypes.Name, "email-actor")], "RAM"));
        var services = new ServiceCollection();
        services.AddLogging(); services.AddSingleton<IHttpContextAccessor>(http);
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase("email-sync-" + Guid.NewGuid()));
        services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        using var all = db.SuspendAuthorizationScopeV2();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var actor = new AccountStateV2("email-actor", true, null, 1, true, false, 1, true, null, null);
        var store = new EmailAuthorizationStore(actor);
        var sync = new EmployeeAccountEmailService(db, manager, new AuthorizationEngineV2(store), http);
        var employee = new Employee { EmployeeID = 7101, EmployeeCode = "RAMEMAIL1", LastName = "Email", FirstName = "One", Email = "before@example.test" };
        var other = new Employee { EmployeeID = 7102, EmployeeCode = "RAMEMAIL2", LastName = "Email", FirstName = "Two", Email = "occupied@example.test" };
        db.Employees.AddRange(employee, other); await db.SaveChangesAsync();
        var user = new ApplicationUser { Id = "ram-email-one", UserName = "ram-email-one", Email = employee.Email, EmployeeID = employee.EmployeeID, isActive = true };
        var otherUser = new ApplicationUser { Id = "ram-email-two", UserName = "ram-email-two", Email = other.Email, EmployeeID = other.EmployeeID, isActive = true };
        check("RAM email identities created", (await manager.CreateAsync(user)).Succeeded && (await manager.CreateAsync(otherUser)).Succeeded);
        check("Email trims whitespace", EmployeeAccountEmailService.Clean("  One@Example.test  ") == "One@Example.test");
        check("Blank email maps to null", EmployeeAccountEmailService.Clean("  ") is null);
        var stamp = user.SecurityStamp;
        employee.Email = "  New@Example.test  ";
        check("Employee email sync succeeds", await sync.SetFromEmployeeAsync(employee) is null);
        await db.SaveChangesAsync();
        check("Employee and linked account store same email", employee.Email == "New@Example.test" && user.Email == employee.Email);
        check("Identity email normalization preserved", user.NormalizedEmail == "NEW@EXAMPLE.TEST");
        check("Credential stamp updated on employee email change", user.SecurityStamp != stamp);
        check("Email synchronization has user audit without password data", await db.AuditLogs.AnyAsync(log => log.EntityName == "AspNetUsers" && log.NewValues!.Contains("New@Example.test") && !log.NewValues.Contains("Password")));
        var previousStamp = user.SecurityStamp;
        check("Identical email does not rotate stamp", await sync.SetFromEmployeeAsync(employee) is null && user.SecurityStamp == previousStamp);
        check("Account email collision is rejected case insensitively", await sync.ValidateAccountAsync(employee.EmployeeID, "OCCUPIED@example.test", user.Id) is not null);
        check("Employee email collision is rejected", await sync.ValidateEmployeeAsync(employee.EmployeeID, "occupied@example.test") is not null);
        check("Unchanged account can retain its own email", await sync.ValidateAccountAsync(employee.EmployeeID, employee.Email, user.Id) is null);
        await sync.SetFromAccountAsync(employee.EmployeeID, "FromAccount@example.test");
        user.Email = "FromAccount@example.test"; await manager.UpdateAsync(user); await db.SaveChangesAsync();
        check("Account email updates employee record", employee.Email == user.Email && user.NormalizedEmail == "FROMACCOUNT@EXAMPLE.TEST");
        employee.Email = null;
        check("Employee email can be cleared consistently", await sync.SetFromEmployeeAsync(employee) is null && user.Email is null && user.NormalizedEmail is null);
        await db.SaveChangesAsync();
        var role = new IdentityRole("SuperAdmin"); await roles.CreateAsync(role); await manager.AddToRoleAsync(user, "SuperAdmin");
        check("Non-SuperAdmin cannot change linked SuperAdmin email", await sync.ValidateEmployeeAsync(employee.EmployeeID, "protected@example.test") is not null);
        store.Actor = actor with { VerifiedSuperAdmin = true };
        check("Verified SuperAdmin can synchronize protected account", await sync.ValidateEmployeeAsync(employee.EmployeeID, "protected@example.test") is null);
        await sync.SetFromAccountAsync(null, "service@example.test");
        check("Unlinked account does not change employee email", employee.Email is null);
        db.ChangeTracker.Clear();
        check("Only RAM provider used", db.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory");
    }

    private sealed class EmailAuthorizationStore(AccountStateV2 actor) : IAuthorizationStoreV2
    {
        public AccountStateV2 Actor { get; set; } = actor;
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(new(
            Actor, new ScopeSnapshotV2(DataScopeV2.All, 1, null, null, new HashSet<int>()), new Dictionary<string, PermissionStateV2>(),
            new HashSet<string>(), new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1));
    }
}
