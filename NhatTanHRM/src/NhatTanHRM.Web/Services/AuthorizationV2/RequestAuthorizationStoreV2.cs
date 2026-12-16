using NhatTanHRM.Data;

namespace NhatTanHRM.Services.AuthorizationV2;

// Scoped cache only; next HTTP request always sees the current policy and security state.
public sealed class RequestAuthorizationStoreV2(ApplicationDbContext db) : IAuthorizationStoreV2
{
    private readonly Dictionary<string, Task<AuthorizationStateV2?>> states = new(StringComparer.Ordinal);
    internal void Invalidate(string userId) => states.Remove(userId);
    public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default)
    {
        if (!states.TryGetValue(userId, out var pending)) states[userId] = pending = new EfAuthorizationStoreV2(db).LoadAsync(userId, ct);
        return pending;
    }
}
