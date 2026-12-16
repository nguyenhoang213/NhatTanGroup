using System.Collections.Concurrent;

namespace NhatTanHRM.ISUP.Worker;

public sealed record DeviceSession(string DeviceId, int UserId, string? SerialNumber,
    DateTimeOffset OnlineAt, DateTimeOffset LastSeenAt, DateTimeOffset? OfflineAt, bool Online,
    string? ShortSerialNumber = null, long Generation = 0);

public sealed class DeviceSessionManager
{
    private readonly ConcurrentDictionary<string, DeviceSession> sessions = new(StringComparer.Ordinal);
    private readonly object[] guards = Enumerable.Range(0, 64).Select(_ => new object()).ToArray();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> sdkGates = new(StringComparer.Ordinal);
    private object Guard(string deviceId) => guards[(uint)StringComparer.Ordinal.GetHashCode(deviceId) % (uint)guards.Length];

    public DeviceSession Online(string deviceId, int userId, string? serial, string? shortSerial = null)
    {
        var now = DateTimeOffset.UtcNow;
        lock (Guard(deviceId)) return sessions.AddOrUpdate(deviceId,
            _ => new(deviceId, userId, serial, now, now, null, true, shortSerial, 1),
            (_, old) => new(deviceId, userId, serial ?? old.SerialNumber, now, now, null, true,
                shortSerial ?? old.ShortSerialNumber, old.Generation + 1));
    }

    public string? FindOnlineDeviceIdBySerial(string serial)
    {
        var matches = sessions.Values.Where(session => session.Online &&
            (string.Equals(session.ShortSerialNumber, serial, StringComparison.Ordinal) ||
             string.Equals(session.SerialNumber, serial, StringComparison.Ordinal)))
            .Select(session => session.DeviceId).Distinct(StringComparer.Ordinal).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    public string[] OnlineDeviceIds() => sessions.Values.Where(item => item.Online)
        .Select(item => item.DeviceId).ToArray();

    public DeviceSession? Offline(string deviceId, int userId)
    {
        lock (Guard(deviceId))
        {
        while (sessions.TryGetValue(deviceId, out var old))
        {
            if (old.UserId != userId) return null;
            var now = DateTimeOffset.UtcNow;
            var updated = old with { Online = false, OfflineAt = now, LastSeenAt = now };
            if (sessions.TryUpdate(deviceId, updated, old)) return updated;
        }
        return null;
        }
    }

    public DeviceSession? OfflineByUserId(int userId)
    {
        // ENUM_DEV_OFF can contain only the SDK session ID, without a registration buffer.
        // Refuse ambiguous IDs and re-check the generation under the device guard so a
        // reconnect racing this lookup is never marked offline by an older callback.
        var candidates=sessions.Values.Where(x=>x.Online&&x.UserId==userId).Take(2).ToArray();
        if(candidates.Length!=1)return null;
        var snapshot=candidates[0];
        lock(Guard(snapshot.DeviceId))
        {
            if(!sessions.TryGetValue(snapshot.DeviceId,out var current)||!current.Online||
                current.UserId!=userId||current.Generation!=snapshot.Generation)return null;
            return Offline(snapshot.DeviceId,userId);
        }
    }

    public bool TryGetOnline(string deviceId, out DeviceSession session)
    {
        lock (Guard(deviceId))
        {
        if (sessions.TryGetValue(deviceId, out var value) && value.Online)
        { session = value; return true; }
        session = null!;
        return false;
        }
    }

    public bool Touch(string deviceId, int userId)
    {
        lock (Guard(deviceId))
        {
        while (sessions.TryGetValue(deviceId, out var old))
        {
            if (!old.Online || old.UserId != userId) return false;
            if (sessions.TryUpdate(deviceId, old with { LastSeenAt = DateTimeOffset.UtcNow }, old)) return true;
        }
        return false;
        }
    }

    public T WithOnline<T>(string deviceId, Func<DeviceSession, T> action, CancellationToken cancellationToken = default)
    {
        DeviceSession snapshot;
        lock (Guard(deviceId))
        {
            if (!sessions.TryGetValue(deviceId, out var session) || !session.Online)
                throw new InvalidOperationException("Thiết bị không online.");
            snapshot = session;
        }
        var gate = sdkGates.GetOrAdd(deviceId, _ => new SemaphoreSlim(1, 1));
        gate.Wait(cancellationToken);
        try
        {
            lock (Guard(deviceId))
            {
                if (!sessions.TryGetValue(deviceId, out var current) || !current.Online ||
                    current.Generation != snapshot.Generation || current.UserId != snapshot.UserId)
                    throw new InvalidOperationException("Phiên thiết bị đã thay đổi.");
                snapshot = current;
            }
            cancellationToken.ThrowIfCancellationRequested();
            return action(snapshot);
        }
        finally { gate.Release(); }
    }
}
