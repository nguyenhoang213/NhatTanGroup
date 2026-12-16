using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Tests.Accounts;

internal static class AccountTests
{
    public static async Task Run(Action<bool, string> check)
    {
        bool Valid(string identifier)
        {
            var model = new LoginModel { Email = identifier, Password = "Local!91" };
            return Validator.TryValidateObject(model, new ValidationContext(model), [], validateAllProperties: true);
        }
        check(Valid("sample-user"), "Login model accepts a username without email validation");
        check(Valid("sample@example.invalid"), "Login model still accepts email");
        check(!Valid(""), "Login requires an account identifier");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<WebsiteDbContext>(options => options.UseInMemoryDatabase("accounts-" + Guid.NewGuid()));
        services.AddIdentityCore<WebsiteUser>(options =>
        {
            options.Password.RequiredLength = 8;
            options.User.RequireUniqueEmail = true;
        }).AddRoles<IdentityRole>().AddEntityFrameworkStores<WebsiteDbContext>();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<WebsiteUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        const string password = "Local!91";
        var user = await AdminAccountProvisioner.Create(users, roles, "sample-user", password);
        check(user.Email == null && user.IsActive && await users.IsInRoleAsync(user, "SuperAdmin"),
            "Explicit CLI creates active username-only administrator using Identity");
        check(user.PasswordHash != password && user.PasswordHash != null && await users.CheckPasswordAsync(user, password),
            "Identity hashes and verifies an eight-character password");
        check(users.Options.Password.RequiredLength == 8 && users.Options.User.RequireUniqueEmail,
            "CLI restores email validation and retains the configured password policy");
        async Task Rejected(string name, string value, string message)
        {
            var rejected = false;
            try { await AdminAccountProvisioner.Create(users, roles, name, value); }
            catch (InvalidOperationException) { rejected = true; }
            check(rejected, message);
        }
        await Rejected("too-short", "Loc!912", "Identity rejects passwords shorter than eight characters");
        await Rejected("too-simple", "abcdefgh", "Identity still requires password complexity");
        await Rejected("sample-user", "Other!91", "Provisioning refuses to overwrite an existing account");
        check(await users.CheckPasswordAsync(user, password) && !await users.CheckPasswordAsync(user, "Other!91")
            && await users.FindByNameAsync("too-short") == null && await users.FindByNameAsync("too-simple") == null,
            "Failed provisioning preserves existing credentials and creates no invalid accounts");
    }
}
