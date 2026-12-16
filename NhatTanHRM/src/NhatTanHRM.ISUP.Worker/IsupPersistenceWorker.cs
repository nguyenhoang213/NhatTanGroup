using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NhatTanHRM.Data;

namespace NhatTanHRM.ISUP.Worker;

public sealed class IsupPersistenceWorker(IsupStateQueue queue, IServiceScopeFactory scopeFactory,
    ILogger<IsupPersistenceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var state in queue.Events.Reader.ReadAllAsync(ct))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var row = await db.AttendanceDevices.SingleOrDefaultAsync(d => d.IsupDeviceId == state.DeviceId, ct);
                if (row is null) continue;
                if (row.IsupLastSeenAt > state.SeenAt) continue;
                row.IsupLastSeenAt = state.SeenAt;
                if (!state.SeenOnly)
                {
                    row.IsupOnline = state.Online;
                    if (state.Online) row.IsupOnlineAt = state.SeenAt;
                    else row.IsupOfflineAt = state.SeenAt;
                }
                if (string.IsNullOrWhiteSpace(row.SerialNumber) && !string.IsNullOrWhiteSpace(state.Serial)) row.SerialNumber = state.Serial;
                if (string.IsNullOrWhiteSpace(row.Model) && !string.IsNullOrWhiteSpace(state.Model)) row.Model = state.Model;
                if (!string.IsNullOrWhiteSpace(state.Firmware)) row.FirmwareVersion = state.Firmware;
                await db.SaveChangesAsync(ct);
            }
            catch (Exception error) when (!ct.IsCancellationRequested)
            { logger.LogError(error, "Không cập nhật được trạng thái ISUP cho {DeviceId}", state.DeviceId); }
        }
    }
}
