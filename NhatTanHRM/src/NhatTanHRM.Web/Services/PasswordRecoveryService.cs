using System.Data;
using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

// Persist encrypted challenges in Identity's existing token table; no new schema or startup writes.
public sealed class PasswordRecoveryService(ApplicationDbContext db, UserManager<ApplicationUser> users,
    IPasswordRecoveryEmailSender mail, IDataProtectionProvider protection, ILogger<PasswordRecoveryService> logger,
    TimeProvider? clock = null)
{
    private const string Provider = "EmailPasswordRecovery";
    private const string TokenName = "Challenge";
    private readonly IDataProtector stateProtector = protection.CreateProtector("QuanLyNhanSu.PasswordRecovery.State.v1");
    private readonly IDataProtector challengeProtector = protection.CreateProtector("QuanLyNhanSu.PasswordRecovery.Challenge.v1");
    private readonly IDataProtector resetProtector = protection.CreateProtector("QuanLyNhanSu.PasswordRecovery.Reset.v1");
    private DateTimeOffset Now => (clock ?? TimeProvider.System).GetUtcNow();
    public bool CanSend => mail.IsConfigured;

    private sealed record Ticket(string UserId, string Nonce, DateTimeOffset Expires);
    private sealed record Challenge(string Nonce, string Hash, string Stamp, string Email, DateTimeOffset Expires,
        DateTimeOffset NextSend, DateTimeOffset WindowStart, int Sends, int Attempts = 0, string? ResetNonce = null,
        DateTimeOffset? ResetExpires = null);

    private static string Nonce() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private static byte[] Hash(string nonce, string otp) => SHA256.HashData(Encoding.UTF8.GetBytes(nonce + ":" + otp));
    private string Protect(IDataProtector protector, object value) => protector.Protect(JsonSerializer.Serialize(value));
    private T? Read<T>(IDataProtector protector, string? value) where T : class
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 16000) return null;
        try { return JsonSerializer.Deserialize<T>(protector.Unprotect(value)); }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException) { return null; }
    }
    private string FakeChallenge() => Protect(challengeProtector, new Ticket(Guid.NewGuid().ToString("N"), Nonce(), Now.AddMinutes(10)));
    private bool Eligible(ApplicationUser? user) => user is { isActive: true } &&
        (user.LockoutEnd is null || user.LockoutEnd <= Now) && !string.IsNullOrWhiteSpace(user.Email) &&
        MailAddress.TryCreate(user.Email, out var address) && string.Equals(address.Address, user.Email, StringComparison.OrdinalIgnoreCase);
    private async Task<Challenge?> State(ApplicationUser user) =>
        Read<Challenge>(stateProtector, await users.GetAuthenticationTokenAsync(user, Provider, TokenName));
    private async Task Save(ApplicationUser user, Challenge state)
    {
        var result = await users.SetAuthenticationTokenAsync(user, Provider, TokenName, Protect(stateProtector, state));
        if (!result.Succeeded) throw new DbUpdateConcurrencyException("Tài khoản vừa thay đổi. Vui lòng thử lại.");
    }
    private bool Matches(ApplicationUser user, Challenge state) => Eligible(user) && state.Expires > Now &&
        state.Stamp == user.SecurityStamp && state.Email == users.NormalizeEmail(user.Email);

    public async Task<string> BeginAsync(string userName, CancellationToken ct = default)
    {
        if (!CanSend) return FakeChallenge();
        ApplicationUser? user;
        Challenge state;
        string otp;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            user = await users.FindByNameAsync(userName.Trim());
            if (!Eligible(user)) return FakeChallenge();
            var previous = await State(user!);
            if (previous is not null && previous.Stamp == user!.SecurityStamp && previous.Email == users.NormalizeEmail(user.Email))
            {
                if (previous.NextSend > Now || previous.WindowStart.AddHours(1) > Now && previous.Sends >= 3)
                    return Protect(challengeProtector, new Ticket(user.Id, previous.Nonce, previous.Expires));
            }
            var withinWindow = previous is not null && previous.WindowStart.AddHours(1) > Now;
            otp = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6", CultureInfo.InvariantCulture);
            var nonce = Nonce();
            state = new(nonce, Convert.ToHexString(Hash(nonce, otp)), user!.SecurityStamp ?? "", users.NormalizeEmail(user.Email)!,
                Now.AddMinutes(10), Now.AddMinutes(1), withinWindow ? previous!.WindowStart : Now, withinWindow ? previous!.Sends + 1 : 1);
            await Save(user, state);
            await transaction.CommitAsync(ct);
        }
        try { await mail.SendOtpAsync(user!.Email!, otp, ct); }
        catch (Exception error) when (error is SmtpException or InvalidOperationException or OperationCanceledException or ArgumentException)
        {
            // Never log recipient, OTP, Identity token, password or the SMTP exception payload.
            logger.LogWarning("Không gửi được email khôi phục mật khẩu ({FailureType}).", error.GetType().Name);
            return FakeChallenge();
        }
        return Protect(challengeProtector, new Ticket(user!.Id, state.Nonce, state.Expires));
    }

    public async Task<string?> VerifyAsync(string? challenge, string otp, CancellationToken ct = default)
    {
        var ticket = Read<Ticket>(challengeProtector, challenge);
        if (ticket is null || ticket.Expires <= Now) return null;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await users.FindByIdAsync(ticket.UserId);
        if (user is null) return null;
        var state = await State(user);
        if (state is null || !Matches(user, state) || state.Nonce != ticket.Nonce || state.Attempts >= 5 || state.ResetNonce is not null) return null;
        var valid = otp.Length == 6 && otp.All(char.IsAsciiDigit) &&
            CryptographicOperations.FixedTimeEquals(Hash(state.Nonce, otp), Convert.FromHexString(state.Hash));
        if (!valid)
        {
            await Save(user, state with { Attempts = state.Attempts + 1 });
            await transaction.CommitAsync(ct);
            return null;
        }
        var nonce = Nonce();
        var expires = Now.AddMinutes(5) < state.Expires ? Now.AddMinutes(5) : state.Expires;
        await Save(user, state with { Hash = "", ResetNonce = nonce, ResetExpires = expires });
        await transaction.CommitAsync(ct);
        return Protect(resetProtector, new Ticket(user.Id, nonce, expires));
    }

    private async Task<ApplicationUser?> ResetUser(string? grant)
    {
        var ticket = Read<Ticket>(resetProtector, grant);
        if (ticket is null || ticket.Expires <= Now) return null;
        var user = await users.FindByIdAsync(ticket.UserId);
        if (user is null) return null;
        var state = await State(user);
        return state is not null && Matches(user, state) && state.ResetNonce == ticket.Nonce && state.ResetExpires > Now ? user : null;
    }
    public async Task<bool> CanResetAsync(string? grant) => await ResetUser(grant) is not null;

    public async Task<IdentityResult> ResetAsync(string? grant, string password, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var user = await ResetUser(grant);
        if (user is null) return IdentityResult.Failed(new IdentityError { Code = "InvalidRecovery", Description = "Mã xác nhận đã hết hạn hoặc không hợp lệ. Vui lòng bắt đầu lại." });
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded) return result;
        var removed = await users.RemoveAuthenticationTokenAsync(user, Provider, TokenName);
        if (!removed.Succeeded) throw new DbUpdateConcurrencyException("Tài khoản vừa thay đổi. Vui lòng thử lại.");
        db.AuditLogs.Add(new AuditLog
        {
            UserID = user.Id, UserName = user.UserName, EmployeeID = user.EmployeeID,
            EntityName = "AspNetUsers", EntityID = user.Id, Action = "RecoverPassword",
            Description = "Tài khoản đặt lại mật khẩu bằng OTP qua email", NewValues = "{\"PasswordChanged\":true,\"Method\":\"EmailOtp\"}"
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return IdentityResult.Success;
    }
}
