using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed partial class WorkTaskEditor
{
    public async Task NoOpenRequests(int id,CancellationToken ct)
    {
        if(await db.WorkTaskOperationalRequests.AnyAsync(r=>r.WorkTaskId==id && r.Status==WorkOperationalStatus.Pending,ct))throw new RequestRuleException("Rút hoặc xử lý yêu cầu vận hành đang chờ trước khi thay đổi tổ chức/deadline hoặc lưu trữ.");
    }
    public async Task ArchiveGuard(WorkTask task,CancellationToken ct,IReadOnlySet<int>? entireSet=null)
    {
        await WorkTaskMetadataService.GuardArchive(db,task.Id,ct);
        await NoOpenRequests(task.Id,ct);
        if(task.ParentTaskId is int parent && (entireSet==null || !entireSet.Contains(parent)) && task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled)){
            var p=await db.WorkTasks.SingleAsync(t=>t.Id==parent,ct);
            if(p.WorkflowRulesJson!=null && WorkTaskWorkflowPolicy.Rules(p).Children)throw new RequestRuleException("Công việc cha yêu cầu hoàn thành công việc con; hoàn thành/hủy có lý do hoặc chọn lưu trữ cả cây.");
        }
    }
    public async Task EditWorkflowGuard(WorkTask task,WorkTaskEditModel model,CancellationToken ct)
    {
        if(task.DueAt!=model.DueAt || task.AssignedToEmployeeId!=model.AssignedToEmployeeId || task.WorkGroupId!=model.WorkGroupId || task.ReviewerEmployeeId!=model.ReviewerEmployeeId || task.RequiresReview!=model.RequiresReview || model.Privacy.HasValue && WorkWorkspaceConfigurationPolicy.EffectivePrivacy(task)!=model.Privacy)
            await NoOpenRequests(task.Id,ct);
        WorkTaskWorkflowPolicy.DeadlineChange(task,employee,model.DueAt);
        var candidate=new WorkTask{DueAt=model.DueAt,Description=model.Description,RequiresReview=model.RequiresReview,ReviewerEmployeeId=model.ReviewerEmployeeId,AssignedToEmployeeId=model.AssignedToEmployeeId};
        WorkTaskWorkflowPolicy.ValidateFields(candidate,WorkTaskWorkflowPolicy.Rules(task));
    }
}
