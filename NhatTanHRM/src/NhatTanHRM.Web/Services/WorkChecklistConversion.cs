using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

// Permission, RowVersion and transaction are enforced by the existing Create/Editor/filter flow.
public static class WorkChecklistConversion
{
    public static void Complete(WorkTaskChecklist item, WorkTask child)
    {
        if(item.IsArchived || child.Id<=0 || child.ParentTaskId!=item.WorkTaskId)
            throw new RequestRuleException("Checklist chưa thể chuyển đổi. Công việc con cần được lưu đúng việc cha trước.");
        item.IsArchived=true;
    }
}
