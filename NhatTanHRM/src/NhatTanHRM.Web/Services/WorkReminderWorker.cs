using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
namespace NhatTanHRM.Services;
public sealed class WorkReminderRunner(IServiceScopeFactory scopes,IHostEnvironment environment,IConfiguration configuration,TimeProvider clock)
{
    public static bool Enabled(IHostEnvironment env,IConfiguration config)=>env.IsProduction() && config.GetValue<bool>("WorkReminders:Enabled");
    public async Task<int> Tick(CancellationToken ct)
    {
        if(!Enabled(environment,configuration))return 0;
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var permissions=scope.ServiceProvider.GetRequiredService<PermissionService>();
        await using var transaction=await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        try{await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'QuanLyNhanSu.Workspaces.Mutations',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=0; IF @r<0 THROW 51111,N'Work reminder lease busy',1;",ct);}catch(SqlException ex) when(ex.Number==51111){return 0;}
        var cursor=await db.WorkReminderCursors.SingleOrDefaultAsync(c=>c.Id==1,ct);if(cursor==null){cursor=new();db.WorkReminderCursors.Add(cursor);}
        var now=TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"));var horizon=now.AddDays(7);
        var eligible=db.WorkTasks.Where(t=>!t.IsArchived && t.DueAt!=null && t.DueAt<=horizon && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled && (t.WorkspaceId==null || !t.Workspace!.IsArchived));
        var batch=Math.Clamp(configuration.GetValue<int?>("WorkReminders:MaxTasksPerTick")??25,1,100);
        var tasks=await eligible.Where(t=>t.Id>cursor.LastTaskId).OrderBy(t=>t.Id).Take(batch).ToListAsync(ct);
        if(tasks.Count==0){cursor.LastTaskId=0;tasks=await eligible.OrderBy(t=>t.Id).Take(batch).ToListAsync(ct);}
        var emitted=0;
        foreach(var task in tasks){
            foreach(var employee in new[]{task.AssignedToEmployeeId}.Concat(task.CreatedByEmployeeId.HasValue?[task.CreatedByEmployeeId.Value]:[]).Distinct()){
                var user=await db.Users.Where(u=>u.EmployeeID==employee).Select(u=>u.Id).SingleOrDefaultAsync(ct);if(user==null)continue;
                var kind=task.DueAt<=now?WorkNoticeKind.Overdue:WorkNoticeKind.DueSoon;
                var pref=await db.WorkNotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==user && p.Kind==kind,ct);
                var key="WorkTask."+kind+":"+task.Id+":"+task.DueAt!.Value.Ticks+(kind==WorkNoticeKind.Overdue?":"+now.ToString("yyyyMMdd"):"");
                if(!WorkTaskNotices.ReminderCurrent(task,key+":"+employee,now,pref?.LeadMinutes??60))continue;
                var before=db.Notifications.Local.Count;
                await WorkTaskNotices.Emit(db,permissions,task,[employee],kind,key,kind==WorkNoticeKind.DueSoon?"Công việc sắp đến hạn":"Công việc đã quá hạn",ct);
                emitted+=db.Notifications.Local.Count-before;
            }
            cursor.LastTaskId=task.Id;
        }
        await db.SaveChangesAsync(ct);await transaction.CommitAsync(ct);return emitted;
    }
}
public sealed class WorkReminderWorker(WorkReminderRunner runner,ILogger<WorkReminderWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMinutes(1));
        try{while(await timer.WaitForNextTickAsync(stoppingToken)){try{await runner.Tick(stoppingToken);}catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){break;}catch(Exception ex){logger.LogError(ex,"Chưa thể xử lý nhắc hạn công việc; giữ cursor để thử lại.");}}}
        catch(OperationCanceledException) when(stoppingToken.IsCancellationRequested){}
    }
}
