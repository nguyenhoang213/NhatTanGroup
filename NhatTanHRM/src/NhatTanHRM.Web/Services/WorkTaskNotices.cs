using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
namespace NhatTanHRM.Services;
public static class WorkTaskNotices
{
    public static WorkNoticeKind Kind(string key)=>key.StartsWith("WorkTask.Mention:")?WorkNoticeKind.Mention:key.StartsWith("WorkTask.Comment:")?WorkNoticeKind.Comment:key.StartsWith("WorkTask.DueSoon:")?WorkNoticeKind.DueSoon:key.StartsWith("WorkTask.Overdue:")?WorkNoticeKind.Overdue:key.StartsWith("WorkTask.Assigned:")||key.StartsWith("WorkTask.Blueprint:")?WorkNoticeKind.Assigned:WorkNoticeKind.Workflow;
    public static IQueryable<Notification> Filter(ApplicationDbContext db,IQueryable<Notification> query,bool push)=>query.Select(n=>new{Notice=n,Kind=n.EventKey.StartsWith("WorkTask.Mention:")?WorkNoticeKind.Mention:n.EventKey.StartsWith("WorkTask.Comment:")?WorkNoticeKind.Comment:n.EventKey.StartsWith("WorkTask.DueSoon:")?WorkNoticeKind.DueSoon:n.EventKey.StartsWith("WorkTask.Overdue:")?WorkNoticeKind.Overdue:n.EventKey.StartsWith("WorkTask.Assigned:")||n.EventKey.StartsWith("WorkTask.Blueprint:")?WorkNoticeKind.Assigned:WorkNoticeKind.Workflow})
        .Where(x=>x.Notice.Category!=NotificationCategory.Work || x.Notice.Target!=NotificationTarget.WorkTask || !push && x.Notice.EventKey.StartsWith("WorkTask.Workflow:request:") || !db.WorkNotificationPreferences.Any(p=>p.UserId==x.Notice.UserId && p.Kind==x.Kind && (p.Mode==WorkNoticeMode.Off || push && p.Mode!=WorkNoticeMode.InboxAndPush))).Select(x=>x.Notice);
    public static bool ReminderCurrent(WorkTask task,string key,DateTime nowLocal,int lead)
    {
        if(WorkTaskWorkflowPolicy.Rules(task).Reminders==false)return false;
        var kind=Kind(key);if(kind is not (WorkNoticeKind.DueSoon or WorkNoticeKind.Overdue))return true;
        var parts=key.Split(':');
        if(task.IsArchived || task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled || task.DueAt==null || parts.Length<4 || !int.TryParse(parts[1],out var taskId) || taskId!=task.Id || !long.TryParse(parts[2],out var ticks) || ticks!=task.DueAt.Value.Ticks)return false;
        return kind==WorkNoticeKind.DueSoon?task.DueAt>nowLocal && task.DueAt<=nowLocal.AddMinutes(lead):task.DueAt<=nowLocal;
    }
    public static async Task<bool> OpenAllowed(ApplicationDbContext db,string userId,int? taskId,string key,CancellationToken ct)
    {
        var kind=Kind(key);var pref=await db.WorkNotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==userId && p.Kind==kind,ct);
        if(pref?.Mode==WorkNoticeMode.Off && !key.StartsWith("WorkTask.Workflow:request:",StringComparison.Ordinal))return false;
        if(kind is not (WorkNoticeKind.DueSoon or WorkNoticeKind.Overdue))return true;
        var task=await db.WorkTasks.AsNoTracking().SingleOrDefaultAsync(t=>t.Id==taskId,ct);
        return task!=null && ReminderCurrent(task,key,TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh")),pref?.LeadMinutes??60);
    }
    public static async Task Emit(ApplicationDbContext db,PermissionService permissions,WorkTask task,IEnumerable<int> people,WorkNoticeKind kind,string key,string title,CancellationToken ct)
    {
        var rules=WorkTaskWorkflowPolicy.Rules(task);
        if(kind is WorkNoticeKind.DueSoon or WorkNoticeKind.Overdue ? rules.Reminders==false : kind!=WorkNoticeKind.Workflow && rules.Notifications==false)return;
        if(db.Database.CurrentTransaction==null)throw new InvalidOperationException("Thông báo công việc phải được lưu trong transaction nghiệp vụ.");
        foreach(var employee in people.Distinct()){
            if(!await WorkWorkspaceAccess.Readable(db,employee).AnyAsync(t=>t.Id==task.Id,ct))continue;
            var user=await db.Users.AsNoTracking().Where(u=>u.EmployeeID==employee && u.isActive && u.Employee!=null && u.Employee.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)).Select(u=>new{u.Id,u.Employee!.BranchID,u.Employee.DepartmentID}).SingleOrDefaultAsync(ct);if(user==null)continue;
            var eligible=true;foreach(var code in task.WorkspaceId.HasValue?new[]{"PersonalWorkTasks.View","PersonalWorkTasks.SharedView","PersonalNotifications.View"}:new[]{"PersonalWorkTasks.View","PersonalNotifications.View"})if(!await permissions.AllowsAsync(user.Id,code,new(employee,user.BranchID,user.DepartmentID),ct)){eligible=false;break;}
            if(!eligible)continue;
            var pref=await db.WorkNotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==user.Id && p.Kind==kind,ct);if(pref?.Mode==WorkNoticeMode.Off && !key.StartsWith("WorkTask.Workflow:request:",StringComparison.Ordinal))continue;
            var eventKey=key+":"+employee;
            if(eventKey.Length>120)eventKey="WorkTask."+kind+":H"+WorkTaskBlueprintPolicy.Hash(eventKey);
            if(db.Notifications.Local.Any(n=>n.UserId==user.Id && n.EventKey==eventKey) || await db.Notifications.AnyAsync(n=>n.UserId==user.Id && n.EventKey==eventKey,ct))continue;
            db.Notifications.Add(new(){UserId=user.Id,Category=NotificationCategory.Work,Target=NotificationTarget.WorkTask,ReferenceId=task.Id,EventKey=eventKey,Title=title,Message="Có cập nhật trong công việc bạn được phép xem.",SentAtUtc=DateTime.UtcNow,PushEligible=pref==null || pref.Mode==WorkNoticeMode.InboxAndPush});
        }
    }
}
