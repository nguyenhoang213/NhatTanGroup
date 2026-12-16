using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using static NhatTanHRM.Services.AttendanceClosingProjection;

namespace NhatTanHRM.Services;

public sealed partial class AttendanceClosingService
{
    internal async Task DiscoverAsync(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await Lock(0, new DateOnly(1901, 1, 1), ct);
        var cursor = await db.AttendanceClosingSourceCursors.SingleOrDefaultAsync(c => c.Id == "attendance-events", ct);
        if (cursor is null)
        {
            cursor = new() { ReceivedAt = Now };
            db.AttendanceClosingSourceCursors.Add(cursor);
            // Existing snapshots are checked once before advancing the initial watermark.
            await db.QueueAttendanceDirtyAsync([new(0, new(1901, 1, 1), new(9997, 12, 31))], ct);
        }
        else
        {
            var events = await db.AttendanceEvents.AsNoTracking().Where(e => e.ReceivedAt > cursor.ReceivedAt ||
                    e.ReceivedAt == cursor.ReceivedAt && e.Id > cursor.EventId)
                .OrderBy(e => e.ReceivedAt).ThenBy(e => e.Id).Take(2000)
                .Select(e => new { e.Id, e.EmployeeId, e.OccurredAt, e.ReceivedAt }).ToArrayAsync(ct);
            // Replay recent committed metadata too; receiving transactions may commit out of identity order.
            var edge = cursor.ReceivedAt.AddMinutes(-10);
            var replay = await db.AttendanceEvents.AsNoTracking().Where(e => e.ReceivedAt >= edge &&
                    (e.ReceivedAt < cursor.ReceivedAt || e.ReceivedAt == cursor.ReceivedAt && e.Id <= cursor.EventId))
                .Select(e => new { e.Id, e.EmployeeId, e.OccurredAt, e.ReceivedAt }).ToArrayAsync(ct);
            var incoming = events.Concat(replay).DistinctBy(e => e.Id).ToArray();
            var eventIds = incoming.Select(e => e.Id).ToArray();
            var seen = (await db.AttendanceClosingSourceCursors.AsNoTracking().Where(c => c.Id.StartsWith("event:") && eventIds.Contains(c.EventId))
                .Select(c => c.EventId).ToArrayAsync(ct)).ToHashSet();
            var fresh = incoming.Where(e => !seen.Contains(e.Id)).ToArray();
            var ranges = fresh.Where(e => e.EmployeeId.HasValue && e.OccurredAt.HasValue)
                .Select(e => new { EmployeeId = e.EmployeeId!.Value, Day = DateOnly.FromDateTime(e.OccurredAt!.Value.ToOffset(TimeSpan.FromHours(7)).DateTime) })
                .GroupBy(e => e.EmployeeId).Select(g => new ApplicationDbContext.AttendanceDirtyRange(g.Key, g.Min(e => e.Day).AddDays(-6), g.Max(e => e.Day).AddDays(6))).ToArray();
            if (ranges.Length > 0) await db.QueueAttendanceDirtyAsync(ranges, ct);
            if (fresh.Length > 0)
            {
                var payload = Write(fresh.Select(e => new { Id = "event:" + e.Id, e.ReceivedAt, EventId = e.Id }));
                // Write uses the Web JSON naming policy; OPENJSON paths are case-sensitive.
                await db.Database.ExecuteSqlInterpolatedAsync($"INSERT AttendanceClosingSourceCursors(Id,ReceivedAt,EventId) SELECT Id,ReceivedAt,EventId FROM OPENJSON({payload}) WITH (Id nvarchar(40) '$.id', ReceivedAt datetimeoffset '$.receivedAt', EventId bigint '$.eventId');", ct);
            }
            var expires = (events.LastOrDefault()?.ReceivedAt ?? cursor.ReceivedAt).AddMinutes(-15);
            await db.AttendanceClosingSourceCursors.Where(c => c.Id.StartsWith("event:") && c.ReceivedAt < expires).ExecuteDeleteAsync(ct);
            if (events.Length == 2000 && events.LastOrDefault() is { } last) { cursor.ReceivedAt = last.ReceivedAt; cursor.EventId = last.Id; }
            else { cursor.ReceivedAt = Now; cursor.EventId = 0; }
        }
        await ReconcileNextPeriodAsync(ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task ReconcileNextPeriodAsync(CancellationToken ct)
    {
        // ReceivedAt/identity order is not commit order. A finite replay window cannot
        // guarantee discovery after a long-running writer transaction or an old remapping.
        // Persist the position and revisit one stored period per discovery pass, without
        // scanning historical raw events or changing any official snapshot here.
        const string key = "period-reconciliation";
        var cursor = await db.AttendanceClosingSourceCursors.SingleOrDefaultAsync(c => c.Id == key, ct);
        if (cursor is null)
        {
            cursor = new() { Id = key };
            db.AttendanceClosingSourceCursors.Add(cursor);
        }
        var next = await db.AttendanceClosingPeriods.AsNoTracking().Where(p => p.Id > cursor.EventId)
            .OrderBy(p => p.Id).Select(p => (long?)p.Id).FirstOrDefaultAsync(ct);
        next ??= await db.AttendanceClosingPeriods.AsNoTracking().OrderBy(p => p.Id).Select(p => (long?)p.Id).FirstOrDefaultAsync(ct);
        if (next is { } periodId)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @now datetimeoffset=SYSUTCDATETIME();
                UPDATE AttendanceClosingRefreshes SET RequestedAt=@now, CompletedAt=NULL, Error=NULL, Attempts=0
                WHERE PeriodId={periodId} AND EmployeeId IS NULL AND CompletedAt IS NOT NULL;
                IF NOT EXISTS(SELECT 1 FROM AttendanceClosingRefreshes WITH(UPDLOCK,HOLDLOCK) WHERE PeriodId={periodId} AND EmployeeId IS NULL)
                    INSERT AttendanceClosingRefreshes(PeriodId,EmployeeId,RequestedAt,Attempts) VALUES({periodId},NULL,@now,0);
                """, ct);
            cursor.EventId = periodId;
        }
        cursor.ReceivedAt = Now;
    }

    internal async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        var next = await db.AttendanceClosingRefreshes.AsNoTracking().Where(q => q.CompletedAt == null && q.RequestedAt <= Now)
            .OrderBy(q => q.RequestedAt).Select(q => new { q.PeriodId, q.Period.BranchId, q.Period.Month }).FirstOrDefaultAsync(ct);
        if (next is null) return false;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        try
        {
        await Lock(next.BranchId, next.Month, ct);
        var jobs = await db.AttendanceClosingRefreshes.Where(q => q.PeriodId == next.PeriodId && q.CompletedAt == null && q.RequestedAt <= Now).ToArrayAsync(ct);
        if (jobs.Length == 0) { await tx.CommitAsync(ct); return true; }
        var period = await db.AttendanceClosingPeriods.SingleAsync(p => p.Id == next.PeriodId, ct);
        int[]? employees = jobs.Any(q => q.EmployeeId == null) ? null : jobs.Select(q => q.EmployeeId!.Value).Distinct().ToArray();
        if (Editable(period.Status))
        {
            // Reconciliation usually finds unchanged historical periods. Read source
            // projections first; calculate only a difference or an unfinished day.
            var unchanged = period.CalculatedAt.HasValue && await SourcesMatch(period, null, ct, employees);
            var incomplete = false;
            if (unchanged)
            {
                var summaries = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.PeriodId == period.Id && r.VersionId == null &&
                    (employees == null || employees.Contains(r.EmployeeId))).Select(r => r.SummaryJson).ToArrayAsync(ct);
                incomplete = summaries.Any(json => Read<Models.ViewModels.AttendanceClosingSummary>(json).Days.Any(d => d.Symbol == "…"));
            }
            if (!unchanged || incomplete) await Recalculate(period, ct, employees);
        }
        else
        {
            var versionId = await db.AttendanceClosingVersions.Where(v => v.PeriodId == period.Id && v.Number == period.LatestVersion).Select(v => (long?)v.Id).SingleOrDefaultAsync(ct);
            if (versionId.HasValue && (!await SourcesMatch(period, versionId, ct, employees) || period.SourceChanged))
            {
                period.SourceChanged = await RecordDifferencesAsync(period, versionId.Value, employees, ct);
                if (period.SourceChanged) await NotifyAsync(period, "SourceChanged", "Có dữ liệu mới ảnh hưởng bảng công", "Phiên bản đang duyệt/đã chốt được giữ nguyên. Kiểm tra nguồn và tạo phiên bản mới trước khi cập nhật công chính thức.", ct);
            }
        }
        foreach (var job in jobs) { job.CompletedAt = Now; job.Error = null; }
        // A clean reconciliation must not invalidate an operator's RowVersion.
        db.ChangeTracker.DetectChanges();
        if (db.Entry(period).State == EntityState.Modified) period.UpdatedAt = Now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
        }
        catch (Exception exception) when (!ct.IsCancellationRequested)
        {
            await tx.RollbackAsync(ct);
            await tx.DisposeAsync();
            db.ChangeTracker.Clear();
            try
            {
                var failures = await db.AttendanceClosingRefreshes.Where(q => q.PeriodId == next.PeriodId && q.CompletedAt == null).ToArrayAsync(ct);
                foreach (var failure in failures)
                {
                    failure.Attempts++;
                    failure.RequestedAt = Now.AddMinutes(Math.Min(10, failure.Attempts));
                    var error = exception.GetType().Name + ": " + exception.Message;
                    failure.Error = error.Length <= 500 ? error : error[..500];
                }
                await db.SaveChangesAsync(ct);
            }
            catch { /* A database outage leaves the original durable work pending. */ }
            throw;
        }
    }

    private async Task NotifyAsync(AttendanceClosingPeriod period, string action, string title, string message, CancellationToken ct)
    {
        var versions = db.AttendanceClosingVersions.Where(v => v.PeriodId == period.Id && v.Number == period.LatestVersion);
        var versionIds = versions.Select(v => v.Id);
        var targetStep = action == "Submit" ? period.Status == AttendanceClosingStatus.PendingLevel2 ? 2 : 1 : action == "Level1Approved" ? 2 : 0;
        var recipients = await db.ApprovalInstances.Where(i => i.AttendanceClosingVersionId.HasValue && versionIds.Contains(i.AttendanceClosingVersionId.Value))
            .SelectMany(i => i.Steps).Where(s => targetStep == 0 || s.StepOrder == targetStep).SelectMany(s => s.Approvers).Select(a => a.UserId)
            .Union(versions.Select(v => v.SubmittedBy)).Distinct().ToArrayAsync(ct);
        var key = $"AttendanceClosing:{period.Id}:v{period.LatestVersion}:{action}";
        if (action is not ("Submit" or "SourceChanged"))
        {
            var prefix = $"AttendanceClosing:{period.Id}:v{period.LatestVersion}:";
            await db.Notifications.Where(n => n.Target == NotificationTarget.AttendanceClosing && n.EventKey.StartsWith(prefix) &&
                    (n.EventKey.EndsWith(":Submit") || n.EventKey.EndsWith(":Level1Approved")))
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.PushEligible, false).SetProperty(n => n.ReadAtUtc, n => n.ReadAtUtc ?? DateTime.UtcNow), ct);
        }
        var existing = await db.Notifications.Where(n => n.EventKey == key).Select(n => n.UserId).ToArrayAsync(ct);
        foreach (var user in recipients.Except(existing))
            db.Notifications.Add(new Notification { UserId = user, Target = NotificationTarget.AttendanceClosing,
                ReferenceId = checked((int)period.Id), Category = NotificationCategory.Attendance, EventKey = key,
                Title = title, Message = $"Tháng {period.Month:MM/yyyy} · Phiên bản {period.LatestVersion}. {message}", SentAtUtc = DateTime.UtcNow, PushEligible = true });
    }
}

public sealed class AttendanceClosingWorker(IServiceScopeFactory scopes, ILogger<AttendanceClosingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<AttendanceClosingService>();
                await service.DiscoverAsync(stoppingToken);
                for (var count = 0; count < 20 && await service.ProcessNextAsync(stoppingToken); count++) { }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogError(exception, "Không thể xử lý hàng đợi kết quả chốt công; công việc vẫn được lưu để thử lại."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
