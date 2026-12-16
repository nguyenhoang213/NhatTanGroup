using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed partial class WorkTaskEditor
{
    public async Task<bool> CanReceive(int person,WorkTask task,string? command,CancellationToken ct)
    {
        if(!await WorkWorkspaceAccess.Readable(db,person).AnyAsync(t=>t.Id==task.Id,ct))return false;
        var user=await db.Users.AsNoTracking().Where(u=>u.EmployeeID==person && u.isActive && u.Employee!=null && u.Employee.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow))
            .Select(u=>new{u.Id,u.Employee!.BranchID,u.Employee.DepartmentID}).SingleOrDefaultAsync(ct);if(user==null)return false;
        foreach(var code in new[]{"PersonalWorkTasks.View",task.WorkspaceId.HasValue?"PersonalWorkTasks.SharedView":null,command}.Where(s=>s!=null).Distinct()){
            var scope=await permissions.GetScopeAsync(user.Id,code!,ct);if(scope==null || !scope.Allows(person,user.BranchID,user.DepartmentID,person))return false;
        }
        return true;
    }
    public async Task ValidateReviewer(WorkTask task,CancellationToken ct)
    {
        if(!task.RequiresReview)return;
        WorkTaskWorkflowPolicy.ValidateFields(task,WorkTaskWorkflowPolicy.Rules(task));
        var user=await db.Users.Where(u=>u.EmployeeID==task.ReviewerEmployeeId && u.isActive && u.Employee!=null && u.Employee.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow))
            .Select(u=>new{u.Id,u.EmployeeID,u.Employee!.BranchID,u.Employee.DepartmentID}).SingleOrDefaultAsync(ct);
        if(user==null)throw new RequestRuleException("Người nghiệm thu cần tài khoản đang hoạt động.");
        foreach(var code in new[]{"PersonalWorkTasks.Review","PersonalWorkTasks.View",task.WorkspaceId.HasValue?"PersonalWorkTasks.SharedView":null}.Where(c=>c!=null)){
            var scope=await permissions.GetScopeAsync(user.Id,code!,ct);
            if(scope==null || !scope.Allows(user.EmployeeID,user.BranchID,user.DepartmentID,user.EmployeeID))throw new RequestRuleException("Người nghiệm thu chưa có đủ quyền xem và nghiệm thu trong hệ thống.");
        }
    }
}
