using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NhatTanMail.Data;
using NhatTanMail.Services;

namespace NhatTanMail.Controllers;

[Route("Account")]
public sealed class AccountController(SignInManager<MailUser> signIn, UserManager<MailUser> users,
    MailDb db, MailOptions options, LoginSessions sessions) : Controller
{
    [AllowAnonymous, HttpGet("Login")]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return Redirect("/");
        ViewBag.ReturnUrl = returnUrl;
        return View(options);
    }

    [AllowAnonymous, HttpPost("Login"), EnableRateLimiting("login")]
    public async Task<IActionResult> Login(string email, string password, string? returnUrl, string? code, string? recoveryCode)
    {
        var user = string.IsNullOrEmpty(email) ? null : await users.FindByEmailAsync(email.Trim());
        var result = Microsoft.AspNetCore.Identity.SignInResult.Failed;
        if (user is { Disabled: false } && !string.IsNullOrEmpty(password) && password.Length <= 200)
        {
            result = await signIn.PasswordSignInAsync(user, password, false, lockoutOnFailure: true);
            if (result.RequiresTwoFactor && !string.IsNullOrWhiteSpace(recoveryCode))
                result = await signIn.TwoFactorRecoveryCodeSignInAsync(recoveryCode.Replace(" ", "").Trim());
            else if (result.RequiresTwoFactor && !string.IsNullOrWhiteSpace(code))
                result = await signIn.TwoFactorAuthenticatorSignInAsync(code.Replace(" ", "").Replace("-", ""), false, false);
        }
        db.Audit.Add(new AuditEvent { Actor = (email ?? "")[..Math.Min((email ?? "").Length, 256)],
            Action = result.Succeeded ? "login.success" : "login.failed", Target = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "" });
        await db.SaveChangesAsync();
        if (result.Succeeded)
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.Email = email;
        ViewBag.Error = result.RequiresTwoFactor ? "Nhập mã từ ứng dụng xác thực cùng mật khẩu." : "Không thể đăng nhập với thông tin đã cung cấp.";
        return View(options);
    }

    [Authorize, HttpPost("Logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (User.FindFirst(LoginSessions.ClaimType) is { } session)
            await sessions.RevokeAsync(User, session.Value, ct);
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, Route("Error")]
    public IActionResult Error() => StatusCode(500, "Đã xảy ra lỗi. Vui lòng thử lại.");

    [AllowAnonymous, HttpGet("Denied")]
    public IActionResult Denied() => StatusCode(403);
}
