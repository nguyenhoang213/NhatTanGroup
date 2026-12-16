using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập."), StringLength(256)]
    public string UserName { get; set; } = "";
}
public sealed class VerifyPasswordOtpViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mã OTP."), RegularExpression("^[0-9]{6}$", ErrorMessage = "Mã OTP gồm 6 chữ số.")]
    public string Otp { get; set; } = "";
}
public sealed class RecoverPasswordViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới."), StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu phải có từ 8 đến 100 ký tự."), DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới."), DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    public string ConfirmPassword { get; set; } = "";
}
