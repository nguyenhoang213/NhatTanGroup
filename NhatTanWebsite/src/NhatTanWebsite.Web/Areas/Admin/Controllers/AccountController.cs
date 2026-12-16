using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;
namespace NhatTanWebsite.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/account")]
public sealed class AccountController(SignInManager<WebsiteUser> signin, UserManager<WebsiteUser> users) : Controller
{
    [HttpGet("login"), AllowAnonymous] public IActionResult Login(string? returnUrl) => View(new LoginModel { ReturnUrl=returnUrl });
    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var identifier = model.Email.Trim();
        var user = identifier.Contains('@')
            ? await users.FindByEmailAsync(identifier)
            : await users.FindByNameAsync(identifier);
        if (user != null && user.IsActive)
        {
            var result = await signin.PasswordSignInAsync(user, model.Password, false, true);
            if (result.Succeeded) return LocalRedirect(Url.IsLocalUrl(model.ReturnUrl) ? model.ReturnUrl! : "/admin");
        }
        ModelState.AddModelError("", "Thông tin đăng nhập không hợp lệ hoặc tài khoản bị khóa.");
        return View(model);
    }
    [HttpPost("logout"), Authorize] public async Task<IActionResult> Logout() { await signin.SignOutAsync(); return Redirect("/admin/account/login"); }
    [HttpGet("denied")] public IActionResult Denied() { Response.StatusCode=403; return View(); }
}
