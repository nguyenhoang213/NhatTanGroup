using System.Text.Json;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed record WorkTaskRules(bool Acceptance=false,bool Review=false,bool Checklist=true,bool Children=true,
    bool Result=true,bool CancelReason=true,bool Reopen=true,bool Deadline=false,bool Description=false,int Version=1,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? ReportRequired=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? Notifications=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] bool? Reminders=null);

public static class WorkTaskWorkflowPolicy
{
    public static WorkTaskRules Rules(WorkTask task) => ReadRules(task) with { Result = task.WorkspaceId != null && ReadRules(task).Result };
    private static WorkTaskRules ReadRules(WorkTask task)=>task.WorkflowRulesJson==null
        ?new(false,task.RequiresReview,false,true,false,true,true,false,false,0)
        :JsonSerializer.Deserialize<WorkTaskRules>(task.WorkflowRulesJson)??throw new RequestRuleException("Snapshot quy trình không hợp lệ.");
    public static WorkTaskRules Defaults(WorkWorkspaceSettings? settings,bool review)=>new(settings?.RequireAcceptance??false,
        review || settings?.DefaultRequiresReview==true,settings?.RequireCompletedChecklist??true,settings?.RequireCompletedChildren??true,
        settings?.RequireResult??false,settings?.RequireCancellationReason??true,settings?.AllowReopen??true,settings?.RequireDeadline??false,settings?.RequireDescription??false);
    public static void Snapshot(WorkTask task,WorkWorkspaceSettings? settings)
    {
        var rules=Defaults(settings,task.RequiresReview);task.RequiresReview=rules.Review;
        task.WorkflowRulesJson=JsonSerializer.Serialize(rules);task.AcceptanceState=rules.Acceptance?WorkAcceptanceState.Pending:WorkAcceptanceState.NotRequired;
        ValidateFields(task,rules);
    }
    public static void ValidateFields(WorkTask task,WorkTaskRules rules)
    {
        if(rules.Deadline && task.DueAt==null || rules.Description && string.IsNullOrWhiteSpace(task.Description))throw new RequestRuleException("Quy trình yêu cầu deadline và/hoặc mô tả. Hãy bổ sung trường bắt buộc.");
        if(rules.Review && !task.RequiresReview || task.RequiresReview && (!task.ReviewerEmployeeId.HasValue || task.ReviewerEmployeeId==task.AssignedToEmployeeId))
            throw new RequestRuleException("Phải có một người nghiệm thu khác người phụ trách; không được bỏ yêu cầu nghiệm thu đã chốt.");
    }
    public static void Accepted(WorkTask task)
    {
        if(Rules(task).Acceptance && task.AcceptanceState!=WorkAcceptanceState.Accepted)throw new RequestRuleException("Công việc phải được người phụ trách tiếp nhận trước khi xử lý.");
    }
    public static void Accept(WorkTask task,int actor,bool accept,string? reason)
    {
        if(actor!=task.AssignedToEmployeeId || !Rules(task).Acceptance || task.Status!=WorkTaskStatus.Todo || task.AcceptanceState!=WorkAcceptanceState.Pending)
            throw new RequestRuleException("Chỉ người phụ trách được xử lý lần tiếp nhận đang chờ.");
        if(!accept && string.IsNullOrWhiteSpace(reason))throw new RequestRuleException("Nhập lý do từ chối tiếp nhận.");
        task.AcceptanceState=accept?WorkAcceptanceState.Accepted:WorkAcceptanceState.Declined;
    }
    public static void ReadyToFinish(WorkTask task,bool incompleteChecklist,bool incompleteChildren,bool pendingRequests)
    {
        Accepted(task);var r=Rules(task);ValidateFields(task,r);
        var missing = new List<string>();
        if(r.Checklist && incompleteChecklist) missing.Add("Hoàn thành các mục checklist còn lại");
        if(incompleteChildren) missing.Add("Hoàn thành hoặc hủy các công việc con còn mở");
        if(task.RequiresReview && string.IsNullOrWhiteSpace(task.Result)) missing.Add("Nhập và lưu kết quả thực hiện trong tab Tổng quan");
        if(pendingRequests) missing.Add("Xử lý các yêu cầu vận hành đang chờ");
        if(missing.Count > 0) throw new RequestRuleException("Chưa thể hoàn thành công việc: " + string.Join("; ", missing) + ".");
    }
    public static void Transition(WorkTask task,int actor,WorkTaskStatus target,string? note,int? rating,
        bool incompleteChecklist=false,bool incompleteChildren=false,bool pendingRequests=false)
    {
        if(!Enum.IsDefined(target) || task.IsArchived)throw new RequestRuleException("Trạng thái không hợp lệ.");
        if(task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled)throw new RequestRuleException("Dùng yêu cầu mở lại có lý do; không đổi trạng thái trực tiếp.");
        var assignee=actor==task.AssignedToEmployeeId;var creator=actor==task.CreatedByEmployeeId;
        var reviewer=actor==task.ReviewerEmployeeId && actor!=task.AssignedToEmployeeId;
        var valid=(task.Status,target) switch{
            (WorkTaskStatus.Todo or WorkTaskStatus.Blocked or WorkTaskStatus.OnHold,WorkTaskStatus.InProgress)=>assignee,
            (WorkTaskStatus.InProgress,WorkTaskStatus.Blocked or WorkTaskStatus.OnHold)=>assignee,
            (WorkTaskStatus.Todo or WorkTaskStatus.InProgress or WorkTaskStatus.Blocked or WorkTaskStatus.OnHold,WorkTaskStatus.Cancelled)=>creator,
            (WorkTaskStatus.InProgress,WorkTaskStatus.PendingReview)=>assignee && task.RequiresReview,
            (WorkTaskStatus.InProgress,WorkTaskStatus.Completed)=>assignee && !task.RequiresReview,
            (WorkTaskStatus.PendingReview,WorkTaskStatus.Completed or WorkTaskStatus.InProgress)=>reviewer && task.RequiresReview,
            _=>false};
        if(!valid)throw new UnauthorizedAccessException();
        if(target!=WorkTaskStatus.Cancelled)Accepted(task);
        if(target is WorkTaskStatus.Blocked or WorkTaskStatus.OnHold || task.Status==WorkTaskStatus.PendingReview && target==WorkTaskStatus.InProgress || target==WorkTaskStatus.Cancelled && Rules(task).CancelReason)
            if(string.IsNullOrWhiteSpace(note))throw new RequestRuleException("Nhập lý do hoặc nhận xét.");
        if(target is WorkTaskStatus.Completed or WorkTaskStatus.PendingReview)ReadyToFinish(task,incompleteChecklist,incompleteChildren,pendingRequests);
        if(task.Status==WorkTaskStatus.PendingReview && target==WorkTaskStatus.Completed && rating is not (>=1 and <=5))throw new RequestRuleException("Chọn đánh giá chất lượng từ 1 đến 5 sao.");
        if(target==WorkTaskStatus.Cancelled && pendingRequests)throw new RequestRuleException("Rút hoặc xử lý yêu cầu đang chờ trước khi hủy công việc.");
    }
    public static bool PersonalSelf(WorkTask task,int actor)=>task.WorkspaceId==null && task.CreatedByEmployeeId==actor;
    public static bool CanDecide(WorkTask task,WorkWorkspace? source,int actor,int requester,WorkOperationalKind? kind=null)=>
        kind is WorkOperationalKind.Extension or WorkOperationalKind.Cancel
            ? actor!=requester && (actor==task.CreatedByEmployeeId || task.CreatedByEmployeeId==null && source!=null && WorkWorkspaceAccess.CanManage(source,actor))
            : PersonalSelf(task,actor) || actor!=requester && (task.CreatedByEmployeeId==actor || source!=null && WorkWorkspaceAccess.CanManage(source,actor));
    public static void DeadlineChange(WorkTask task,int actor,DateTime? due)
    {
        if(task.DueAt==due)return;
        if(actor!=task.CreatedByEmployeeId)throw new RequestRuleException("Chỉ người tạo được đổi deadline trực tiếp. Người được giao cần gửi yêu cầu gia hạn.");
        if(task.IsArchived || task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview)
            throw new RequestRuleException("Trả lại hoặc mở lại công việc trước khi thay đổi deadline.");
    }
    public static void ValidateRequest(WorkTask task,WorkOperationalKind kind,int actor,string reason,DateTime? due,int? assignee,bool pending,bool organizer=false)
    {
        if(kind is WorkOperationalKind.Extension or WorkOperationalKind.Cancel && actor==task.CreatedByEmployeeId)
            throw new RequestRuleException("Người tạo đổi deadline hoặc hủy trực tiếp, không cần gửi yêu cầu cho chính mình.");
        if(string.IsNullOrWhiteSpace(reason) || reason.Length>1000 || !Enum.IsDefined(kind) || pending)throw new RequestRuleException("Nhập lý do hợp lệ và xử lý yêu cầu đang mở trước khi gửi tiếp.");
        if(kind==WorkOperationalKind.Reopen){
            if(task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled) || !Rules(task).Reopen || actor!=task.CreatedByEmployeeId && actor!=task.AssignedToEmployeeId && !organizer)
                throw new RequestRuleException("Không thể gửi yêu cầu mở lại công việc này.");
        }else{
            if(actor!=task.AssignedToEmployeeId && !(organizer && kind==WorkOperationalKind.Transfer) || task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview)throw new RequestRuleException("Người phụ trách hoặc người tổ chức đủ quyền gửi chuyển giao khi công việc chưa kết thúc hoặc chờ nghiệm thu.");
            if(kind==WorkOperationalKind.Extension && (!due.HasValue || due<=task.DueAt || due<=DateTime.UtcNow.AddHours(7) || due<task.StartAt))throw new RequestRuleException("Deadline đề xuất phải ở tương lai và lớn hơn deadline hiện tại.");
            if(kind==WorkOperationalKind.Transfer && (!assignee.HasValue || assignee<=0 || assignee==task.AssignedToEmployeeId))throw new RequestRuleException("Chọn người phụ trách mới khác người hiện tại.");
        }
    }
    public static void Unchanged(WorkTask task,WorkTaskOperationalRequest request)
    {
        if(request.Status!=WorkOperationalStatus.Pending || request.OriginalAssigneeEmployeeId!=task.AssignedToEmployeeId || request.OriginalDueAt!=task.DueAt ||
           (request.Kind==WorkOperationalKind.Reopen?request.OriginalStatus!=task.Status:task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview))
            throw new RequestRuleException("Yêu cầu đã được xử lý hoặc dữ liệu nguồn đã thay đổi. Rút yêu cầu cũ và gửi lại.");
    }
    public static void ApplyApproved(WorkTask task,WorkTaskOperationalRequest request)
    {
        Unchanged(task,request);
        switch(request.Kind){
            case WorkOperationalKind.Extension:
                if(!request.ProposedDueAt.HasValue || request.ProposedDueAt<=DateTime.UtcNow.AddHours(7) || request.ProposedDueAt<=task.DueAt || request.ProposedDueAt<task.StartAt)throw new RequestRuleException("Deadline đề xuất không còn hợp lệ.");
                task.DueAt=request.ProposedDueAt;break;
            case WorkOperationalKind.Cancel:
                if(task.CreatedByEmployeeId is int creator) Transition(task,creator,WorkTaskStatus.Cancelled,request.Reason,null);
                else if(task.IsArchived || task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview || Rules(task).CancelReason && string.IsNullOrWhiteSpace(request.Reason)) throw new RequestRuleException("Không thể hủy công việc ở trạng thái hiện tại hoặc thiếu lý do.");
                task.Status=WorkTaskStatus.Cancelled;task.CustomStatusId=null;break;
            case WorkOperationalKind.Transfer:
                if(!request.ProposedAssigneeEmployeeId.HasValue || request.ProposedAssigneeEmployeeId<=0 || request.ProposedAssigneeEmployeeId==task.AssignedToEmployeeId || task.RequiresReview && request.ProposedAssigneeEmployeeId==task.ReviewerEmployeeId)throw new RequestRuleException("Người nhận chuyển giao không hợp lệ hoặc trùng người nghiệm thu.");
                task.AssignedToEmployeeId=request.ProposedAssigneeEmployeeId.Value;
                task.AcceptanceState=Rules(task).Acceptance?WorkAcceptanceState.Pending:WorkAcceptanceState.NotRequired;
                if(task.AcceptanceState==WorkAcceptanceState.Pending)task.Status=WorkTaskStatus.Todo;break;
            case WorkOperationalKind.Reopen:
                if(!Rules(task).Reopen || task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled))throw new RequestRuleException("Không thể mở lại.");
                task.AcceptanceState=Rules(task).Acceptance?WorkAcceptanceState.Pending:WorkAcceptanceState.NotRequired;
                task.Status=task.AcceptanceState==WorkAcceptanceState.Pending?WorkTaskStatus.Todo:WorkTaskStatus.InProgress;
                task.CompletedAt=null;task.CompletedDueAt=null;break;
            default:throw new RequestRuleException("Loại yêu cầu không hợp lệ.");
        }
    }
    public static void ReviewerChange(WorkTask task,WorkWorkspace? source,int actor,int reviewer,string reason)
    {
        if(!WorkTaskEditingPolicy.CanOrganize(task,actor,source) || !task.RequiresReview || task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled ||
           string.IsNullOrWhiteSpace(reason) || reason.Length>1000 || reviewer<=0 || reviewer==task.ReviewerEmployeeId || reviewer==task.AssignedToEmployeeId)
            throw new RequestRuleException("Chỉ người tổ chức đủ quyền được chuyển người nghiệm thu của công việc chưa kết thúc, kèm lý do và người mới khác phụ trách.");
    }
    public static void ReviewRecords(WorkTaskStatus from,WorkTaskStatus target,int openReviews)
    {
        if(target==WorkTaskStatus.PendingReview && openReviews!=0 || from==WorkTaskStatus.PendingReview && openReviews!=1)
            throw new RequestRuleException("Số lượt nghiệm thu đang mở không nhất quán. Cần rà soát lịch sử trước khi xử lý; không tự tạo hoặc đóng lượt khác.");
    }
    public static void StructureChange(WorkTask task)
    {
        if(task.Status is WorkTaskStatus.PendingReview or WorkTaskStatus.Completed or WorkTaskStatus.Cancelled)
            throw new RequestRuleException("Không sửa checklist hoặc thêm công việc con khi đang nghiệm thu/đã kết thúc. Trả lại hoặc mở lại công việc trước.");
    }
}
