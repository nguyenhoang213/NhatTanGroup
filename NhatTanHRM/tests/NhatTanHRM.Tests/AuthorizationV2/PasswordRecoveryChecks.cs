using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class PasswordRecoveryChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });
        services.AddDbContext<ApplicationDbContext>(options => options.UseInMemoryDatabase("recovery-" + Guid.NewGuid())
            .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        services.AddIdentityCore<ApplicationUser>(options => { options.Password.RequiredLength = 8; options.Password.RequireNonAlphanumeric = false; })
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var keys = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
        var sender = new FakeMail();
        var clock = new RecoveryClock();
        PasswordRecoveryService Recovery() => new(db, users, sender, keys, NullLogger<PasswordRecoveryService>.Instance, clock);
        var recovery = Recovery();
        var account = new ApplicationUser { Id = "recovery-account", UserName = "recovery-user", Email = "fixture@example.test", isActive = true };
        var noEmail = new ApplicationUser { Id = "no-email", UserName = "no-email-user", isActive = true };
        var other = new ApplicationUser { Id = "other-recovery", UserName = "other-recovery-user", Email = "other@example.test", isActive = true };
        check("RAM recovery accounts created", (await users.CreateAsync(account, "OldPassword123")).Succeeded &&
            (await users.CreateAsync(noEmail, "OldPassword123")).Succeeded && (await users.CreateAsync(other, "OldPassword123")).Succeeded);
        var fake = await recovery.BeginAsync(noEmail.UserName!);
        check("Account without email cannot receive OTP or create challenge state", sender.Count == 0 && !await db.UserTokens.AnyAsync());
        check("Account without email cannot verify OTP", await recovery.VerifyAsync(fake, "123456") is null);
        fake = await recovery.BeginAsync("unknown-recovery-user");
        check("Unknown account cannot receive OTP", sender.Count == 0 && await recovery.VerifyAsync(fake, "123456") is null);
        sender.IsConfigured = false;
        fake = await recovery.BeginAsync(account.UserName!);
        check("Missing SMTP configuration disables issuing OTP", !recovery.CanSend && sender.Count == 0 && !await db.UserTokens.AnyAsync());
        sender.IsConfigured = true;

        var challenge = await recovery.BeginAsync(account.UserName!);
        var otp = sender.LastOtp;
        check("OTP sends only to stored account email with six digits", sender.Count == 1 && sender.LastRecipient == account.Email && otp.Length == 6 && otp.All(char.IsAsciiDigit));
        var stored = await users.GetAuthenticationTokenAsync(account, "EmailPasswordRecovery", "Challenge");
        check("Recovery state in Identity token table is protected", stored is not null && !stored.StartsWith('{') && stored != otp);
        await recovery.BeginAsync(account.UserName!);
        check("Immediate resend is throttled per account", sender.Count == 1);
        check("Tampered recovery challenge is rejected", await recovery.VerifyAsync(challenge + "tampered", otp) is null);
        var wrong = otp == "000000" ? "111111" : "000000";
        check("Wrong OTP cannot authorize password reset", await recovery.VerifyAsync(challenge, wrong) is null && !await recovery.CanResetAsync(challenge));
        var grant = await Recovery().VerifyAsync(challenge, otp);
        check("Challenge survives a new service instance", grant is not null);
        check("Verified OTP cannot be verified twice", await recovery.VerifyAsync(challenge, otp) is null);
        check("Unverified challenge cannot be used as reset grant", !(await recovery.ResetAsync(challenge, "NewPassword123")).Succeeded);
        var stamp = account.SecurityStamp;
        check("Weak recovery password is rejected without losing credential", !(await recovery.ResetAsync(grant, "weak")).Succeeded && await users.CheckPasswordAsync(account, "OldPassword123"));
        check("Verified recovery grant remains valid after password validation error", await recovery.CanResetAsync(grant));
        check("Verified OTP grant resets password through Identity", (await recovery.ResetAsync(grant, "NewPassword123")).Succeeded);
        check("Recovery rotates security stamp and invalidates old password", account.SecurityStamp != stamp &&
            !await users.CheckPasswordAsync(account, "OldPassword123") && await users.CheckPasswordAsync(account, "NewPassword123"));
        check("Successful recovery consumes grant and stored challenge", !(await recovery.ResetAsync(grant, "OtherPassword123")).Succeeded &&
            await users.GetAuthenticationTokenAsync(account, "EmailPasswordRecovery", "Challenge") is null);
        var audit = await db.AuditLogs.SingleAsync(log => log.Action == "RecoverPassword");
        check("Password recovery audit excludes OTP, tokens and passwords", audit.EntityID == account.Id && audit.NewValues!.Contains("EmailOtp") &&
            !audit.NewValues.Contains(otp) && !audit.NewValues.Contains("NewPassword123") && !audit.NewValues.Contains(grant!));

        challenge = await recovery.BeginAsync(account.UserName!);
        otp = sender.LastOtp;
        wrong = otp == "000000" ? "111111" : "000000";
        for (var attempt = 0; attempt < 5; attempt++)
            check("Incorrect OTP attempt " + (attempt + 1) + " is denied", await Recovery().VerifyAsync(challenge, wrong) is null);
        check("Five wrong attempts disable even the correct OTP", await Recovery().VerifyAsync(challenge, otp) is null);
        clock.Advance(TimeSpan.FromSeconds(61));
        var next = await recovery.BeginAsync(account.UserName!);
        check("Resend invalidates the prior challenge", await recovery.VerifyAsync(challenge, sender.LastOtp) is null);
        grant = await recovery.VerifyAsync(next, sender.LastOtp);
        clock.Advance(TimeSpan.FromMinutes(6));
        check("Verified reset grant expires after five minutes", grant is not null && !await recovery.CanResetAsync(grant) && !(await recovery.ResetAsync(grant, "ExpiredPassword123")).Succeeded);

        challenge = await recovery.BeginAsync(other.UserName!);
        otp = sender.LastOtp;
        clock.Advance(TimeSpan.FromMinutes(11));
        check("OTP expires after ten minutes", await recovery.VerifyAsync(challenge, otp) is null);
        challenge = await recovery.BeginAsync(other.UserName!);
        otp = sender.LastOtp;
        await users.SetEmailAsync(other, "changed@example.test");
        check("Changing account email invalidates outstanding OTP", await recovery.VerifyAsync(challenge, otp) is null);
        challenge = await recovery.BeginAsync(other.UserName!);
        otp = sender.LastOtp;
        other.isActive = false;
        await users.UpdateAsync(other);
        check("Disabling account invalidates outstanding OTP", await recovery.VerifyAsync(challenge, otp) is null);
        var sent = sender.Count;
        await recovery.BeginAsync(other.UserName!);
        check("Disabled account receives no recovery mail", sender.Count == sent);

        var settings = new PasswordRecoveryMailOptions { Host = "smtp.gmail.com", Port = 587, UserName = "fixture@gmail.com", FromAddress = "fixture@gmail.com", Password = "fixture-app-password" };
        check("Gmail sender is configured with STARTTLS and default company display name", new PasswordRecoveryEmailSender(Options.Create(settings)).IsConfigured && settings.FromName == "Nhật Tân Group");
        settings.Password = "";
        check("Gmail sender cannot activate without an App Password", !new PasswordRecoveryEmailSender(Options.Create(settings)).IsConfigured);
    }

    private sealed class FakeMail : IPasswordRecoveryEmailSender
    {
        public bool IsConfigured { get; set; } = true;
        public int Count { get; private set; }
        public string LastOtp { get; private set; } = "";
        public string LastRecipient { get; private set; } = "";
        public Task SendOtpAsync(string recipient, string otp, CancellationToken ct) { Count++; LastOtp = otp; LastRecipient = recipient; return Task.CompletedTask; }
    }
    private sealed class RecoveryClock : TimeProvider
    {
        private DateTimeOffset now = new(2026, 12, 7, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan duration) => now += duration;
    }
}
