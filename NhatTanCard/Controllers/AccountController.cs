using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NhatTanCard.Models;

namespace NhatTanCard.Controllers;

[Authorize]
public class AccountController(SignInManager<CardUser> signIn, UserManager<CardUser> users) : Controller
{
    [AllowAnonymous, HttpGet] public IActionResult Login(string? returnUrl) { ViewBag.ReturnUrl = returnUrl; return View(); }

    [AllowAnonymous, HttpPost] public async Task<IActionResult> Login(string username, string password, string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrEmpty(password))
        {
            var result = await signIn.PasswordSignInAsync(username, password, false, true);
            if (result.Succeeded) return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Reports");
        }
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.Error = "Thông tin đăng nhập không hợp lệ hoặc tài khoản đang bị khóa.";
        return View();
    }

    [Authorize, HttpPost] public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [Authorize, HttpGet] public IActionResult Password() => View();

    [Authorize, HttpPost] public async Task<IActionResult> Password(string current, string password)
    {
        if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(password))
        {
            ViewBag.Error = "Nhập mật khẩu hiện tại và mật khẩu mới.";
            return View();
        }
        var user = (await users.GetUserAsync(User))!;
        var result = await users.ChangePasswordAsync(user, current, password);
        if (!result.Succeeded)
        {
            ViewBag.Error = string.Join(" ", result.Errors.Select(e => e.Description));
            return View();
        }
        await signIn.RefreshSignInAsync(user);
        TempData["Success"] = "Đã đổi mật khẩu.";
        return RedirectToAction(nameof(Password));
    }

    [AllowAnonymous] public IActionResult Denied() { Response.StatusCode = 403; return View("Message", "Bạn không có quyền truy cập chức năng này."); }
    [AllowAnonymous] public IActionResult Error() => View("Message", "Không thể hoàn tất yêu cầu. Vui lòng thử lại.");
    [AllowAnonymous] public IActionResult Status(int id) => id == 403 ? Denied() :
        View("Message", id == 404 ? "Không tìm thấy trang hoặc dữ liệu." : "Không thể hoàn tất yêu cầu.");
}


