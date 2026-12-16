using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed class WorkTaskWorkflowService(ApplicationDbContext db,WorkTaskEditor editor,int actor)
{
    public static string RequestCode(WorkOperationalKind kind)=>"PersonalWorkTasks."+(kind switch{WorkOperationalKind.Extension=>"RequestExtension",WorkOperationalKind.Transfer=>"RequestTransfer",WorkOperationalKind.Reopen=>"RequestReopen",WorkOperationalKind.Cancel=>"Progress",_=>throw new RequestRuleException("Loại yêu cầu không hợp lệ.")});
    public static string DecideCode(WorkOperationalKind kind)=>"PersonalWorkTasks."+(kind switch{WorkOperationalKind.Extension=>"DecideExtension",WorkOperationalKind.Transfer=>"DecideTransfer",WorkOperationalKind.Reopen=>"DecideReopen",WorkOperationalKind.Cancel=>"Progress",_=>throw new RequestRuleException("Loại yêu cầu không hợp lệ.")});
    public async Task<bool> Pending(int taskId,CancellationToken ct)=>await db.WorkTaskOperationalRequests.AnyAsync(r=>r.WorkTaskId==taskId && r.Status==WorkOperationalStatus.Pending,ct);
    public async Task StatusNotice(WorkTask task,WorkTaskStatus old,CancellationToken ct)
    {
        var targets=task.Status==WorkTaskStatus.PendingReview?new[]{task.ReviewerEmployeeId??-1}:new[]{task.AssignedToEmployeeId}.Concat(task.CreatedByEmployeeId.HasValue?[task.CreatedByEmployeeId.Value]:[]).ToArray();
        var title=task.Status==WorkTaskStatus.PendingReview?"Công việc chờ bạn nghiệm thu":old==WorkTaskStatus.PendingReview && task.Status==WorkTaskStatus.InProgress?"Công việc cần làm lại":task.Status==WorkTaskStatus.Cancelled?"Công việc đã bị hủy":task.Status==WorkTaskStatus.Completed?"Công việc đã hoàn thành":"Trạng thái công việc đã thay đổi";
        await Notice(task,targets,$"status:{task.Id}:{Convert.ToHexString(task.RowVersion)}",title,ct);await db.SaveChangesAsync(ct);
    }
    private async Task Notice(WorkTask task,IEnumerable<int> people,string key,string title,CancellationToken ct,bool includeActor=false)
    {
        await WorkTaskNotices.Emit(db,editor.Permissions,task,people.Where(e=>includeActor || e!=actor),WorkNoticeKind.Workflow,"WorkTask.Workflow:"+key,title,ct);
    }
    public async Task Accept(WorkTaskAcceptanceModel model,CancellationToken ct)
    {
        var task=await editor.Load(model.TaskId,"PersonalWorkTasks.Accept","Workflow",model.RowVersion,ct);
        var old=task.AcceptanceState;WorkTaskWorkflowPolicy.Accept(task,actor,model.Accept,model.Note);
        task.UpdatedAtUtc=DateTime.UtcNow;editor.History(task,model.Accept?"Accepted":"AcceptanceDeclined",new{AcceptanceState=old},new{task.AcceptanceState,Note=model.Note});
        await db.SaveChangesAsync(ct);await Notice(task,task.CreatedByEmployeeId.HasValue?[task.CreatedByEmployeeId.Value]:[],$"accept:{task.Id}:{Convert.ToHexString(task.RowVersion)}",model.Accept?"Công việc đã được tiếp nhận":"Công việc bị từ chối tiếp nhận",ct);await db.SaveChangesAsync(ct);
    }
    public async Task Resend(int taskId,string version,CancellationToken ct)
    {
        var task=await editor.Load(taskId,"PersonalWorkTasks.Edit","Edit",version,ct);
        var source=await editor.Source(task.WorkspaceId,ct);
        if(!WorkTaskEditingPolicy.CanOrganize(task,actor,source) || task.Status!=WorkTaskStatus.Todo || task.AcceptanceState!=WorkAcceptanceState.Declined || await Pending(task.Id,ct))throw new RequestRuleException("Chỉ người tổ chức được giao lại yêu cầu tiếp nhận đã bị từ chối.");
        task.AcceptanceState=WorkAcceptanceState.Pending;task.UpdatedAtUtc=DateTime.UtcNow;editor.History(task,"AcceptanceResent",null,new{task.AcceptanceState});
        await db.SaveChangesAsync(ct);await Notice(task,[task.AssignedToEmployeeId],$"resend:{task.Id}:{Convert.ToHexString(task.RowVersion)}","Có yêu cầu tiếp nhận công việc",ct);await db.SaveChangesAsync(ct);
    }
    public async Task<List<int>> Approvers(WorkTask task,WorkOperationalKind kind,int requester,CancellationToken ct)
    {
        var source=await editor.Source(task.WorkspaceId,ct);
        var people=(source==null?Enumerable.Empty<int>():source.Members.Where(m=>m.IsActive && m.Role==WorkWorkspaceRole.Manager).Select(m=>m.EmployeeId).Append(source.OwnerEmployeeId)).Concat(task.CreatedByEmployeeId.HasValue?[task.CreatedByEmployeeId.Value]:[]).Distinct();
        var result=new List<int>();
        foreach(var employee in people)if(WorkTaskWorkflowPolicy.CanDecide(task,source,employee,requester,kind) &&
            await editor.CanReceive(employee,task,DecideCode(kind),ct) && await editor.CanReceive(employee,task,"PersonalNotifications.View",ct))result.Add(employee);
        return result;
    }
    public async Task Request(WorkTaskOperationalModel model,CancellationToken ct)
    {
        var task=await editor.Load(model.TaskId,RequestCode(model.Kind),"Workflow",model.RowVersion,ct);
        var source=await editor.Source(task.WorkspaceId,ct);
        WorkTaskWorkflowPolicy.ValidateRequest(task,model.Kind,actor,model.Reason,model.ProposedDueAt,model.ProposedAssigneeEmployeeId,await Pending(task.Id,ct),WorkTaskEditingPolicy.CanOrganize(task,actor,source));
        if(model.Kind==WorkOperationalKind.Transfer)await Target(task,model.ProposedAssigneeEmployeeId!.Value,ct,false);
        var approvers=await Approvers(task,model.Kind,actor,ct);
        if(approvers.Count==0)throw new RequestRuleException("Chưa có người quyết định còn hoạt động và đủ quyền xem/xử lý công việc. Cần rà quyền trước khi gửi.");
        var request=new WorkTaskOperationalRequest{Task=task,Kind=model.Kind,RequestedByEmployeeId=actor,Reason=model.Reason.Trim(),
            OriginalDueAt=task.DueAt,ProposedDueAt=model.Kind==WorkOperationalKind.Extension?model.ProposedDueAt:null,
            OriginalAssigneeEmployeeId=task.AssignedToEmployeeId,ProposedAssigneeEmployeeId=model.Kind==WorkOperationalKind.Transfer?model.ProposedAssigneeEmployeeId:null,OriginalStatus=task.Status};
        db.WorkTaskOperationalRequests.Add(request);task.UpdatedAtUtc=DateTime.UtcNow;
        editor.History(task,"OperationalRequested",null,new{request.Kind,request.Reason,request.ProposedDueAt,request.ProposedAssigneeEmployeeId});
        await db.SaveChangesAsync(ct);await Notice(task,approvers,$"request:{request.Id}",RequestNoticeTitle(model.Kind),ct,includeActor:true);await db.SaveChangesAsync(ct);
    }
    public static string RequestNoticeTitle(WorkOperationalKind kind)=>kind switch {
        WorkOperationalKind.Extension=>"Có yêu cầu gia hạn công việc chờ bạn duyệt",
        WorkOperationalKind.Transfer=>"Có yêu cầu chuyển giao công việc chờ bạn duyệt",
        WorkOperationalKind.Cancel=>"Có yêu cầu hủy công việc chờ bạn duyệt",
        WorkOperationalKind.Reopen=>"Có yêu cầu mở lại công việc chờ bạn duyệt",
        _=>throw new RequestRuleException("Loại yêu cầu không hợp lệ.")};
    private async Task Target(WorkTask task,int id,CancellationToken ct,bool authority=true)
    {
        if(task.RequiresReview && id==task.ReviewerEmployeeId)throw new RequestRuleException("Không chuyển người phụ trách thành chính người nghiệm thu.");
        var source=await editor.Source(task.WorkspaceId,ct);
        var candidate=new WorkTask{CreatedByEmployeeId=task.CreatedByEmployeeId,AssignedToEmployeeId=id,ReviewerEmployeeId=task.ReviewerEmployeeId,Participants=task.Participants,WorkspaceId=task.WorkspaceId};
        await editor.ValidatePeople(candidate,source,task,ct,assignmentAuthority:authority);
    }
    public async Task Decide(WorkTaskDecisionModel model,bool withdraw,CancellationToken ct)
    {
        var request=await db.WorkTaskOperationalRequests.SingleOrDefaultAsync(r=>r.Id==model.Id && r.WorkTaskId==model.TaskId,ct)??throw new UnauthorizedAccessException();
        var task=await editor.Load(model.TaskId,withdraw?RequestCode(request.Kind):DecideCode(request.Kind),"Workflow",model.RowVersion,ct);
        if(model.RequestVersion!=Convert.ToBase64String(request.RowVersion))throw new DbUpdateConcurrencyException();
        if(request.Status!=WorkOperationalStatus.Pending)throw new RequestRuleException("Yêu cầu đã được xử lý.");
        var beforeFacts=new{task.DueAt,task.AssignedToEmployeeId,task.Status,task.CompletedAt,task.CompletedDueAt,task.AcceptanceState};
        if(withdraw){if(request.RequestedByEmployeeId!=actor)throw new UnauthorizedAccessException();request.Status=WorkOperationalStatus.Withdrawn;}
        else{
            var source=await editor.Source(task.WorkspaceId,ct);
            if(!WorkTaskWorkflowPolicy.CanDecide(task,source,actor,request.RequestedByEmployeeId,request.Kind))throw new UnauthorizedAccessException();
            if(!model.Approve && string.IsNullOrWhiteSpace(model.Note))throw new RequestRuleException("Nhập lý do từ chối.");
            if(model.Approve){
                if(request.Kind==WorkOperationalKind.Reopen)await WorkTaskMetadataService.GuardTransition(db,task,WorkTaskWorkflowPolicy.Rules(task).Acceptance?WorkTaskStatus.Todo:WorkTaskStatus.InProgress,ct);
                if(request.Kind==WorkOperationalKind.Transfer)await Target(task,request.ProposedAssigneeEmployeeId??0,ct);
                var oldStatus=task.Status;WorkTaskWorkflowPolicy.ApplyApproved(task,request);
                if(request.Kind==WorkOperationalKind.Reopen || task.Status!=oldStatus)task.CustomStatusId=null;
                if(request.Kind==WorkOperationalKind.Transfer){var employee=await db.Employees.Where(e=>e.EmployeeID==task.AssignedToEmployeeId).Select(e=>new{e.BranchID,e.DepartmentID}).SingleAsync(ct);task.BranchId=employee.BranchID;task.DepartmentId=employee.DepartmentID;}

            }
            request.Status=model.Approve?WorkOperationalStatus.Approved:WorkOperationalStatus.Rejected;
        }
        request.DecidedByEmployeeId=actor;request.DecidedAtUtc=DateTime.UtcNow;request.DecisionNote=model.Note?.Trim();task.UpdatedAtUtc=DateTime.UtcNow;
        editor.History(task,"OperationalDecided",new{request.Id,request.Kind,request.OriginalDueAt,request.OriginalAssigneeEmployeeId,request.OriginalStatus,Facts=beforeFacts},new{RequestStatus=request.Status,task.DueAt,task.AssignedToEmployeeId,task.Status,task.CompletedAt,task.CompletedDueAt,task.AcceptanceState,Note=model.Note});
        await editor.ValidateAggregation(task,ct);
        await db.SaveChangesAsync(ct);await Notice(task,new[]{request.RequestedByEmployeeId,task.AssignedToEmployeeId}.Concat(task.CreatedByEmployeeId.HasValue?[task.CreatedByEmployeeId.Value]:[]),$"decided:{request.Id}","Yêu cầu công việc đã được xử lý",ct);await db.SaveChangesAsync(ct);
    }
}
