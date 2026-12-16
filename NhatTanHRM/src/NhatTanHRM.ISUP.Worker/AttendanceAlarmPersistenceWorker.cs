using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.ISUP.Worker;

public sealed class AttendanceAlarmPersistenceWorker(AttendanceAlarmQueue queue,
    AttendancePersistenceService persistence, IOptions<IsupOptions> options,
    AttendanceAlarmSpool spool, ILogger<AttendanceAlarmPersistenceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var batchSize = Math.Clamp(options.Value.PersistenceBatchSize, 1, 1000);
        foreach (var pending in spool.ReadPending())
        {
            if (await Flush(pending.Items, ct)) spool.Remove(pending.Path);
        }
        var batch = new List<RawAttendanceAlarm>(batchSize);
        while (await queue.Events.Reader.WaitToReadAsync(ct))
        {
            while (queue.Events.Reader.TryRead(out var item))
            {
                batch.Add(item);
                if (batch.Count >= batchSize)
                {
                    await Flush(batch, ct);
                    batch.Clear();
                }
            }
            if (batch.Count > 0)
            {
                await Flush(batch, ct);
                batch.Clear();
            }
        }
    }

    private async Task<bool> Flush(List<RawAttendanceAlarm> batch, CancellationToken ct)
    {
        var maxAttempts = Math.Clamp(options.Value.MaxRetryAttempts, 1, 10);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var results = await persistence.SaveBatchAsync(batch, ct);
                logger.LogDebug("Alarm batch hoàn tất: {Total} nhận, {Inserted} mới, {Duplicate} trùng, {Ignored} bỏ qua, {Invalid} không hợp lệ",
                    batch.Count, results.Count(item => item.Status == AttendancePersistenceStatus.Inserted),
                    results.Count(item => item.Status == AttendancePersistenceStatus.Duplicate),
                    results.Count(item => item.Status == AttendancePersistenceStatus.Ignored),
                    results.Count(item => item.Status == AttendancePersistenceStatus.Invalid));
                var retryable = results.Where(item => item.Status == AttendancePersistenceStatus.RetryableFailure).Select(item => item.Input).ToList();
                if (retryable.Count == 0) return true;
                batch = retryable;
                throw new InvalidOperationException($"Còn {retryable.Count} sự kiện cần thử lại.");
            }
            catch (Exception ex) when (!ct.IsCancellationRequested && attempt < maxAttempts)
            {
                var baseDelay = Math.Min(options.Value.RetryMaxDelaySeconds,
                    options.Value.RetryInitialDelaySeconds * Math.Pow(2, attempt - 1));
                var delay = TimeSpan.FromSeconds(Math.Max(1, baseDelay * (0.8 + Random.Shared.NextDouble() * 0.4)));
                logger.LogWarning(ex, "Retry Alarm batch lần {Attempt}/{MaxAttempts} sau {Delay}", attempt, maxAttempts, delay);
                await Task.Delay(delay, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Alarm batch thất bại sau {MaxAttempts} lần; sự kiện chưa được checkpoint", maxAttempts);
                spool.Append(batch);
                return false;
            }
        }
    }
}
