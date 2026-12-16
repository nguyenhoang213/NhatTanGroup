using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed class NotificationInbox(ApplicationDbContext context,
    AuthorizationV2.IAuthorizationStoreV2? store = null)
{
    private readonly Dictionary<string, Task<long[]>> visibleIds = new(StringComparer.Ordinal);
    public async Task<IQueryable<Notification>> ForUserAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        if (!visibleIds.TryGetValue(id, out var pending)) visibleIds[id] = pending = LoadVisibleIdsAsync(id, ct);
        var allowed = await pending;
        return context.Notifications.Where(n => n.UserId == id && n.DeletedAtUtc == null && allowed.Contains(n.Id));
    }

    private async Task<long[]> LoadVisibleIdsAsync(string userId, CancellationToken ct)
    {
        using var metadata = context.SuspendAuthorizationScopeV2();
        var state = await (store ?? new AuthorizationV2.EfAuthorizationStoreV2(context)).LoadAsync(userId, ct);
        if (state is null) return [];
        var query = await NotificationVisibilityQuery.BuildAsync(context, state, ct);
        return await query.Select(n => n.Id).ToArrayAsync(ct);
    }

    public async Task<int> MarkAllReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
        await (await ForUserAsync(user, cancellationToken)).Where(n => n.ReadAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAtUtc, DateTime.UtcNow), cancellationToken);

    public async Task<int> CountUnreadAsync(ClaimsPrincipal user, CancellationToken cancellationToken) =>
        await (await ForUserAsync(user, cancellationToken)).CountAsync(n => n.ReadAtUtc == null, cancellationToken);

    public async Task<NotificationHeader> GetHeaderAsync(ClaimsPrincipal user, bool unread, CancellationToken cancellationToken)
    {
        var query = (await ForUserAsync(user, cancellationToken)).AsNoTracking();
        var count = await CountUnreadAsync(user, cancellationToken);
        if (unread)
            query = query.Where(n => n.ReadAtUtc == null);

        var items = await query.OrderByDescending(n => n.SentAtUtc).ThenByDescending(n => n.Id)
            .Take(10).ToListAsync(cancellationToken);
        return new(items, count);
    }
}
