using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Services;

public sealed class AttendanceDeviceActivity(ApplicationDbContext db)
{
    // The same device lock is used by the running Worker before native commands.
    public async Task<int> SaveAsync(AttendanceDevice device, string? actor, CancellationToken ct)
    {
        var previous = db.Entry(device).Property(d => d.IsActive).OriginalValue;
        await using var gate = device.Id > 0 ? await BiometricDeviceCommandLock.Acquire(db, device.Id, ct) : null;
        await using var transaction = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        var cancelled = 0;
        if (!device.IsActive && device.Id > 0)
        {
            var operations = await db.BiometricOperations.Where(o => o.DeviceId == device.Id &&
                (o.State == "Queued" || o.State == "WaitingForDevice" || o.State == "BatchRunning")).ToListAsync(ct);
            foreach (var op in operations)
            {
                op.State = "Cancelled";
                op.AutoDispatch = false;
                op.CancelRequested = true;
                op.UpdatedAt = DateTimeOffset.UtcNow;
                op.Message = "Thiết bị đã dừng hoạt động; đã hủy lệnh đang chờ, không tự gửi lại khi bật máy.";
                EmployeeBiometricService.Audit(db, op);
            }
            cancelled = operations.Count;
            var capability = await db.BiometricDeviceCapabilities.SingleOrDefaultAsync(c => c.DeviceId == device.Id, ct);
            if (capability is not null) capability.Online = false;
        }
        if (previous != device.IsActive)
            db.AuditLogs.Add(new AuditLog {
                EntityName = nameof(AttendanceDevice), EntityID = device.Id.ToString(), UserID = actor,
                Action = "Update", OldValues = System.Text.Json.JsonSerializer.Serialize(new { IsActive = previous }),
                NewValues = System.Text.Json.JsonSerializer.Serialize(new { device.IsActive, CancelledOperations = cancelled }),
                Description = device.IsActive ? "Cho máy chấm công hoạt động trở lại; không khôi phục lệnh đã hủy." : "Dừng hoạt động máy chấm công và hủy lệnh đang chờ."
            });
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return cancelled;
    }
}
