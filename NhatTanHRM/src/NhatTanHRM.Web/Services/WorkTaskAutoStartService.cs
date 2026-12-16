using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed class WorkTaskAutoStartService(ApplicationDbContext db, TimeProvider? clock = null)
{
    public static DateTime? InitialStart(bool quickCreate, DateTime? supplied, DateTimeOffset now) =>
        supplied ?? (quickCreate ? now.ToOffset(TimeSpan.FromHours(7)).Date : null);
    public static IQueryable<WorkTask> Due(ApplicationDbContext db, DateTime nowLocal) => db.WorkTasks.Where(t =>
        !t.IsArchived && t.Status == WorkTaskStatus.Todo && t.StartAt != null && t.StartAt <= nowLocal &&
        (t.AcceptanceState == WorkAcceptanceState.NotRequired || t.AcceptanceState == WorkAcceptanceState.Accepted) &&
        t.AssignedToEmployee.isActive && db.Users.Any(u => u.EmployeeID == t.AssignedToEmployeeId && u.isActive &&
            (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow)) &&
        (t.WorkspaceId == null || !t.Workspace!.IsArchived && (t.Workspace.OwnerEmployeeId == t.AssignedToEmployeeId ||
            t.Workspace.Members.Any(m => m.EmployeeId == t.AssignedToEmployeeId && m.IsActive))) &&
        !db.WorkTaskOperationalRequests.Any(r => r.WorkTaskId == t.Id && r.Status == WorkOperationalStatus.Pending) &&
        !db.WorkTaskDependencies.Any(d => d.SuccessorId == t.Id && (d.Predecessor.IsArchived || d.Predecessor.Status != WorkTaskStatus.Completed)));

    public static bool Start(WorkTask task, DateTime utcNow)
    {
        var localNow = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc).AddHours(7);
        if (task.IsArchived || task.Status != WorkTaskStatus.Todo || task.StartAt == null || task.StartAt > localNow ||
            task.AcceptanceState is WorkAcceptanceState.Pending or WorkAcceptanceState.Declined) return false;
        try { WorkTaskWorkflowPolicy.Transition(task, task.AssignedToEmployeeId, WorkTaskStatus.InProgress, null, null); }
        catch (Exception e) when (e is RequestRuleException or JsonException) { return false; }
        task.Status = WorkTaskStatus.InProgress;
        task.CustomStatusId = null;
        task.UpdatedAtUtc = utcNow;
        return true;
    }

    // Same transaction-scoped workspace lock as manual edits. A second tick observes InProgress and does nothing.
    public async Task<int> StartDue(int? employeeId, CancellationToken ct, int? taskId = null)
    {
        var utcNow = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime;
        IQueryable<WorkTask> Candidates()
        {
            var query = Due(db, utcNow.AddHours(7));
            if (employeeId.HasValue) query = query.Where(t => t.AssignedToEmployeeId == employeeId);
            if (taskId.HasValue) query = query.Where(t => t.Id == taskId);
            return query;
        }
        if (!await Candidates().AnyAsync(ct)) return 0;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'QuanLyNhanSu.Workspaces.Mutations',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=0; IF @r<0 THROW 51111,N'Work auto-start lease busy',1;", ct);
        }
        catch (SqlException e) when (e.Number == 51111) { return 0; }
        var tasks = await Candidates().OrderBy(t => t.StartAt).ThenBy(t => t.Id).Take(100).ToListAsync(ct);
        var count = 0;
        foreach (var task in tasks)
        {
            var before = JsonSerializer.Serialize(new { task.Status, task.CustomStatusId });
            if (!Start(task, utcNow)) continue;
            var after = JsonSerializer.Serialize(new { task.Status, task.CustomStatusId, task.StartAt, Automatic = true });
            const string reason = "Hệ thống tự chuyển sang Đang thực hiện khi đến thời gian bắt đầu (giờ Việt Nam).";
            // The existing history FK requires a related employee; Action/Automatic identify the system actor explicitly.
            db.WorkTaskHistories.Add(new() { WorkTaskId = task.Id, ActorEmployeeId = task.AssignedToEmployeeId,
                Action = "AutoStarted", BeforeJson = before, AfterJson = after, Note = reason, CreatedAtUtc = utcNow });
            db.AuditLogs.Add(new() { EntityName = "WorkTask", EntityID = task.Id.ToString(), EmployeeID = task.AssignedToEmployeeId,
                Action = "AutoStarted", OldValues = before, NewValues = after, Description = reason, CreatedAt = utcNow });
            count++;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return count;
    }
}

public sealed class WorkTaskAutoStartWorker(IServiceScopeFactory scopes, IHostEnvironment environment,
    ILogger<WorkTaskAutoStartWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!environment.IsProduction()) return;
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<WorkTaskAutoStartService>().StartDue(null, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex) { logger.LogError(ex, "Chưa thể tự bắt đầu công việc; sẽ thử lại ở lượt tiếp theo."); }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
