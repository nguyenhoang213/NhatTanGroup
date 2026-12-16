using System.Collections.Concurrent;
using System.Xml;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace NhatTanHRM.ISUP.Worker;

public sealed class IsupConnectivityWorker(DeviceSessionManager sessions, CmsWorker cms,
    IsupStateQueue states, ILogger<IsupConnectivityWorker> logger) : BackgroundService
{
    private readonly ConcurrentDictionary<string, int> failures = new(StringComparer.Ordinal);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(10), ct);
        var lastEmptyLog = DateTimeOffset.MinValue;
        while (!ct.IsCancellationRequested)
        {
            var devices = sessions.OnlineDeviceIds();
            if (devices.Length == 0 && DateTimeOffset.UtcNow - lastEmptyLog >= TimeSpan.FromMinutes(1))
            {
                logger.LogWarning("ISUP CMS chưa có máy nào kết nối; kiểm tra Platform Access trên máy trỏ tới IP và cổng CMS của Worker.");
                lastEmptyLog = DateTimeOffset.UtcNow;
            }
            using var limiter = new SemaphoreSlim(4);
            await Task.WhenAll(devices.Select(async deviceId =>
            {
                await limiter.WaitAsync(ct);
                try { await Task.Run(() => Probe(deviceId), ct); }
                finally { limiter.Release(); }
            }));
            await Task.Delay(TimeSpan.FromSeconds(15), ct);
        }
    }

    private void Probe(string deviceId)
    {
        if (!sessions.TryGetOnline(deviceId, out var session)) return;
        try
        {
            var response = cms.Request(deviceId, "GET", "/ISAPI/System/deviceInfo", null);
            using var reader = XmlReader.Create(new StringReader(response), new XmlReaderSettings
            { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 256 * 1024 });
            reader.MoveToContent();
            if (reader.LocalName != "DeviceInfo") throw new XmlException("Phản hồi deviceInfo không hợp lệ.");
            if (failures.TryRemove(deviceId, out _))
                logger.LogInformation("Đã liên lạc lại được với máy qua ISUP CMS ({DeviceId}).", deviceId);
            if (sessions.TryGetOnline(deviceId, out var current) && current.Generation == session.Generation)
                states.Events.Writer.TryWrite(new(deviceId, current.UserId, true, DateTimeOffset.UtcNow));
        }
        catch (Exception error)
        {
            if (!sessions.TryGetOnline(deviceId, out var current) || current.Generation != session.Generation) return;
            var count = failures.AddOrUpdate(deviceId, 1, (_, old) => Math.Min(old + 1, 3));
            if (count < 2) return;
            if (current.LastSeenAt < DateTimeOffset.UtcNow.AddSeconds(-90))
                states.Events.Writer.TryWrite(new(deviceId, current.UserId, false, DateTimeOffset.UtcNow));
            if (count == 2)
                logger.LogWarning("ISAPI của {DeviceId} không phản hồi ({Error}); CMS heartbeat {LastSeen}",
                    deviceId, error.Message, current.LastSeenAt);
        }
    }
}
