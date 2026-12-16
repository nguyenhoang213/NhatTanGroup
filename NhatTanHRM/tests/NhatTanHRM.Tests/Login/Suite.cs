using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NhatTanHRM.Controllers;
using NhatTanHRM.Models;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace NhatTanHRM.Tests.Login;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


var checks = 0;
void Check(bool passed, string name)
{
    if (!passed) throw new Exception(name);
    checks++;
    Console.WriteLine("PASS " + name);
}
using var users = new FakeUsers();
var signIn = new FakeSignIn(users);
AccountController Controller() => new(signIn, users, null!, null!);
foreach (var remember in new[] { false, true })
{
    signIn.Result = SignInResult.Success;
    signIn.Persistent = null;
    var result = await Controller().Login("test-user", "synthetic-password", remember);
    Check(result is RedirectToActionResult { ActionName: "Index", ControllerName: "Home" } && signIn.Persistent == remember,
        remember ? "Remembered login requests a persistent Identity session" : "Unchecked login requests a session-only Identity cookie");
    Check(signIn.LockoutOnFailure, "Lockout-on-failure remains enabled");
}
signIn.Persistent = null;
await Controller().Login("test-user", "synthetic-password");
Check(signIn.Persistent == false, "Missing checkbox defaults to session-only login");
signIn.Result = SignInResult.Failed;
var failed = (ViewResult)await Controller().Login("test-user", "synthetic-password", true);
Check(failed.ViewData["RememberMe"] is true && Equals(failed.ViewData["UserName"], "test-user"),
    "Failed login preserves username and remember selection");
Check(!failed.ViewData.ContainsKey("Password"), "Failed login does not return the submitted password");
signIn.Result = SignInResult.LockedOut;
var locked = (ViewResult)await Controller().Login("test-user", "synthetic-password", true);
Check(locked.ViewData["Error"] is string error && error.Contains("khóa"), "Locked-out accounts retain the existing error response");
users.Active = false;
signIn.Persistent = null;
await Controller().Login("test-user", "synthetic-password", true);
Check(signIn.Persistent is null, "Remember selection cannot bypass an inactive account");
users.Active = true;
users.Exists = false;
signIn.Persistent = null;
await Controller().Login("missing-user", "synthetic-password", true);
Check(signIn.Persistent is null, "Unknown users never reach password sign-in");
Console.WriteLine($"PASS {checks} login checks; fake Identity services, no host or database.");


    }
}

sealed class FakeUsers() : UserManager<ApplicationUser>(new UnusedUserStore(), Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
    new PasswordHasher<ApplicationUser>(), [], [], new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(),
    null!, NullLogger<UserManager<ApplicationUser>>.Instance)
{
    public bool Active { get; set; } = true;
    public bool Exists { get; set; } = true;
    public override Task<ApplicationUser?> FindByNameAsync(string name) => Task.FromResult(Exists
        ? new ApplicationUser { UserName = name, isActive = Active } : null);
}
sealed class FakeSignIn(UserManager<ApplicationUser> users) : SignInManager<ApplicationUser>(users,
    new HttpContextAccessor { HttpContext = new DefaultHttpContext() }, new UnusedClaims(), Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
    NullLogger<SignInManager<ApplicationUser>>.Instance, new AuthenticationSchemeProvider(Microsoft.Extensions.Options.Options.Create(new AuthenticationOptions())),
    new DefaultUserConfirmation<ApplicationUser>())
{
    public SignInResult Result { get; set; } = SignInResult.Success;
    public bool? Persistent { get; set; }
    public bool LockoutOnFailure { get; private set; }
    public override Task<SignInResult> PasswordSignInAsync(string name, string password, bool isPersistent, bool lockoutOnFailure)
    {
        Persistent = isPersistent;
        LockoutOnFailure = lockoutOnFailure;
        return Task.FromResult(Result);
    }
}
sealed class UnusedClaims : IUserClaimsPrincipalFactory<ApplicationUser>
{
    public Task<ClaimsPrincipal> CreateAsync(ApplicationUser user) => throw new NotSupportedException();
}
sealed class UnusedUserStore : IUserStore<ApplicationUser>
{
    public void Dispose() { }
    public Task<string> GetUserIdAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
    public Task<string?> GetUserNameAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
    public Task SetUserNameAsync(ApplicationUser user, string? name, CancellationToken ct) => throw new NotSupportedException();
    public Task<string?> GetNormalizedUserNameAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
    public Task SetNormalizedUserNameAsync(ApplicationUser user, string? name, CancellationToken ct) => throw new NotSupportedException();
    public Task<IdentityResult> CreateAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
    public Task<IdentityResult> UpdateAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
    public Task<IdentityResult> DeleteAsync(ApplicationUser user, CancellationToken ct) => throw new NotSupportedException();
    public Task<ApplicationUser?> FindByIdAsync(string id, CancellationToken ct) => throw new NotSupportedException();
    public Task<ApplicationUser?> FindByNameAsync(string name, CancellationToken ct) => throw new NotSupportedException();
}
