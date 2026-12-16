using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed partial class WorkTaskEditor
{
    public async Task SetDeadline(WorkTaskDeadlineModel model,CancellationToken ct)
    {
        var task=await Load(model.Id,"PersonalWorkTasks.Edit","Edit",model.RowVersion,ct);
        if(task.CreatedByEmployeeId!=employee)throw new UnauthorizedAccessException();
        WorkTaskWorkflowPolicy.DeadlineChange(task,employee,model.DueAt);
        if(model.DueAt==task.DueAt)return;
        if(model.DueAt<task.StartAt)throw new RequestRuleException("Hạn xử lý phải bằng hoặc sau ngày giờ bắt đầu.");
        await NoOpenRequests(task.Id,ct);
        var before=new{task.DueAt};
        task.DueAt=model.DueAt;
        WorkTaskWorkflowPolicy.ValidateFields(task,WorkTaskWorkflowPolicy.Rules(task));
        task.UpdatedAtUtc=DateTime.UtcNow;
        History(task,"DeadlineChanged",before,new{task.DueAt});
        await db.SaveChangesAsync(ct);
    }
}
