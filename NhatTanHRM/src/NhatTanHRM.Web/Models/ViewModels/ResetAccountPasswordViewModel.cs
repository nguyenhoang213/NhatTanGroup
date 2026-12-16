using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class ResetAccountPasswordViewModel
{
    public string UserName { get; set; } = "";

    [Required(ErrorMessage = "Thiếu phiên bản tài khoản. Vui lòng tải lại trang.")]
    [StringLength(256)]
    public string ConcurrencyStamp { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Mật khẩu phải có từ 8 đến 100 ký tự.")]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập lại mật khẩu mới.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Mật khẩu nhập lại không khớp.")]
    public string ConfirmPassword { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập lý do đổi mật khẩu.")]
    [StringLength(1000, ErrorMessage = "Lý do không được vượt quá 1.000 ký tự.")]
    public string Reason { get; set; } = "";
}
