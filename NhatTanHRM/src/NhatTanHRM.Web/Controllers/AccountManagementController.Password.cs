using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Controllers;

public partial class AccountManagementController
{
    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await PasswordResetTarget(id);
        if (user is null) return Forbid();
        ViewData["TargetUserId"] = user.Id;
        return View(new ResetAccountPasswordViewModel
        {
            UserName = user.UserName ?? "",
            ConcurrencyStamp = user.ConcurrencyStamp ?? ""
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, ResetAccountPasswordViewModel model)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var user = await PasswordResetTarget(id);
        if (user is null) return Forbid();
        ViewData["TargetUserId"] = user.Id;
        model.UserName = user.UserName ?? "";
        ModelState.Remove(nameof(model.UserName));
        if (!string.Equals(model.ConcurrencyStamp, user.ConcurrencyStamp, StringComparison.Ordinal))
        {
            Response.StatusCode = 409;
            ModelState.AddModelError("", "Tài khoản đã thay đổi. Vui lòng tải lại trang trước khi đổi mật khẩu.");
        }
        if (!ModelState.IsValid) return PasswordResetError(model);

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Code switch
                {
                    "ConcurrencyFailure" => "Tài khoản đã thay đổi. Vui lòng tải lại trang.",
                    "PasswordTooShort" => "Mật khẩu phải có ít nhất 8 ký tự.",
                    "PasswordRequiresLower" => "Mật khẩu phải có chữ thường.",
                    "PasswordRequiresUpper" => "Mật khẩu phải có chữ hoa.",
                    "PasswordRequiresDigit" => "Mật khẩu phải có chữ số.",
                    "PasswordRequiresNonAlphanumeric" => "Mật khẩu phải có ký tự đặc biệt.",
                    _ => "Không thể đổi mật khẩu. Kiểm tra yêu cầu mật khẩu hoặc tải lại trang."
                });
            return PasswordResetError(model);
        }

        // Identity rotates SecurityStamp in ResetPasswordAsync. Never audit a password, hash or token.
        await WritePermissionAudit(user.Id, "AccountPasswordReset", "AspNetUsers", user.Id, null,
            new { PasswordChanged = true, Reason = model.Reason.Trim() });
        await transaction.CommitAsync();
        TempData["Success"] = "Đã đổi mật khẩu tài khoản. Các phiên đăng nhập cũ sẽ hết hiệu lực.";
        return this.RecordSaved(user.Id, RedirectToAction(nameof(Index)));
    }

    private async Task<ApplicationUser?> PasswordResetTarget(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 450 || id == _userManager.GetUserId(User)) return null;
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return null;
        var superAdmin = await HttpContext.RequestServices.GetRequiredService<AuthorizationEngineV2>()
            .IsSuperAdminAsync(_userManager.GetUserId(User) ?? "", HttpContext.RequestAborted);
        if (!superAdmin && (await _userManager.IsInRoleAsync(user, "SuperAdmin") ||
            await RequestApprovalAccess.IsProtectedEmployee(_context, user.EmployeeID))) return null;
        return user;
    }

    private ViewResult PasswordResetError(ResetAccountPasswordViewModel model)
    {
        model.NewPassword = model.ConfirmPassword = "";
        ModelState.SetModelValue(nameof(model.NewPassword), "", "");
        ModelState.SetModelValue(nameof(model.ConfirmPassword), "", "");
        // Keep validation messages, while avoiding password values in a rendered response.
        ModelState.AddModelError("", "Mật khẩu chưa được thay đổi. Vui lòng kiểm tra và nhập lại mật khẩu mới.");
        return View("ResetPassword", model);
    }
}
