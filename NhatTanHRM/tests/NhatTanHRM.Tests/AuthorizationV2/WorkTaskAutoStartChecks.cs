using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class WorkTaskAutoStartChecks
{
    public static void Run(Action<string, bool> check)
    {
        var now = new DateTime(2026,12,7,1,0,0,DateTimeKind.Utc); // 08:00 Vietnam
        check("Quick create defaults to Vietnam today at midnight",WorkTaskAutoStartService.InitialStart(true,null,new DateTimeOffset(2026,12,6,18,0,0,TimeSpan.Zero))==new DateTime(2026,12,7));
        check("Full create does not invent a start date",WorkTaskAutoStartService.InitialStart(false,null,new DateTimeOffset(now))==null);
        check("Quick create preserves a supplied start date",WorkTaskAutoStartService.InitialStart(true,new DateTime(2026,12,20),new DateTimeOffset(now))==new DateTime(2026,12,20));
        WorkTask Item() => new() { AssignedToEmployeeId=42,Status=WorkTaskStatus.Todo,StartAt=new(2026,12,7,8,0,0),CustomStatusId=3,Progress=12.5m };
        var task=Item();check("Due task starts at exact Vietnam local time",WorkTaskAutoStartService.Start(task,now) && task.Status==WorkTaskStatus.InProgress);
        check("Auto-start preserves progress and clears obsolete Todo custom status",task.Progress==12.5m && task.CustomStatusId==null && task.UpdatedAtUtc==now);
        check("Repeated auto-start is idempotent",!WorkTaskAutoStartService.Start(task,now.AddMinutes(1)));
        task=Item();check("Task does not start before its local start time",!WorkTaskAutoStartService.Start(task,now.AddSeconds(-1)));
        task=Item();task.StartAt=null;check("Task without a start date stays manual",!WorkTaskAutoStartService.Start(task,now));
        foreach(var state in new[]{WorkTaskStatus.OnHold,WorkTaskStatus.Blocked,WorkTaskStatus.PendingReview,WorkTaskStatus.Completed,WorkTaskStatus.Cancelled}){
            task=Item();task.Status=state;check("Auto-start preserves explicit state "+state,!WorkTaskAutoStartService.Start(task,now) && task.Status==state);
        }
        foreach(var state in new[]{WorkAcceptanceState.Pending,WorkAcceptanceState.Declined}){
            task=Item();task.AcceptanceState=state;check("Auto-start respects acceptance "+state,!WorkTaskAutoStartService.Start(task,now));
        }
        task=Item();task.WorkflowRulesJson=JsonSerializer.Serialize(new WorkTaskRules(Acceptance:true));
        check("Auto-start cannot bypass required acceptance snapshot",!WorkTaskAutoStartService.Start(task,now));
        task.AcceptanceState=WorkAcceptanceState.Accepted;check("Accepted due task may auto-start",WorkTaskAutoStartService.Start(task,now));
        task=Item();task.IsArchived=true;check("Archived task never auto-starts",!WorkTaskAutoStartService.Start(task,now));
        using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer("Server=127.0.0.1,1;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=1").Options,new HttpContextAccessor());
        var sql=WorkTaskAutoStartService.Due(db,now.AddHours(7)).Take(100).ToQueryString();
        check("Auto-start SQL translates active source, membership and pending request guards",sql.Contains("WorkWorkspaceMembers") && sql.Contains("WorkTaskOperationalRequests") && sql.Contains("LockoutEnd") && sql.Contains("StartAt"));
        check("Auto-start SQL enforces predecessor completion",sql.Contains("WorkTaskDependencies") && sql.Contains("PredecessorId"));
        check("Auto-start history has a distinct system action label",WorkTaskHistoryText.Get("AutoStarted")=="Tự bắt đầu theo lịch");
    }
}
