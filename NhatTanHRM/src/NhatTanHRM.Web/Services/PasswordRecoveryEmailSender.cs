using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.Services;

public sealed class PasswordRecoveryMailOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; } = 587;
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "Nhật Tân Group";
}

public interface IPasswordRecoveryEmailSender
{
    bool IsConfigured { get; }
    Task SendOtpAsync(string recipient, string otp, CancellationToken ct);
}

public sealed class PasswordRecoveryEmailSender(IOptions<PasswordRecoveryMailOptions> options) : IPasswordRecoveryEmailSender
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.Value.Host) && options.Value.Port is > 0 and <= 65535 &&
        options.Value.Port != 465 && !string.IsNullOrWhiteSpace(options.Value.UserName) &&
        !string.IsNullOrWhiteSpace(options.Value.Password) && MailAddress.TryCreate(options.Value.FromAddress, out _);

    public async Task SendOtpAsync(string recipient, string otp, CancellationToken ct)
        => await SendAsync(recipient, "Nhật Tân Group - Mã xác nhận đặt lại mật khẩu",
            $"Mã OTP đặt lại mật khẩu của bạn là: {otp}\n\nMã có hiệu lực trong 10 phút và chỉ được xác nhận một lần.\nKhông cung cấp mã cho người khác. Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này.", ct);

    public Task SendTestAsync(string recipient, CancellationToken ct) => SendAsync(recipient,
        "Nhật Tân Group - Kiểm tra gửi email",
        "Đây là email kiểm tra chức năng gửi thư từ hệ thống HRMS đang chạy trên Linux.\nEmail này không thay đổi tài khoản, mật khẩu hoặc dữ liệu nhân sự.", ct);

    private async Task SendAsync(string recipient, string subject, string body, CancellationToken ct)
    {
        if (!IsConfigured) throw new InvalidOperationException("Chưa cấu hình email gửi OTP.");
        var settings = options.Value;
        using var message = new MailMessage
        {
            From = new MailAddress(settings.FromAddress, settings.FromName),
            Subject = subject,
            Body = body,
            IsBodyHtml = false,
            BodyEncoding = System.Text.Encoding.UTF8,
            SubjectEncoding = System.Text.Encoding.UTF8
        };
        message.To.Add(new MailAddress(recipient));
        using var smtp = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = true, UseDefaultCredentials = false,
            Credentials = new NetworkCredential(settings.UserName, settings.Password)
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        await smtp.SendMailAsync(message, timeout.Token);
    }
}
