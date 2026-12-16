using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.ISUP.Worker;

public enum AttendancePersistenceStatus { Inserted, Duplicate, Ignored, Invalid, RetryableFailure, PermanentFailure }
public sealed record AttendancePersistenceResult(RawAttendanceAlarm Input, AttendancePersistenceStatus Status, long? EventId = null, string? Reason = null);

/// <summary>One persistence boundary shared by Alarm and History. Each call owns its DbContext.</summary>
public sealed class AttendancePersistenceService(IServiceScopeFactory scopes, DeviceSessionManager sessions,
    ILogger<AttendancePersistenceService> logger, Microsoft.Extensions.Options.IOptions<IsupOptions>? options = null)
{
    public async Task<AttendancePersistenceResult> SaveOneAsync(RawAttendanceAlarm input, CancellationToken ct) =>
        (await SaveBatchAsync([input], ct)).Single();

    public async Task<IReadOnlyList<AttendancePersistenceResult>> SaveBatchAsync(
        IReadOnlyList<RawAttendanceAlarm> inputs, CancellationToken ct)
    {
        if (inputs.Count == 0) return [];
        var parsed = new List<(RawAttendanceAlarm Input, AttendanceAlarm Alarm, int DeviceId, int BranchId)>();
        var results = new List<AttendancePersistenceResult>();
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        foreach (var input in inputs)
        {
            AttendanceAlarm? alarm;
            try { alarm = AttendanceAlarmParser.Parse(input.Payload); }
            catch (Exception ex) when (ex is System.Xml.XmlException or System.Text.Json.JsonException)
            { results.Add(new(input, AttendancePersistenceStatus.Invalid, Reason: ex.Message)); continue; }
            if (alarm is null) { results.Add(new(input, AttendancePersistenceStatus.Ignored, Reason: "Không phải sự kiện chấm công hợp lệ.")); continue; }
            var deviceId = alarm.DeviceId ?? sessions.FindOnlineDeviceIdBySerial(input.Serial);
            if (string.IsNullOrWhiteSpace(deviceId))
            { results.Add(new(input, AttendancePersistenceStatus.RetryableFailure, Reason: "Không xác định được thiết bị.")); continue; }
            if (options?.Value is { LinuxDeviceTrial: true } trial && !trial.LinuxDeviceAllowedDevices.Contains(deviceId, StringComparer.Ordinal))
            { results.Add(new(input, AttendancePersistenceStatus.Ignored, Reason: "Thiết bị ngoài phạm vi thử nghiệm Linux.")); continue; }
            var device = await db.AttendanceDevices.AsNoTracking().Where(item =>
                    item.IsupDeviceId == deviceId && item.IsActive && item.IsRegistered && item.BranchId != null)
                .Select(item => new { item.Id, BranchId = item.BranchId!.Value }).SingleOrDefaultAsync(ct);
            if (device is null)
            { results.Add(new(input, AttendancePersistenceStatus.PermanentFailure, Reason: "Thiết bị chưa đăng ký hoặc thiếu chi nhánh.")); continue; }
            parsed.Add((input, alarm, device.Id, device.BranchId));
        }
        if (parsed.Count == 0) return results;
        var codes = parsed.Select(item => item.Alarm.EmployeeCode).Distinct(StringComparer.Ordinal).ToArray();
        var mappings = await db.AttendanceEmployeeMappings.AsNoTracking()
            .Where(item => item.IsActive && codes.Contains(item.DeviceEmployeeCode))
            .Select(item => new { item.DeviceEmployeeCode, item.EmployeeId, item.EffectiveFrom, item.EffectiveTo })
            .ToListAsync(ct);
        var terminalIds=parsed.Select(x=>x.DeviceId).Distinct().ToArray();
        var deviceMappings=await db.AttendanceDeviceEmployeeMappings.AsNoTracking()
            .Where(x=>terminalIds.Contains(x.DeviceId)).ToListAsync(ct);
        var resets=await db.BiometricOperations.AsNoTracking().Where(x=>terminalIds.Contains(x.DeviceId)&&(x.Kind=="ClearTestUsers"||x.Kind=="ChangeEmptyUserId"||x.Kind=="ChangeUserId"||x.Kind=="ReplaceDeviceUser")&&(x.State=="Completed"||x.Kind=="ChangeUserId"||x.Kind=="ReplaceDeviceUser"))
            .Select(x=>new{x.DeviceId,x.ResultJson,x.State}).ToArrayAsync(ct);
        var resetHistory=resets.Select(x=>new{x.DeviceId,x.State,Plan=NhatTanHRM.Services.Biometrics.BiometricTestUserReset.ReadPlan(x.ResultJson)})
            .Where(x=>x.Plan!=null&&(x.State=="Completed"||x.Plan.SourceBindingReleased)).ToArray();
        var rows = new List<(RawAttendanceAlarm Input, AttendanceEvent Row)>();
        var existingEmployees=(await db.Employees.AsNoTracking().Select(x=>x.EmployeeID).ToArrayAsync(ct)).ToHashSet();
        foreach (var item in parsed)
        {
            var numericCode=NhatTanHRM.Services.Biometrics.BiometricIdentity.TryId(item.Alarm.EmployeeCode,out var number)?number:(int?)null;
            var perDevice=deviceMappings.Where(m=>m.DeviceId==item.DeviceId&&m.NumericId==numericCode&&m.EffectiveFrom<=item.Alarm.OccurredAt).ToArray();
            var archived=resetHistory.Where(x=>x.DeviceId==item.DeviceId).SelectMany(x=>NhatTanHRM.Services.Biometrics.BiometricTestUserReset.HistoricalEmployees(x.Plan!,numericCode,item.Alarm.OccurredAt)).Distinct().Take(2).ToArray();
            var emptyInterval=resetHistory.Any(x=>x.DeviceId==item.DeviceId&&x.Plan!.ClearedAt.HasValue&&x.Plan.ClearedAt.Value<=item.Alarm.OccurredAt&&
                (!x.Plan.ResumedAt.HasValue||item.Alarm.OccurredAt<x.Plan.ResumedAt.Value));
            var retiredCode=resetHistory.Any(x=>x.DeviceId==item.DeviceId&&x.Plan!.SourceBindingReleased&&
                NhatTanHRM.Services.Biometrics.BiometricIdentity.TryId(x.Plan.SourceCode,out var old)&&old==numericCode);
            // A conflicting/unverified per-device reservation suppresses global fallback.
            // Do not attribute a new device-local ID to another employee's legacy global ID.
            var matches = archived.Length>0?archived:emptyInterval?[]:perDevice.Length>0?perDevice.Where(m=>m.State=="UserVerified"||m.State=="Cleared"&&m.VerifiedAt.HasValue&&item.Alarm.OccurredAt<m.VerifiedAt.Value).Select(m=>m.EmployeeId).Distinct().Take(2).ToArray():retiredCode?[]:mappings.Where(mapping => string.Equals(mapping.DeviceEmployeeCode, item.Alarm.EmployeeCode, StringComparison.Ordinal) &&
                !deviceMappings.Any(local=>local.DeviceId==item.DeviceId&&local.EmployeeId==mapping.EmployeeId&&local.EffectiveFrom<=item.Alarm.OccurredAt)&&
                mapping.EffectiveFrom <= item.Alarm.OccurredAt && (mapping.EffectiveTo == null || mapping.EffectiveTo > item.Alarm.OccurredAt))
                .Select(mapping => mapping.EmployeeId).Distinct().Take(2).ToArray();
            matches=matches.Where(existingEmployees.Contains).ToArray();
            var employeeId = matches.Length == 1 ? matches[0] : (int?)null;
            rows.Add((item.Input, new AttendanceEvent
            {
                DeviceId = item.DeviceId, BranchId = item.BranchId, EmployeeId = employeeId,
                DeviceEmployeeCode = item.Alarm.EmployeeCode, SourceEventId = item.Alarm.SourceEventId,
                PayloadHash = item.Alarm.PayloadHash, RawPayload = item.Alarm.RawPayload,
                DeduplicationKey = item.Alarm.DeduplicationKey, OccurredAt = item.Alarm.OccurredAt,
                ReceivedAt = item.Input.ReceivedAt, Method = item.Alarm.Method,
                Kind = AttendanceEventKind.Punch,
                Status = employeeId.HasValue ? AttendanceEventStatus.Mapped : AttendanceEventStatus.Unmapped,
                ErrorReason = matches.Length > 1 ? "Mã nhân viên có nhiều ánh xạ hiệu lực" : null
            }));
        }
        var keys = rows.Select(item => new { item.Row.DeviceId, item.Row.DeduplicationKey }).ToArray();
        var deviceIds = keys.Select(item => item.DeviceId).Distinct().ToArray();
        var dedupKeys = keys.Select(item => item.DeduplicationKey).Distinct().ToArray();
        var existing = await db.AttendanceEvents.AsNoTracking().Where(item =>
                deviceIds.Contains(item.DeviceId) && dedupKeys.Contains(item.DeduplicationKey))
            .Select(item => new { item.DeviceId, item.DeduplicationKey }).ToListAsync(ct);
        var existingSet = existing.Select(item => $"{item.DeviceId}\u001f{item.DeduplicationKey}").ToHashSet(StringComparer.Ordinal);
        var insertRows = rows.Where(item => existingSet.Add($"{item.Row.DeviceId}\u001f{item.Row.DeduplicationKey}")).ToList();
        foreach (var duplicate in rows.Where(item => !insertRows.Contains(item)))
            results.Add(new(duplicate.Input, AttendancePersistenceStatus.Duplicate, Reason: "Sự kiện đã tồn tại."));
        if (insertRows.Count == 0) return results;
        db.AttendanceEvents.AddRange(insertRows.Select(item => item.Row));
        try
        {
            await db.SaveChangesAsync(ct);
            var lastByDevice = insertRows.GroupBy(item => item.Row.DeviceId)
                .ToDictionary(group => group.Key, group => group.Max(item => item.Input.ReceivedAt));
            foreach (var pair in lastByDevice)
                await db.AttendanceDevices.Where(item => item.Id == pair.Key &&
                        (item.LastEventAt == null || item.LastEventAt < pair.Value))
                    .ExecuteUpdateAsync(update => update.SetProperty(item => item.LastEventAt, pair.Value), ct);
            results.AddRange(insertRows.Select(item => new AttendancePersistenceResult(item.Input,
                AttendancePersistenceStatus.Inserted, item.Row.Id)));
        }
        catch (DbUpdateException ex) when (IsAttendanceDedupConflict(ex))
        {
            // A concurrent Alarm/History writer won the race. Re-check each key; do not discard other rows.
            foreach (var entry in db.ChangeTracker.Entries<AttendanceEvent>()) entry.State = EntityState.Detached;
            foreach (var item in insertRows)
            {
                var existsNow = await db.AttendanceEvents.AsNoTracking().AnyAsync(current =>
                    current.DeviceId == item.Row.DeviceId && current.DeduplicationKey == item.Row.DeduplicationKey, ct);
                if (existsNow)
                {
                    results.Add(new(item.Input, AttendancePersistenceStatus.Duplicate, Reason: "Sự kiện đã tồn tại do xử lý đồng thời."));
                    continue;
                }
                try
                {
                    db.AttendanceEvents.Add(item.Row);
                    await db.SaveChangesAsync(ct);
                    results.Add(new(item.Input, AttendancePersistenceStatus.Inserted, item.Row.Id));
                }
                catch (DbUpdateException retryException) when (IsAttendanceDedupConflict(retryException))
                {
                    db.Entry(item.Row).State = EntityState.Detached;
                    results.Add(new(item.Input, AttendancePersistenceStatus.Duplicate, Reason: "Sự kiện đã tồn tại do xử lý đồng thời."));
                }
            }
            logger.LogDebug("Batch gặp xung đột khóa chống trùng; đã phân loại các mục tranh chấp");
        }
        return results;
    }

    private static bool IsAttendanceDedupConflict(DbUpdateException exception) =>
        exception.InnerException is SqlException sql && (sql.Number is 2601 or 2627) &&
        sql.Message.Contains("AttendanceEvents", StringComparison.OrdinalIgnoreCase) &&
        sql.Message.Contains("DeduplicationKey", StringComparison.OrdinalIgnoreCase);
}
