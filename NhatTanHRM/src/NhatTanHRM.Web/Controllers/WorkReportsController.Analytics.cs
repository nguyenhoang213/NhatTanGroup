using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
namespace NhatTanHRM.Controllers;

public sealed partial class WorkReportsController
{
    [HttpGet]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(WorkspaceReportFilter filter,CancellationToken ct=default,string? panel=null)
    {
        if(!ModelState.IsValid || panel is not (null or "overview" or "report"))return BadRequest("Bộ lọc báo cáo không hợp lệ.");
        try{
            if(panel!=null && filter.Tab==null)filter=filter with{Tab=panel=="report"?"details":"overview"};
            filter=WorkspaceReportQuery.Normalize(filter,DateTime.UtcNow);
            using var suspension=db.SuspendAuthorizationScopeV2();
            var source=await Source(filter,ct);if(source==null)return Forbid();
            var user=User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var model=await new WorkReportAnalysisService(db).Page(user,filter,source.Value.Allowed,source.Value.Exportable,
                await permissions.AllowsAsync(user,filter.Mode=="management"?"WorkReports.Export":"PersonalWorkTasks.Export",ct:ct),ct);
            return Request.Headers["X-Work-List"]=="1"?PartialView("_Content",model):View(model);
        }catch(RequestRuleException error){return BadRequest(error.Message);}
    }

    [HttpPost,ValidateAntiForgeryToken]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> SaveDashboard(WorkAnalyticsPreferenceForm form,WorkspaceReportFilter filter,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Cấu hình báo cáo không hợp lệ.");
        using var suspension=db.SuspendAuthorizationScopeV2();
        var source=await Source(WorkspaceReportQuery.Normalize(filter,DateTime.UtcNow),ct);if(source==null)return Forbid();
        return Json(new{rowVersion=await WorkDashboardPreferences.Save(db,User.FindFirstValue(ClaimTypes.NameIdentifier)!,form,true,ct)});
    }

    [HttpGet]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Details(int id,WorkspaceReportFilter filter,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest();
        try{filter=WorkspaceReportQuery.Normalize(filter,DateTime.UtcNow);}catch(RequestRuleException error){return BadRequest(error.Message);}
        using var suspension=db.SuspendAuthorizationScopeV2();
        var source=await Source(filter,ct);if(source==null)return Forbid();
        if(!await source.Value.Allowed.AnyAsync(t=>t.Id==id,ct))return NotFound();
        var user=User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var scope=await permissions.GetScopeAsync(user,filter.Mode=="management"?"WorkReports.View":"PersonalWorkTasks.Report",ct);
        if(scope==null)return Forbid();
        var routes=new Microsoft.AspNetCore.Routing.RouteData(RouteData);routes.Values["controller"]="MyWork";
        ViewBag.ManagedReportMode=filter.Mode;ViewBag.ManagedReportWorkspaceId=filter.WorkspaceId;
        var controller=new MyWorkController(db,permissions,environment){ControllerContext=new ControllerContext(new ActionContext(HttpContext,routes,ControllerContext.ActionDescriptor)),ViewData=ViewData,TempData=TempData};
        return await controller.ReportObservationDetails(id,source.Value.Allowed,ct);
    }

    [HttpGet]
    [ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> Export(WorkspaceReportFilter filter,CancellationToken ct=default)
    {
        if(!ModelState.IsValid)return BadRequest("Bộ lọc báo cáo không hợp lệ.");
        try{
            filter=WorkspaceReportQuery.Normalize(filter,DateTime.UtcNow);
            using var suspension=db.SuspendAuthorizationScopeV2();
            var source=await Source(filter,ct);if(source==null)return Forbid();
            var user=User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            if(!await permissions.AllowsAsync(user,filter.Mode=="management"?"WorkReports.Export":"PersonalWorkTasks.Export",ct:ct))return Forbid();
            var analytics=new WorkReportAnalysisService(db);var q=analytics.Query(source.Value.Allowed,filter);var ids=source.Value.Exportable.Select(t=>t.Id);
            if(await q.AnyAsync(t=>!ids.Contains(t.Id),ct))return Forbid();
            var model=await analytics.Export(q,filter,ct);
            return File(WorkspaceReportExcel.Create(model),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Bao-cao-cong-viec.xlsx");
        }catch(RequestRuleException error){return BadRequest(error.Message);}
    }
}
