using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Controllers;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public partial class AccountController
{
    private const string RecoveryCookie = "HN.PasswordRecovery";
    private void SetRecoveryCookie(string ticket) => Response.Cookies.Append(RecoveryCookie, ticket, new CookieOptions
    { HttpOnly = true, Secure = Request.IsHttps, SameSite = SameSiteMode.Strict, IsEssential = true, Path = "/", MaxAge = TimeSpan.FromMinutes(10) });
    private void ClearRecoveryCookie() => Response.Cookies.Delete(RecoveryCookie, new CookieOptions { Path = "/" });
    private bool RecoveryError(Exception error) => error is DbUpdateConcurrencyException ||
        error is Microsoft.Data.SqlClient.SqlException { Number: 1205 } ||
        error is DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 } };

    [AllowAnonymous, HttpGet]
    public IActionResult ForgotPassword()
    {
        ViewBag.MailConfigured = recovery.CanSend;
        return View(new ForgotPasswordViewModel());
    }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("password-recovery-send")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct)
    {
        ViewBag.MailConfigured = recovery.CanSend;
        if (!recovery.CanSend) ModelState.AddModelError("", "Chức năng gửi email chưa sẵn sàng. Vui lòng liên hệ quản trị viên.");
        if (!ModelState.IsValid) return View(model);
        try
        {
            SetRecoveryCookie(await recovery.BeginAsync(model.UserName, ct));
            return RedirectToAction(nameof(VerifyPasswordOtp));
        }
        catch (Exception error) when (RecoveryError(error))
        {
            ModelState.AddModelError("", "Yêu cầu đang được xử lý. Vui lòng thử lại sau.");
            return View(model);
        }
    }
    [AllowAnonymous, HttpGet]
    public IActionResult VerifyPasswordOtp() => Request.Cookies.ContainsKey(RecoveryCookie)
        ? View(new VerifyPasswordOtpViewModel()) : RedirectToAction(nameof(ForgotPassword));

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("password-recovery-check")]
    public async Task<IActionResult> VerifyPasswordOtp(VerifyPasswordOtpViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var grant = await recovery.VerifyAsync(Request.Cookies[RecoveryCookie], model.Otp, ct);
            if (grant is not null)
            {
                SetRecoveryCookie(grant);
                return RedirectToAction(nameof(RecoverPassword));
            }
            ModelState.AddModelError(nameof(model.Otp), "Mã OTP không đúng, đã hết hạn hoặc không thể sử dụng. Nhập sai tối đa 5 lần; sau đó cần yêu cầu mã mới.");
        }
        catch (Exception error) when (RecoveryError(error)) { ModelState.AddModelError("", "Yêu cầu đang được xử lý. Vui lòng thử lại sau."); }
        return View(model);
    }
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> RecoverPassword()
    {
        if (await recovery.CanResetAsync(Request.Cookies[RecoveryCookie])) return View(new RecoverPasswordViewModel());
        ClearRecoveryCookie();
        TempData["RecoveryError"] = "Phiên xác nhận đã hết hạn. Vui lòng yêu cầu mã OTP mới.";
        return RedirectToAction(nameof(ForgotPassword));
    }
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("password-recovery-check")]
    public async Task<IActionResult> RecoverPassword(RecoverPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            var result = await recovery.ResetAsync(Request.Cookies[RecoveryCookie], model.NewPassword, ct);
            if (result.Succeeded)
            {
                ClearRecoveryCookie();
                TempData["Success"] = "Đã đặt lại mật khẩu. Vui lòng đăng nhập bằng mật khẩu mới.";
                return RedirectToAction(nameof(Login));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Code switch
                {
                    "PasswordTooShort" => "Mật khẩu phải có ít nhất 8 ký tự.",
                    "PasswordRequiresLower" => "Mật khẩu phải có chữ thường.",
                    "PasswordRequiresUpper" => "Mật khẩu phải có chữ hoa.",
                    "PasswordRequiresDigit" => "Mật khẩu phải có chữ số.",
                    "InvalidRecovery" => "Phiên xác nhận không hợp lệ hoặc đã hết hạn. Vui lòng yêu cầu OTP mới.",
                    _ => "Không thể đặt lại mật khẩu. Vui lòng kiểm tra mật khẩu hoặc bắt đầu lại."
                });
        }
        catch (Exception error) when (RecoveryError(error)) { ModelState.AddModelError("", "Tài khoản vừa thay đổi. Vui lòng bắt đầu lại."); }
        return View(model);
    }
}
