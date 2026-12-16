using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[TypeFilter(typeof(WorkWorkspaceMutationFilter), Order = int.MinValue)]
public sealed class WorkManagementController(ApplicationDbContext db, PermissionService permissions, IWebHostEnvironment environment) : Controller
{
    private WorkTaskAnalyticsService Analytics=>new(db,permissions);
    [HttpGet]
    public async Task<IActionResult> Details(int id,CancellationToken ct)
    {
        var user=User.FindFirstValue(ClaimTypes.NameIdentifier);if(user==null)return Forbid();
        var scope=await Analytics.Scope(user,ct);
        using var metadata=db.SuspendAuthorizationScopeV2();
        var archives=await permissions.GetScopeAsync(user,"WorkManagement.Delete",ct);
        if(!await WorkTaskAnalyticsQuery.Allowed(db,scope,archives!=null,archives).AnyAsync(t=>t.Id==id,ct))return NotFound();
        var routes=new Microsoft.AspNetCore.Routing.RouteData(RouteData);routes.Values["controller"]="MyWork";
        var controller=new MyWorkController(db,permissions,environment){
            ControllerContext=new ControllerContext(new ActionContext(HttpContext,routes,ControllerContext.ActionDescriptor)),
            ViewData=ViewData,TempData=TempData};
        return await controller.ManagedDetails(id,scope,ct,archives);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTask(int id, string rowVersion, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var scope = userId is null ? null : await permissions.GetScopeAsync(userId, "WorkTasks.Manage", ct);
        if (scope is null) return Forbid();
        var task = await WorkWorkspaceAccess.Writable(db, scope.EmployeeId ?? -1).SingleOrDefaultAsync(row => row.Id == id && !row.IsArchived, ct);
        if (task is null) return NotFound();
        if (!WorkTaskAccess.CanManage(scope, task.CreatedByEmployeeId, task.BranchId, task.DepartmentId))
            return Forbid();
        if (await db.WorkTasks.AnyAsync(row => row.ParentTaskId == id && !row.IsArchived, ct))
            return BadRequest("Hãy xóa các công việc con trước khi xóa công việc cha.");

        if(await db.WorkTaskOperationalRequests.AnyAsync(r=>r.WorkTaskId==task.Id && r.Status==WorkOperationalStatus.Pending,ct))return BadRequest("Xử lý yêu cầu vận hành trước khi lưu trữ.");
        if(task.ParentTaskId is int parentId && task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled)){
            var parent=await db.WorkTasks.SingleAsync(t=>t.Id==parentId,ct);if(parent.WorkflowRulesJson!=null && WorkTaskWorkflowPolicy.Rules(parent).Children)return BadRequest("Cần hoàn thành/hủy công việc con theo quy tắc của công việc cha.");
        }
        if(rowVersion!=Convert.ToBase64String(task.RowVersion))return Conflict("Công việc đã thay đổi. Hãy tải lại trước khi lưu trữ.");
        await WorkTaskMetadataService.GuardArchive(db,task.Id,ct);
        task.IsArchived = true;
        task.UpdatedAtUtc = DateTime.UtcNow;
        if (scope.EmployeeId is int actor)
            db.WorkTaskHistories.Add(new WorkTaskHistory { WorkTaskId = id, ActorEmployeeId = actor, Action = "Deleted" });
        db.AuditLogs.Add(new AuditLog { EmployeeID = scope.EmployeeId, UserID = userId,
            UserName = User.Identity?.Name, Action = "Delete", EntityName = "WorkTask", EntityID = id.ToString(),
            Description = "Lưu trữ công việc từ không gian quản lý.", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        return Request.Headers["X-Work-Ajax"]=="1"?Json(new{id}):RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(WorkAnalyticsFilter filter,CancellationToken ct=default)
    {
        if(!ModelState.IsValid)return BadRequest("Bộ lọc không hợp lệ.");
        var user=User.FindFirstValue(ClaimTypes.NameIdentifier);if(user==null)return Forbid();
        try{
            // Old bookmarks now lead to the single report page. Report access is checked again at the destination.
            if(await permissions.GetScopeAsync(user,"WorkReports.View",ct)==null)return Forbid();
            return Redirect(WorkReportLinks.Link(LegacyReport(filter)));
        }catch(UnauthorizedAccessException){return Forbid();}catch(RequestRuleException e){return BadRequest(e.Message);}
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDashboard(WorkAnalyticsPreferenceForm form,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Cấu hình không hợp lệ.");
        var user=User.FindFirstValue(ClaimTypes.NameIdentifier);if(user==null)return Forbid();
        return Json(new{rowVersion=await Analytics.Save(user,form,ct)});
    }
    [HttpGet]
    public async Task<IActionResult> Export(WorkAnalyticsFilter filter,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        var user=User.FindFirstValue(ClaimTypes.NameIdentifier);if(user==null)return Forbid();
        try{
            if(await permissions.GetScopeAsync(user,"WorkReports.View",ct)==null)return Forbid();
            return Redirect(WorkReportLinks.Link(LegacyReport(filter)));
        }
        catch(UnauthorizedAccessException){return Forbid();}catch(RequestRuleException e){return BadRequest(e.Message);}
    }

    private static WorkspaceReportFilter LegacyReport(WorkAnalyticsFilter filter)
    {
        filter=WorkTaskAnalyticsQuery.Normalize(filter,DateTime.UtcNow);
        return new(){Mode="management",Tab=filter.Tab switch{"employees"=>"employees","groups"=>"groups","all"=>"details",_=>"overview"},
            Keyword=filter.Keyword,DatePreset=filter.DatePreset,From=filter.FromDate?.ToDateTime(TimeOnly.MinValue),To=filter.ToDate?.ToDateTime(TimeOnly.MinValue),
            DateBasis=filter.DateBasis=="activity"?"created":filter.DateBasis,Tree=filter.Tree,Resolution=filter.Resolution,Percent=filter.Percent,
            BranchId=filter.BranchIds.Length==1?filter.BranchIds[0]:null,DepartmentId=filter.DepartmentIds.Length==1?filter.DepartmentIds[0]:null,
            EmployeeId=filter.EmployeeIds.Length==1?filter.EmployeeIds[0]:filter.PersonId,WorkspaceId=filter.WorkspaceIds.Length==1?filter.WorkspaceIds[0]:null,
            GroupId=filter.GroupIds.Length==1?filter.GroupIds[0]:null,CreatorId=filter.CreatorIds.Length==1?filter.CreatorIds[0]:null,
            Status=filter.Statuses.Length==1?filter.Statuses[0]:null,Priority=filter.Priorities.Length==1?filter.Priorities[0]:null,
            Metric=filter.Metric is "overdue" or "dueSoon" or "onTime" or "late" or "completed" or "pendingReview"?filter.Metric:"all"};
    }
}
