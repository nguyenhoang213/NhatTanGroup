using Microsoft.AspNetCore.Identity;
namespace NhatTanWebsite.Services;
public sealed class VietnameseIdentityErrors : IdentityErrorDescriber
{
    private static IdentityError Error(string code,string message)=>new(){Code=code,Description=message};
    public override IdentityError DefaultError()=>Error("DefaultError","Không thể lưu tài khoản. Vui lòng thử lại.");
    public override IdentityError DuplicateEmail(string email)=>Error("DuplicateEmail","Email đã được sử dụng.");
    public override IdentityError DuplicateUserName(string userName)=>Error("DuplicateUserName","Tên đăng nhập đã được sử dụng.");
    public override IdentityError InvalidEmail(string? email)=>Error("InvalidEmail","Email không hợp lệ.");
    public override IdentityError InvalidUserName(string? userName)=>Error("InvalidUserName","Tên đăng nhập không hợp lệ.");
    public override IdentityError PasswordTooShort(int length)=>Error("PasswordTooShort",$"Mật khẩu phải có ít nhất {length} ký tự.");
    public override IdentityError PasswordRequiresDigit()=>Error("PasswordRequiresDigit","Mật khẩu cần có chữ số.");
    public override IdentityError PasswordRequiresLower()=>Error("PasswordRequiresLower","Mật khẩu cần có chữ thường.");
    public override IdentityError PasswordRequiresUpper()=>Error("PasswordRequiresUpper","Mật khẩu cần có chữ hoa.");
    public override IdentityError PasswordRequiresNonAlphanumeric()=>Error("PasswordRequiresNonAlphanumeric","Mật khẩu cần có ký tự đặc biệt.");
    public override IdentityError ConcurrencyFailure()=>Error("ConcurrencyFailure","Tài khoản đã thay đổi. Vui lòng tải lại.");
}
