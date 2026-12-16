using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanMail.Data;
using NhatTanMail.Services;

namespace NhatTanMail.Controllers;

[Authorize, Route("api/settings")]
public sealed class SettingsController(UserManager<MailUser> users, SignInManager<MailUser> signIn,
    MailDb db, MailOptions options, MailContent content, MailPreferencesProvisioner provisioner,
    MailcowApi mailcow, Microsoft.AspNetCore.DataProtection.IDataProtectionProvider protection, LoginSessions sessions) : Controller
{
    private async Task<MailUser> CurrentAsync() => (await users.GetUserAsync(User))!;

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var user = await CurrentAsync();
        var rules = await UserRulesAsync(user.Id, ct);
        var preferences = await db.Settings.Where(x => x.OwnerId == user.Id && x.Kind == "preference")
            .ToDictionaryAsync(x => x.Key, x => x.Value, ct);
        return Json(new { user.DisplayName, user.Email, user.Branch, user.Department, user.Signature,
            user.Theme, user.ReadingMode, user.Notifications, user.TwoFactorEnabled, rules, preferences,
            mailSettings = options.Demo || user.MailProvisioned,
            passwordMinimumLength = users.Options.Password.RequiredLength, options.Demo });
    }

    [HttpPost]
    public async Task<IActionResult> Save([FromBody] Preferences input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.DisplayName) || input.DisplayName.Length > 120 || input.Signature?.Length > 10000
            || input.Theme is not ("light" or "dark") || input.ReadingMode is not ("page" or "split") ||
            (input.Language is not null && input.Language is not ("vi" or "en")))
            return BadRequest(new { error = "Cài đặt không hợp lệ." });
        var user = await CurrentAsync();
        var forward = input.Forward?.Trim() ?? "";
        var away = input.Away?.Trim() ?? "";
        if (away.Length > 2000 || away.Contains('\0') || forward.Length > 254 || (forward.Length > 0 &&
            (!MimeKit.MailboxAddress.TryParse(forward, out var parsed) || parsed.Address != forward || !forward.Contains('@') ||
             forward.Equals(user.Email, StringComparison.OrdinalIgnoreCase))))
            return BadRequest(new { error = "Nội dung tự trả lời hoặc địa chỉ chuyển tiếp không hợp lệ." });
        if (options.Demo && forward.Length > 0 &&
            !await db.Users.AnyAsync(x => x.NormalizedEmail == forward.ToUpperInvariant() && !x.Disabled, ct))
            return BadRequest(new { error = "Địa chỉ chuyển tiếp Demo phải là tài khoản nội bộ đang hoạt động." });
        var mailSettingsChanged = !options.Demo && user.MailProvisioned &&
            (away != await ReadPreferenceAsync(user.Id, "away", ct) || forward != await ReadPreferenceAsync(user.Id, "forward", ct));
        if (mailSettingsChanged && await ApplyAsync(user, away, forward, await UserRulesAsync(user.Id, ct), ct) is { } failure)
            return failure;
        user.DisplayName = input.DisplayName.Trim();
        user.Signature = content.Clean(input.Signature);
        user.Theme = input.Theme;
        user.ReadingMode = input.ReadingMode;
        user.Notifications = input.Notifications;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
            return Conflict(new { error = "Không thể cập nhật tài khoản." });
        if (options.Demo || mailSettingsChanged)
        {
            await SetAsync(user.Id, "away", away, ct);
            await SetAsync(user.Id, "forward", forward, ct);
            await db.SaveChangesAsync(ct);
        }
        if (input.Language is { } language)
        {
            await SetAsync(user.Id, "language", language, ct);
            await db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    private async Task<IReadOnlyList<MailRule>> UserRulesAsync(string owner, CancellationToken ct) =>
        await db.Rules.Where(x => x.OwnerId == owner && (x.Target == "spam" || x.Target == "archive" || x.Target == "important"))
            .OrderBy(x => x.Id).ToListAsync(ct);

    private async Task<string> ReadPreferenceAsync(string owner, string key, CancellationToken ct) =>
        await db.Settings.Where(x => x.OwnerId == owner && x.Kind == "preference" && x.Key == key)
            .Select(x => x.Value).SingleOrDefaultAsync(ct) ?? "";

    private async Task<IActionResult?> ApplyAsync(MailUser user, string away, string forward, IReadOnlyList<MailRule> rules, CancellationToken ct)
    {
        try { await provisioner.ApplyAsync(user, away, forward, rules, ct); }
        catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
        catch (HttpRequestException) { return StatusCode(502, new { error = "Không kết nối được Mailcow." }); }
        return null;
    }

    private async Task SetAsync(string userId, string key, string value, CancellationToken ct)
    {
        var setting = await db.Settings.SingleOrDefaultAsync(x => x.OwnerId == userId && x.Kind == "preference" && x.Key == key, ct);
        if (setting is null)
            db.Settings.Add(new MailSetting { OwnerId = userId, Kind = "preference", Key = key, Value = value });
        else
            setting.Value = value;
    }

    [HttpPost("password")]
    public async Task<IActionResult> Password([FromBody] PasswordInput input, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(input.Current) || string.IsNullOrEmpty(input.NewPassword) || input.NewPassword.Length > 200)
            return BadRequest();
        var user = await CurrentAsync();
        if (!options.Demo && user.MailProvisioned)
        {
            if (!await users.CheckPasswordAsync(user, input.Current))
                return BadRequest(new { error = "Mật khẩu hiện tại không hợp lệ." });
            foreach (var validator in users.PasswordValidators)
            {
                var validation = await validator.ValidateAsync(users, user, input.NewPassword);
                if (!validation.Succeeded)
                    return BadRequest(new { error = string.Join(" ", validation.Errors.Select(x => x.Description)) });
            }
            try
            {
                await mailcow.CallAsync("edit/mailbox", new { items = new[] { user.Email },
                    attr = new { password = input.NewPassword, password2 = input.NewPassword } }, ct);
                user.MailSecret = MailPassword.Protect(input.NewPassword, protection);
            }
            catch (InvalidOperationException ex) { return BadRequest(new { error = ex.Message }); }
            catch (HttpRequestException) { return StatusCode(502, new { error = "Không kết nối được Mailcow." }); }
        }
        var result = await users.ChangePasswordAsync(user, input.Current, input.NewPassword);
        if (!result.Succeeded)
            return BadRequest(new { error = string.Join(" ", result.Errors.Select(x => x.Description)) });
        await signIn.RefreshSignInAsync(user);
        return NoContent();
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> Sessions(CancellationToken ct) => Json(await sessions.ListAsync(User, ct));

    [HttpDelete("sessions/{id}")]
    public async Task<IActionResult> RevokeSession(string id, CancellationToken ct)
    {
        if (!Guid.TryParseExact(id, "N", out _) || User.FindFirst(LoginSessions.ClaimType)?.Value == id)
            return BadRequest(new { error = "Chọn một phiên đăng nhập khác." });
        await sessions.RevokeAsync(User, id, ct);
        return NoContent();
    }

    [HttpPost("sessions/revoke")]
    public async Task<IActionResult> Revoke(CancellationToken ct)
    {
        await sessions.RevokeOthersAsync(User, ct);
        return NoContent();
    }

    [HttpPost("totp/key")]
    public async Task<IActionResult> CreateKey()
    {
        var user = await CurrentAsync();
        if (user.TwoFactorEnabled)
            return Conflict(new { error = "Xác thực hai lớp đã bật." });
        if (await users.GetAuthenticatorKeyAsync(user) is null)
        {
            Seed.Ensure(await users.ResetAuthenticatorKeyAsync(user));
            await signIn.RefreshSignInAsync(user);
        }
        return Json(new { key = await users.GetAuthenticatorKeyAsync(user) });
    }

    [HttpPost("totp")]
    public async Task<IActionResult> Totp([FromBody] TotpInput input)
    {
        var user = await CurrentAsync();
        if (string.IsNullOrWhiteSpace(input.Code) ||
            !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider,
                input.Code.Replace(" ", "").Replace("-", "")))
            return BadRequest(new { error = "Mã xác thực không hợp lệ." });
        Seed.Ensure(await users.SetTwoFactorEnabledAsync(user, input.Enable));
        Seed.Ensure(await users.UpdateSecurityStampAsync(user));
        var codes = input.Enable ? await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 8) : null;
        await signIn.RefreshSignInAsync(user);
        return input.Enable ? Json(new { recoveryCodes = codes }) : NoContent();
    }

    [HttpPost("rules")]
    public async Task<IActionResult> Rule([FromBody] RuleInput input, CancellationToken ct)
    {
        var user = await CurrentAsync();
        var sender = input.Sender?.Trim() ?? "";
        var subject = input.Subject?.Trim() ?? "";
        var target = input.Target?.Trim() ?? "";
        if ((sender.Length == 0 && subject.Length == 0) || sender.Length > 254 || subject.Length > 200 ||
            target is not ("spam" or "archive" or "important"))
            return BadRequest(new { error = "Điều kiện hoặc thao tác bộ lọc không hợp lệ." });
        var rules = await UserRulesAsync(user.Id, ct);
        if (rules.Count >= 30)
            return BadRequest(new { error = "Tối đa 30 bộ lọc cho mỗi hộp thư." });
        var rule = new MailRule { OwnerId = user.Id, Sender = sender, Subject = subject, Target = target };
        var result = await ApplyAsync(user, await ReadPreferenceAsync(user.Id, "away", ct),
            await ReadPreferenceAsync(user.Id, "forward", ct), [..rules, rule], ct);
        if (result is not null)
            return result;
        db.Rules.Add(rule);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("rules/{id:int}")]
    public async Task<IActionResult> DeleteRule(int id, CancellationToken ct)
    {
        var user = await CurrentAsync();
        var rule = await db.Rules.SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == user.Id &&
            (x.Target == "spam" || x.Target == "archive" || x.Target == "important"), ct);
        if (rule is null)
            return NotFound();
        var rules = await UserRulesAsync(user.Id, ct);
        var result = await ApplyAsync(user, await ReadPreferenceAsync(user.Id, "away", ct),
            await ReadPreferenceAsync(user.Id, "forward", ct), rules.Where(x => x.Id != id).ToArray(), ct);
        if (result is not null)
            return result;
        db.Rules.Remove(rule);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("avatar")]
    public async Task<IActionResult> Avatar()
    {
        var user = await CurrentAsync();
        return user.Avatar is null ? NotFound() : File(user.Avatar, user.AvatarType!);
    }

    [HttpPost("avatar"), RequestSizeLimit(1100000)]
    public async Task<IActionResult> Avatar(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length is < 12 or > 1000000)
            return BadRequest(new { error = "Ảnh tối đa 1 MB." });
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        var type = bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ? "image/png" :
            bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 }) ? "image/jpeg" : null;
        if (type is null)
            return BadRequest(new { error = "Chọn tệp ảnh PNG hoặc JPEG." });
        var user = await CurrentAsync();
        user.Avatar = bytes;
        user.AvatarType = type;
        Seed.Ensure(await users.UpdateAsync(user));
        return NoContent();
    }
}

public record Preferences(string? DisplayName, string? Signature, string? Theme, string? ReadingMode,
    bool Notifications, string? Away, string? Forward, string? Language);
public record PasswordInput(string? Current, string? NewPassword);
public record TotpInput(string? Code, bool Enable);
public record RuleInput(string? Sender, string? Subject, string? Target);
