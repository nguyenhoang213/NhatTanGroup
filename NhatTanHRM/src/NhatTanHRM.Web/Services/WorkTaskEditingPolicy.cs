using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkTaskEditingPolicy
{
    public static bool CanEdit(WorkTask task, int employee, WorkWorkspace? source) =>
        !task.IsArchived && (source==null || WorkWorkspaceConfigurationPolicy.Allows(source,employee,"Edit")) &&
        (task.CreatedByEmployeeId==employee || task.AssignedToEmployeeId==employee ||
         task.Participants.Any(p=>p.EmployeeId==employee && p.Role==WorkTaskParticipantRole.Collaborator) ||
         source!=null && WorkWorkspaceAccess.CanManage(source,employee));
    public static bool CanOrganize(WorkTask task,int employee,WorkWorkspace? source) =>
        task.CreatedByEmployeeId==employee || source!=null && WorkWorkspaceAccess.CanManage(source,employee);
    public static int[] Related(WorkTask task) => task.Participants.Select(p=>p.EmployeeId)
        .Concat(task.CreatedByEmployeeId is int creator ? [creator] : []).Append(task.AssignedToEmployeeId).Concat(task.ReviewerEmployeeId is int r?[r]:[]).Distinct().Order().ToArray();
    public static void Validate(WorkTaskCreateModel model)
    {
        if(string.IsNullOrWhiteSpace(model.Title) || model.Title.Length>250 || model.Description?.Length>10000 ||
           !Enum.IsDefined(model.Priority) || !Enum.IsDefined(model.ProgressMethod) || model.Weight is <=0 or >100000 || model.DueAt<model.StartAt ||
           model.Collaborators.Length>100 || model.Followers.Length>100 ||
           model.Collaborators.Concat(model.Followers).Any(i=>i<=0) ||
           model.Collaborators.Concat(model.Followers).Distinct().Count()!=model.Collaborators.Length+model.Followers.Length)
            throw new RequestRuleException("Thông tin, thời gian, trọng số hoặc danh sách người tham gia không hợp lệ. Không chọn trùng người phối hợp và theo dõi.");
        if(model.Privacy.HasValue && !Enum.IsDefined(model.Privacy.Value))throw new RequestRuleException("Mức riêng tư không hợp lệ.");
    }
    public static void ValidateChanges(WorkTask task,WorkTaskEditModel model,bool hasReviewHistory)
    {
        Validate(model);
        if(model.ParentTaskId!=task.ParentTaskId || model.WorkspaceId!=task.WorkspaceId)
            throw new RequestRuleException("Không sửa quan hệ cha hoặc không gian bằng biểu mẫu này. Dùng thao tác chuyển không gian riêng.");
        if(task.AssignedToEmployeeId!=model.AssignedToEmployeeId && (task.Status!=WorkTaskStatus.Todo || task.Progress!=0))
            throw new RequestRuleException("Chỉ đổi người phụ trách trực tiếp trước khi bắt đầu. Chuyển giao công việc đang xử lý thuộc giai đoạn quy trình.");
        if((task.RequiresReview!=model.RequiresReview || task.ReviewerEmployeeId!=model.ReviewerEmployeeId) &&
           (task.Status!=WorkTaskStatus.Todo || task.Progress!=0 || hasReviewHistory))
            throw new RequestRuleException("Không thay đổi quy tắc hoặc người nghiệm thu sau khi công việc đã bắt đầu.");
        if(task.ProgressMethod!=model.ProgressMethod && task.Status is WorkTaskStatus.PendingReview or WorkTaskStatus.Completed or WorkTaskStatus.Cancelled)
            throw new RequestRuleException("Không đổi cách tính tiến độ trong khi nghiệm thu hoặc sau khi kết thúc.");
    }
    // A stored aggregate may only include children visible to every reader of its parent.
    public static bool SafeAggregate(WorkTask parent,WorkTask child)
    {
        if(parent.WorkspaceId!=child.WorkspaceId)return false;
        if(parent.WorkspaceId==null && (parent.Visibility!=WorkTaskVisibility.Private || child.Visibility!=WorkTaskVisibility.Private))return false;
        var p=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(parent);var c=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(child);
        if(c==WorkTaskPrivacy.Public)return true;
        if(p==WorkTaskPrivacy.Public || p==WorkTaskPrivacy.Restricted && c==WorkTaskPrivacy.Private)return false;
        return Related(parent).All(Related(child).Contains);
    }
    public static decimal Progress(WorkTaskProgressMethod method,IEnumerable<WorkTask> source)
    {
        var children=source.Where(c=>!c.IsArchived).ToArray();
        if(children.Length==0)return 0;
        if(children.Any(c=>c.Weight<=0 || c.Progress is <0 or >100))throw new RequestRuleException("Trọng số hoặc tiến độ công việc con không hợp lệ.");
        return Math.Round(method switch {
            WorkTaskProgressMethod.ChildrenAverage=>children.Average(c=>c.Progress),
            WorkTaskProgressMethod.WeightedChildren=>children.Sum(c=>c.Progress*c.Weight)/children.Sum(c=>c.Weight),
            _=>throw new RequestRuleException("Phương pháp tính tiến độ không hợp lệ.")
        },2,MidpointRounding.AwayFromZero);
    }
    public static decimal ChecklistProgress(int completed,int total)
    {
        if(total<0 || completed<0 || completed>total)throw new RequestRuleException("Số mục checklist không hợp lệ.");
        return total==0?0:Math.Round(100m*completed/total,2,MidpointRounding.AwayFromZero);
    }
    public static decimal DerivedProgress(WorkTask task,IEnumerable<WorkTask> children,int completed,int total) => task.ProgressMethod switch {
        WorkTaskProgressMethod.Manual=>task.Progress,
        WorkTaskProgressMethod.Checklist=>ChecklistProgress(completed,total),
        _=>Progress(task.ProgressMethod,children)
    };
    public static object Snapshot(WorkTask task)=>new{task.Title,task.Description,task.WorkspaceId,task.WorkGroupId,task.AssignedToEmployeeId,
        task.ReviewerEmployeeId,task.RequiresReview,task.StartAt,task.DueAt,task.Priority,task.Privacy,task.Visibility,task.ProgressMethod,task.Weight,
        Participants=task.Participants.Select(p=>new{p.EmployeeId,p.Role}).OrderBy(p=>p.EmployeeId).ThenBy(p=>p.Role).ToArray()};
}
