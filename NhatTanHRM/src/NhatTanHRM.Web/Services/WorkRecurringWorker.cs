using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed class WorkRecurringRunner(IServiceScopeFactory scopes,IHostEnvironment environment,IConfiguration configuration,TimeProvider clock,ILogger<WorkRecurringRunner> logger)
{
    public async Task<int> Tick(CancellationToken ct)
    {
        // Check before resolving a DbContext: Development/staging/disabled/schema-not-ready never query SQL.
        if(!WorkRecurrencePolicy.WorkerEnabled(environment,configuration))return 0;
        var now=clock.GetUtcNow().UtcDateTime;List<int> ids;
        await using(var discovery=scopes.CreateAsyncScope()){
            var db=discovery.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            // Old All-catchup backlogs must not starve other due schedules: rotate by last mutation/processing time.
            ids=await db.WorkRecurringSchedules.AsNoTracking().Where(s=>!s.IsPaused && !s.IsArchived && s.NextRunAtUtc<=now).OrderBy(s=>s.UpdatedAtUtc).ThenBy(s=>s.NextRunAtUtc).ThenBy(s=>s.Id)
                .Select(s=>s.Id).Take(Math.Clamp(configuration.GetValue<int?>("WorkRecurring:MaxSchedulesPerTick")??10,1,20)).ToListAsync(ct);
        }
        var created=0;
        foreach(var id in ids){
            if(!WorkRecurrencePolicy.WorkerEnabled(environment,configuration))break;
            await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            byte[]? observedVersion=null;var generated=false;var committed=false;var createdFiles=new List<string>();
            try{
                await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
                // A SQL transaction-scoped application lock is the distributed lease. It is released on
                // commit/rollback/connection loss, including process crashes. Same resource as MVC mutations.
                await Lease(db,ct);
                var schedule=await db.WorkRecurringSchedules.SingleOrDefaultAsync(s=>s.Id==id,ct);if(schedule==null)continue;
                observedVersion=schedule.RowVersion.ToArray();
                var before=WorkTaskRepeatAuditPolicy.Schedule(schedule);
                var decision=WorkRecurrencePolicy.Due(schedule,now);if(decision==null)continue;
                var existing=await db.WorkRecurringOccurrences.SingleOrDefaultAsync(o=>o.ScheduleId==id && o.ScheduledAtUtc==decision.Selected.ScheduledAtUtc,ct);
                if(existing==null){
                    var repeating=new WorkTaskRepeatingService(db,scope.ServiceProvider.GetRequiredService<PermissionService>(),schedule.OwnerUserId,schedule.OwnerEmployeeId);
                    await repeating.Blueprints.Require("PersonalWorkTasks.Create",ct);
                    var blueprint=await repeating.ScheduleBlueprint(schedule,ct);
                    generated=(await repeating.GeneratePeriod(schedule,blueprint,decision.Selected,now,ct,decision.FromIndex,!decision.Create,Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkTasks"),createdFiles)).HasValue;
                }
                schedule.NextIndex=decision.Next?.Index??checked(decision.Selected.Index+1);schedule.NextRunAtUtc=decision.Next?.ScheduledAtUtc;schedule.LastError=null;schedule.UpdatedAtUtc=now;
                db.WorkTaskRepeatAudits.Add(new(){ScheduleId=schedule.Id,BeforeTemplateVersionId=schedule.TemplateVersionId,AfterTemplateVersionId=schedule.TemplateVersionId,ActorUserId=schedule.OwnerUserId,ActorEmployeeId=schedule.OwnerEmployeeId,Action="OccurrenceProcessed",IsBackground=true,BeforeJson=before,AfterJson=WorkTaskRepeatAuditPolicy.Schedule(schedule),CreatedAtUtc=now});
                await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);committed=true;
                if(generated)created++;
            }
            catch(SqlException ex) when(ex.Number==51111){logger.LogDebug("Lịch {ScheduleId} đang được tiến trình khác xử lý.",id);}
            catch(Exception ex) when(ex is RequestRuleException or UnauthorizedAccessException){
                db.ChangeTracker.Clear();
                await using var pause=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);await Lease(db,ct);
                var schedule=await db.WorkRecurringSchedules.SingleOrDefaultAsync(s=>s.Id==id,ct);
                if(schedule!=null && observedVersion!=null && schedule.RowVersion.SequenceEqual(observedVersion)){
                    var before=WorkTaskRepeatAuditPolicy.Schedule(schedule);schedule.IsPaused=true;schedule.LastError="Nguồn, thành viên hoặc cấu hình không còn phù hợp. Kiểm tra và tiếp tục lịch khi đã xử lý.";schedule.UpdatedAtUtc=now;
                    db.WorkTaskRepeatAudits.Add(new(){ScheduleId=schedule.Id,BeforeTemplateVersionId=schedule.TemplateVersionId,AfterTemplateVersionId=schedule.TemplateVersionId,ActorUserId=schedule.OwnerUserId,ActorEmployeeId=schedule.OwnerEmployeeId,Action="SchedulePausedByGuard",IsBackground=true,BeforeJson=before,AfterJson=WorkTaskRepeatAuditPolicy.Schedule(schedule),CreatedAtUtc=now});
                    await db.SaveChangesAsync(ct);
                }
                await pause.CommitAsync(ct);logger.LogWarning("Đã tạm dừng lịch {ScheduleId} vì không còn thỏa điều kiện tạo việc.",id);
            }
            catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
            catch(Exception ex){logger.LogError(ex,"Chưa xử lý được lịch {ScheduleId}; giữ con trỏ để thử lại.",id);}
            finally{if(!committed)foreach(var path in createdFiles){try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}}
        }
        await DispatchAssignments(now,ct);
        return created;
    }
    private async Task DispatchAssignments(DateTime now,CancellationToken ct)
    {
        if(!WorkRecurrencePolicy.WorkerEnabled(environment,configuration))return;
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await using var tx=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);await Lease(db,ct);
        var tasks=await db.WorkTasks.Where(t=>t.AssignmentNoticeDueAtUtc!=null && t.AssignmentNoticeDueAtUtc<=now).OrderBy(t=>t.AssignmentNoticeDueAtUtc).Take(50).ToListAsync(ct);
        foreach(var task in tasks){
            if(!task.IsArchived && task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled))await WorkTaskNotices.Emit(db,scope.ServiceProvider.GetRequiredService<PermissionService>(),task,[task.AssignedToEmployeeId],WorkNoticeKind.Assigned,"WorkTask.Assigned:"+task.Id,"Bạn được giao công việc",ct);
            task.AssignmentNoticeDueAtUtc=null;
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    private static Task<int> Lease(ApplicationDbContext db,CancellationToken ct)=>db.Database.ExecuteSqlRawAsync(
        "DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'QuanLyNhanSu.Workspaces.Mutations',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=0; IF @r<0 THROW 51111,N'Work recurring lease busy',1;",ct);
}

public sealed class WorkRecurringWorker(WorkRecurringRunner runner,ILogger<WorkRecurringWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMinutes(1));
        try{
            while(await timer.WaitForNextTickAsync(stoppingToken)){
                try{await runner.Tick(stoppingToken);}
                catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}
                catch(Exception ex){logger.LogError(ex,"Bộ xử lý công việc định kỳ sẽ thử lại ở lượt sau.");}
            }
        }catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){/* Normal host shutdown. */}
    }
}
