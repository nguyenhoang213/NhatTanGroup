using System.Collections.Concurrent;
using NhatTanHRM.ISUP.Worker;

namespace NhatTanHRM.Tests.Attendance;

public interface IFakeIsupSdk
{
    Task<string> SearchHistoryAsync(string deviceId, int position, CancellationToken ct);
    Task<string> RequestAsync(string deviceId, string path, CancellationToken ct);
}

public sealed class FakeIsupSdk(IReadOnlyDictionary<string, IReadOnlyList<string>> pages) : IFakeIsupSdk
{
    public ConcurrentDictionary<string, int> Calls { get; } = new(StringComparer.Ordinal);
    public bool Offline { get; set; }
    public bool ThrowTimeout { get; set; }

    public async Task<string> SearchHistoryAsync(string deviceId, int position, CancellationToken ct)
    {
        if (Offline) throw new InvalidOperationException("fake offline");
        if (ThrowTimeout) await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        Calls.AddOrUpdate(deviceId, 1, (_, count) => count + 1);
        var list = pages[deviceId];
        return position < list.Count ? list[position] : "{\"AcsEvent\":{\"responseStatusStrg\":\"OK\",\"totalMatches\":0,\"InfoList\":[]}}";
    }

    public Task<string> RequestAsync(string deviceId, string path, CancellationToken ct) =>
        Task.FromResult("{\"statusCode\":1}");
}
