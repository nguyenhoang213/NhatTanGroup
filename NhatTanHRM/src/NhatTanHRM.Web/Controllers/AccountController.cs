
using NhatTanHRM.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Data;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers
{
    public partial class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly PasswordRecoveryService recovery;
        private readonly BrowserPushStore? browserPush;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager, ApplicationDbContext context, PasswordRecoveryService recovery, BrowserPushStore? browserPush = null)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _context = context;
            this.recovery = recovery;
            this.browserPush = browserPush;
        }

        // Hiển thị trang đăng nhập
        [AllowAnonymous, HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        // Xử lý đăng nhập
        [AllowAnonymous, HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            string userName,
            string password,
            bool rememberMe = false)
        {
            ViewBag.UserName = userName;
            ViewBag.RememberMe = rememberMe;
            if (string.IsNullOrWhiteSpace(userName) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Vui lòng nhập đầy đủ tài khoản và mật khẩu.";
                return View();
            }

            // Tìm tài khoản
            var user = await _userManager.FindByNameAsync(userName);

            if (user == null)
            {
                ViewBag.Error = "Tài khoản hoặc mật khẩu không chính xác.";
                return View();
            }

            // Kiểm tra trạng thái tài khoản
            if (!user.isActive)
            {
                ViewBag.Error = "Tài khoản của bạn đã bị khóa. Vui lòng liên hệ quản trị viên.";
                return View();
            }

            // Kiểm tra đăng nhập
            var result = await _signInManager.PasswordSignInAsync(
                userName,
                password,
                isPersistent: rememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                return RedirectToAction("Index", "Home");
            }

            if (result.IsLockedOut)
            {
                ViewBag.Error = "Tài khoản đã bị khóa do đăng nhập sai quá nhiều lần.";
                return View();
            }

            ViewBag.Error = "Tài khoản hoặc mật khẩu không chính xác.";
            return View();
        }

        // Trang từ chối truy cập
        [AllowAnonymous, HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        // Đăng xuất
        [Authorize, HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout(string? browserPushEndpoint = null)
        {
            var userId = _userManager.GetUserId(User);
            if (userId is not null && BrowserPushSender.IsSupportedEndpoint(browserPushEndpoint))
                browserPush?.Unsubscribe(browserPushEndpoint!, userId);
            await _signInManager.SignOutAsync();

            return RedirectToAction("Login", "Account");
        }

        [Authorize, HttpGet]
        public async Task<IActionResult> ChangePassword()
        {
            var user = await _userManager.GetUserAsync(User);
            return user is { isActive: true } &&
                (user.LockoutEnd is null || user.LockoutEnd <= DateTimeOffset.UtcNow)
                ? View(new ChangePasswordViewModel()) : Forbid();
        }

        [Authorize, HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);
            var user = await _userManager.GetUserAsync(User);
            if (user is null || !user.isActive ||
                user.LockoutEnd is { } lockedUntil && lockedUntil > DateTimeOffset.UtcNow) return Forbid();
            await using var transaction = await _context.Database.BeginTransactionAsync();
            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors) ModelState.AddModelError("", error.Code switch
                {
                    "PasswordMismatch" => "Mật khẩu hiện tại không đúng.",
                    "PasswordRequiresLower" => "Mật khẩu mới phải có chữ thường.",
                    "PasswordRequiresUpper" => "Mật khẩu mới phải có chữ hoa.",
                    "PasswordRequiresDigit" => "Mật khẩu mới phải có chữ số.",
                    "PasswordTooShort" => "Mật khẩu mới phải có ít nhất 8 ký tự.",
                    _ => "Không thể đổi mật khẩu. Vui lòng kiểm tra lại hoặc tải lại trang."
                });
                return View(model);
            }
            _context.AuditLogs.Add(new AuditLog
            {
                UserID = user.Id, UserName = user.UserName, EmployeeID = user.EmployeeID,
                EntityName = "AspNetUsers", EntityID = user.Id, Action = "ChangePassword",
                Description = "Tài khoản tự đổi mật khẩu", NewValues = "{\"PasswordChanged\":true}"
            });
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            await _signInManager.RefreshSignInAsync(user);
            TempData["Success"] = "Đã cập nhật mật khẩu.";
            if (Request.Headers["X-Record-Modal"] == "1")
            {
                TempData.Remove("Success");
                return Json(new { success = true, closeModal = true, message = "Đã cập nhật mật khẩu." });
            }
            return RedirectToAction(nameof(ChangePassword));
        }
    }
}
