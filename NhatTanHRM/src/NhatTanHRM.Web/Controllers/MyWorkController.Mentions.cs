using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    private async Task AddTaskComment(WorkCommentModel model,int actor,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(model.Content) || model.MentionEmployeeIds.Length>20 || model.MentionEmployeeIds.Distinct().Count()!=model.MentionEmployeeIds.Length)
            throw new RequestRuleException("Nội dung hoặc danh sách nhắc tên không hợp lệ (tối đa 20 người).");
        var recipients=new List<string>();
        foreach(var employee in model.MentionEmployeeIds.Where(id=>id!=actor)){
            var user=await db.Users.AsNoTracking().Where(u=>u.EmployeeID==employee && u.isActive && u.Employee!=null && u.Employee.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow))
                .Select(u=>new{u.Id,u.Employee!.BranchID,u.Employee.DepartmentID}).SingleOrDefaultAsync(ct);
            if(user==null || !await WorkWorkspaceAccess.Readable(db,employee).AnyAsync(t=>t.Id==model.TaskId,ct))throw new RequestRuleException("Người được nhắc tên không có quyền xem công việc hiện tại.");
            var shared=await db.WorkTasks.Where(t=>t.Id==model.TaskId).Select(t=>t.WorkspaceId!=null).SingleAsync(ct);
            foreach(var code in shared?new[]{"PersonalWorkTasks.View","PersonalWorkTasks.SharedView"}:new[]{"PersonalWorkTasks.View"}){
                var scope=await permissions.GetScopeAsync(user.Id,code,ct);
                if(scope==null || !scope.Allows(employee,user.BranchID,user.DepartmentID,employee))throw new RequestRuleException("Người được nhắc tên chưa có quyền hệ thống để xem công việc.");
            }
            recipients.Add(user.Id);
        }
        var comment=new WorkTaskComment{WorkTaskId=model.TaskId,EmployeeId=actor,ParentCommentId=model.ParentCommentId,Content=model.Content.Trim()};
        db.WorkTaskComments.Add(comment);await db.SaveChangesAsync(ct);
        var task=await db.WorkTasks.Include(t=>t.Participants).SingleAsync(t=>t.Id==model.TaskId,ct);
        await WorkTaskNotices.Emit(db,permissions,task,model.MentionEmployeeIds.Where(id=>id!=actor),WorkNoticeKind.Mention,"WorkTask.Mention:"+comment.Id,"Bạn được nhắc tên trong công việc",ct);
        await WorkTaskNotices.Emit(db,permissions,task,WorkTaskEditingPolicy.Related(task).Except(model.MentionEmployeeIds).Where(id=>id!=actor),WorkNoticeKind.Comment,"WorkTask.Comment:"+comment.Id,"Có bình luận mới trong công việc",ct);
        Editor(actor).History(await db.WorkTasks.SingleAsync(t=>t.Id==model.TaskId,ct),"CommentAdded",null,new{comment.Id});await db.SaveChangesAsync(ct);
    }
}
