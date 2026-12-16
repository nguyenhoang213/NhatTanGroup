using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class WorkDeadlineWorkflowChecks
{
    public static void Run(Action<string,bool> check)
    {
        bool Denied(Action action){try{action();return false;}catch(RequestRuleException){return true;}}
        var task=new WorkTask{Id=1,WorkspaceId=1,CreatedByEmployeeId=1,AssignedToEmployeeId=2,
            Status=WorkTaskStatus.InProgress,Progress=45,DueAt=DateTime.UtcNow.AddHours(7).AddDays(1)};
        var source=new WorkWorkspace{OwnerEmployeeId=3};
        check("Creator changes deadline while task is in progress",!Denied(()=>WorkTaskWorkflowPolicy.DeadlineChange(task,1,task.DueAt!.Value.AddDays(1))));
        foreach(var status in new[]{WorkTaskStatus.Todo,WorkTaskStatus.InProgress}){
            task.Status=status;
            check("Assignee cannot bypass extension via edit "+status,Denied(()=>WorkTaskWorkflowPolicy.DeadlineChange(task,2,task.DueAt!.Value.AddDays(1))));
        }
        check("Unchanged deadline permits assignee to edit other fields",!Denied(()=>WorkTaskWorkflowPolicy.DeadlineChange(task,2,task.DueAt)));
        check("Manager cannot bypass creator deadline rule",Denied(()=>WorkTaskWorkflowPolicy.DeadlineChange(task,3,null)));
        foreach(var kind in new[]{WorkOperationalKind.Extension,WorkOperationalKind.Cancel}){
            check("Creator is approver for "+kind,WorkTaskWorkflowPolicy.CanDecide(task,source,1,2,kind));
            check("Workspace owner cannot replace creator for "+kind,!WorkTaskWorkflowPolicy.CanDecide(task,source,3,2,kind));
            check("Assignee cannot self approve "+kind,!WorkTaskWorkflowPolicy.CanDecide(task,source,2,2,kind));
            check("Creator cannot request self approval "+kind,Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,kind,1,"reason",task.DueAt!.Value.AddDays(1),null,false)));
            check("Assignee can request "+kind,!Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(task,kind,2,"reason",task.DueAt!.Value.AddDays(1),null,false)));
            check("Request notification identifies type "+kind,WorkTaskWorkflowService.RequestNoticeTitle(kind).Contains(kind==WorkOperationalKind.Extension?"gia hạn":"hủy"));
        }
        check("Transfer retains existing manager approval",WorkTaskWorkflowPolicy.CanDecide(task,source,3,2,WorkOperationalKind.Transfer));
        check("Transfer notice identifies transfer",WorkTaskWorkflowService.RequestNoticeTitle(WorkOperationalKind.Transfer).Contains("chuyển giao"));
        check("Extension uses Vietnam wall time",Denied(()=>WorkTaskWorkflowPolicy.ValidateRequest(new WorkTask{CreatedByEmployeeId=1,AssignedToEmployeeId=2},WorkOperationalKind.Extension,2,"reason",DateTime.UtcNow.AddHours(2),null,false)));
        var request=new WorkTaskOperationalRequest{Kind=WorkOperationalKind.Cancel,OriginalDueAt=task.DueAt,OriginalAssigneeEmployeeId=2,Reason="reason"};
        WorkTaskWorkflowPolicy.ApplyApproved(task,request);
        check("Approved cancellation preserves deadline and progress",task.Status==WorkTaskStatus.Cancelled && task.Progress==45 && task.DueAt==request.OriginalDueAt);
        check("Cancellation replay cannot apply",Denied(()=>WorkTaskWorkflowPolicy.ApplyApproved(task,request)));
        check("Ended task must reopen before direct deadline edit",Denied(()=>WorkTaskWorkflowPolicy.DeadlineChange(task,1,null)));
        check("Cancellation reuses existing scoped status permission",WorkTaskWorkflowService.RequestCode(WorkOperationalKind.Cancel)=="PersonalWorkTasks.Progress" && WorkTaskWorkflowService.DecideCode(WorkOperationalKind.Cancel)=="PersonalWorkTasks.Progress");
    }
}
