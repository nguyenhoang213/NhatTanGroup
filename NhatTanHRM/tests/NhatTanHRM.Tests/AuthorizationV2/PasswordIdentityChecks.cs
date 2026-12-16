using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Models;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class PasswordIdentityChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddSingleton<IUserStore<ApplicationUser>, PasswordStore>();
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 8;
        }).AddTokenProvider<DataProtectorTokenProvider<ApplicationUser>>(TokenOptions.DefaultProvider);
        await using var provider = services.BuildServiceProvider();
        var manager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = "ram-only-account", UserName = "password-check", isActive = true };
        check("RAM Identity account creation", (await manager.CreateAsync(user, "OldPassword123")).Succeeded);
        var stamp = user.SecurityStamp;
        check("Invalid reset token rejected", !(await manager.ResetPasswordAsync(user, "invalid-token", "NewPassword123")).Succeeded);
        check("Invalid token preserves credential and stamp", user.SecurityStamp == stamp && await manager.CheckPasswordAsync(user, "OldPassword123"));
        var token = await manager.GeneratePasswordResetTokenAsync(user);
        check("Weak reset password rejected", !(await manager.ResetPasswordAsync(user, token, "weak")).Succeeded);
        check("Weak password preserves credential", await manager.CheckPasswordAsync(user, "OldPassword123"));
        check("Valid Identity password reset", (await manager.ResetPasswordAsync(user, token, "NewPassword123")).Succeeded);
        check("Reset invalidates old password", !await manager.CheckPasswordAsync(user, "OldPassword123") && await manager.CheckPasswordAsync(user, "NewPassword123"));
        check("Reset rotates stamp for old sessions", user.SecurityStamp != stamp);
        check("Reset token cannot be reused", !(await manager.ResetPasswordAsync(user, token, "AnotherPassword123")).Succeeded);
        stamp = user.SecurityStamp;
        check("Own change requires current password", !(await manager.ChangePasswordAsync(user, "WrongPassword123", "OwnPassword123")).Succeeded);
        check("Wrong current password preserves stamp", user.SecurityStamp == stamp);
        check("Valid own password change", (await manager.ChangePasswordAsync(user, "NewPassword123", "OwnPassword123")).Succeeded);
        check("Own change rotates stamp and password", user.SecurityStamp != stamp && !await manager.CheckPasswordAsync(user, "NewPassword123") && await manager.CheckPasswordAsync(user, "OwnPassword123"));
    }

    private sealed class PasswordStore : IUserPasswordStore<ApplicationUser>, IUserSecurityStampStore<ApplicationUser>
    {
        private ApplicationUser? account;
        public void Dispose() { }
        public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken ct) { account = user; return Task.FromResult(IdentityResult.Success); }
        public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(IdentityResult.Success);
        public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken ct) { account = null; return Task.FromResult(IdentityResult.Success); }
        public Task<ApplicationUser?> FindByIdAsync(string id, CancellationToken ct) => Task.FromResult(account?.Id == id ? account : null);
        public Task<ApplicationUser?> FindByNameAsync(string name, CancellationToken ct) => Task.FromResult(account?.NormalizedUserName == name ? account : null);
        public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.Id);
        public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.UserName);
        public Task SetUserNameAsync(ApplicationUser user, string? name, CancellationToken ct) { user.UserName = name; return Task.CompletedTask; }
        public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.NormalizedUserName);
        public Task SetNormalizedUserNameAsync(ApplicationUser user, string? name, CancellationToken ct) { user.NormalizedUserName = name; return Task.CompletedTask; }
        public Task SetPasswordHashAsync(ApplicationUser user, string? hash, CancellationToken ct) { user.PasswordHash = hash; return Task.CompletedTask; }
        public Task<string?> GetPasswordHashAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.PasswordHash);
        public Task<bool> HasPasswordAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.PasswordHash is not null);
        public Task SetSecurityStampAsync(ApplicationUser user, string stamp, CancellationToken ct) { user.SecurityStamp = stamp; return Task.CompletedTask; }
        public Task<string?> GetSecurityStampAsync(ApplicationUser user, CancellationToken ct) => Task.FromResult(user.SecurityStamp);
    }
}
