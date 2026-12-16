using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed partial class WorkTaskEditor
{
    public async Task ReassignReviewer(int taskId,int reviewer,string reason,string version,CancellationToken ct)
    {
        var task=await Load(taskId,"PersonalWorkTasks.Edit","Edit",version,ct);await Require("PersonalWorkTasks.Review",ct);
        var source=await Source(task.WorkspaceId,ct);
        WorkTaskWorkflowPolicy.ReviewerChange(task,source,employee,reviewer,reason);
        await NoOpenRequests(task.Id,ct);
        if(source!=null && !WorkWorkspaceAccess.IsMember(source,reviewer))throw new UnauthorizedAccessException();
        var target=await db.Employees.Where(e=>e.EmployeeID==reviewer).Select(e=>new{e.BranchID,e.DepartmentID}).SingleOrDefaultAsync(ct);
        if(target==null)throw new RequestRuleException("Người nghiệm thu được chọn không tồn tại.");
        if(reviewer!=employee && (source!=null && !WorkWorkspaceConfigurationPolicy.Allows(source,employee,"Assign") || !await permissions.AllowsAsync("WorkTasks.Assign",new(reviewer,target.BranchID,target.DepartmentID),ct)))throw new UnauthorizedAccessException();
        var old=task.ReviewerEmployeeId;task.ReviewerEmployeeId=reviewer;
        await ValidateReviewer(task,ct);
        var retired=task.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Reviewer && p.EmployeeId!=reviewer).ToArray();
        foreach(var participant in retired)task.Participants.Remove(participant);
        await ValidateAggregation(task,ct);task.UpdatedAtUtc=DateTime.UtcNow;
        History(task,"ReviewerReassigned",new{ReviewerEmployeeId=old,PreviousReviewerParticipants=retired.Select(p=>p.EmployeeId).ToArray()},new{task.ReviewerEmployeeId,Reason=reason.Trim()});
        await db.SaveChangesAsync(ct);
        if(await CanReceive(reviewer,task,"PersonalWorkTasks.Review",ct)){
            var user=await db.Users.Where(u=>u.EmployeeID==reviewer && u.isActive).Select(u=>u.Id).SingleAsync(ct);
            db.Notifications.Add(new(){UserId=user,Category=NotificationCategory.Work,Target=NotificationTarget.WorkTask,ReferenceId=task.Id,EventKey=$"WorkTask.Reviewer:{task.Id}:{Convert.ToHexString(task.RowVersion)}",Title="Bạn được chỉ định nghiệm thu công việc",Message="Có công việc cần bạn nghiệm thu theo quyền được cấp.",SentAtUtc=DateTime.UtcNow,PushEligible=true});await db.SaveChangesAsync(ct);
        }
    }
}
