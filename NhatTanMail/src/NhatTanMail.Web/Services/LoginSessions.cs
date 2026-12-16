using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NhatTanMail.Data;

namespace NhatTanMail.Services;

public sealed class LoginSessions(MailDb db, IOptions<IdentityOptions> options)
{
    public const string ClaimType = "nhattan.session";
    private const string Kind = "login-session";

    public async Task RegisterAsync(CookieSigningInContext context)
    {
        if (context.Principal?.Identity is not ClaimsIdentity identity)
            return;
        var owner = UserId(context.Principal);
        if (owner is null)
            return;
        var previous = context.HttpContext.User;
        var current = owner == UserId(previous) ? previous.FindFirstValue(ClaimType) : null;
        var existing = current is null ? null : await FindAsync(owner, current, context.HttpContext.RequestAborted);
        var stamp = Stamp(context.Principal);
        if (existing is not null)
        {
            var info = Parse(existing.Value);
            existing.Value = JsonSerializer.Serialize(info with { Stamp = stamp });
        }
        else
        {
            var now = DateTimeOffset.UtcNow;
            var existingSessions = await db.Settings.Where(x => x.OwnerId == owner && x.Kind == Kind).ToListAsync(context.HttpContext.RequestAborted);
            db.Settings.RemoveRange(existingSessions.Where(x => Parse(x.Value).Expires <= now));
            var client = context.Request.Headers.UserAgent.ToString();
            var session = new Session(now, now.AddDays(7), client[..Math.Min(client.Length, 240)],
                context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", stamp);
            current = Guid.NewGuid().ToString("N");
            db.Settings.Add(new MailSetting { OwnerId = owner, Kind = Kind, Key = current, Value = JsonSerializer.Serialize(session) });
        }
        identity.AddClaim(new Claim(ClaimType, current!));
        await db.SaveChangesAsync(context.HttpContext.RequestAborted);
    }

    public async Task<bool> IsActiveAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var owner = UserId(principal);
        var id = principal.FindFirstValue(ClaimType);
        if (owner is null || id is null)
            return false;
        var row = await FindAsync(owner, id, ct);
        return row is not null && Parse(row.Value).Expires > DateTimeOffset.UtcNow;
    }

    public async Task<IReadOnlyList<SessionView>> ListAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var owner = UserId(principal);
        var current = principal.FindFirstValue(ClaimType);
        var stamp = Stamp(principal);
        var rows = await db.Settings.AsNoTracking().Where(x => x.OwnerId == owner && x.Kind == Kind).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        return rows.Select(row => (row.Key, Info: Parse(row.Value)))
            .Where(row => row.Info.Expires > now && row.Info.Stamp == stamp)
            .OrderByDescending(row => row.Key == current).ThenByDescending(row => row.Info.Created)
            .Select(row => new SessionView(row.Key, row.Info.Created, row.Info.Client, row.Info.Ip, row.Key == current)).ToArray();
    }

    public async Task RevokeAsync(ClaimsPrincipal principal, string id, CancellationToken ct)
    {
        var owner = UserId(principal);
        if (owner is null)
            return;
        var row = await FindAsync(owner, id, ct);
        if (row is null)
            return;
        db.Settings.Remove(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { }
    }

    public async Task RevokeOthersAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var owner = UserId(principal);
        var current = principal.FindFirstValue(ClaimType);
        if (owner is null || current is null)
            return;
        var rows = await db.Settings.Where(x => x.OwnerId == owner && x.Kind == Kind && x.Key != current).ToListAsync(ct);
        db.Settings.RemoveRange(rows);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            var remaining = await db.Settings.Where(x => x.OwnerId == owner && x.Kind == Kind && x.Key != current).ToListAsync(ct);
            db.Settings.RemoveRange(remaining);
            await db.SaveChangesAsync(ct);
        }
    }

    private Task<MailSetting?> FindAsync(string owner, string id, CancellationToken ct) =>
        db.Settings.SingleOrDefaultAsync(x => x.OwnerId == owner && x.Kind == Kind && x.Key == id, ct);

    private string? UserId(ClaimsPrincipal principal) => principal.FindFirstValue(options.Value.ClaimsIdentity.UserIdClaimType);

    private string? Stamp(ClaimsPrincipal principal) => principal.FindFirstValue(options.Value.ClaimsIdentity.SecurityStampClaimType);

    private static Session Parse(string value) => JsonSerializer.Deserialize<Session>(value)!;

    private sealed record Session(DateTimeOffset Created, DateTimeOffset Expires, string Client, string Ip, string? Stamp);
}

public sealed record SessionView(string Id, DateTimeOffset Created, string Client, string Ip, bool Current);
