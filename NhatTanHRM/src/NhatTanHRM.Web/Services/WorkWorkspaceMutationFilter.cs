using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

namespace NhatTanHRM.Services;

// One module-local transaction coordinates member removal, assignment and task mutations.
// No hosted work, database creation, migration or application startup is performed here.
public sealed class WorkWorkspaceMutationFilter(ApplicationDbContext db) : IAsyncActionFilter, IOrderedFilter
{
    public int Order => int.MinValue;
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {

        if (await PersonalSpaceAccess.EmployeeIdAsync(db, context.HttpContext.User, context.HttpContext.RequestAborted) == null) {
            var observer=false;
            if(context.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor landing && landing.ControllerName=="WorkManagement" &&
                (HttpMethods.IsGet(context.HttpContext.Request.Method) && landing.ActionName is "Index" or "Details" || HttpMethods.IsPost(context.HttpContext.Request.Method) && landing.ActionName=="SaveDashboard")){
                var user=context.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var store=new AuthorizationV2.RequestAuthorizationStoreV2(db);
                var engine=new AuthorizationV2.AuthorizationEngineV2(store);
                if(user!=null && await engine.IsSuperAdminAsync(user,context.HttpContext.RequestAborted) &&
                    (landing.ActionName=="Index" || (await store.LoadAsync(user,context.HttpContext.RequestAborted))?.Account.EmployeeId==null)){
                    observer=true;
                }
            }
            if (context.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor system && system.ControllerName == "SystemWork")
                observer = await SystemWorkAccess.IsAdmin(db, context.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, context.HttpContext.RequestAborted);
            if(context.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor report && report.ControllerName=="WorkReports" &&
                (HttpMethods.IsGet(context.HttpContext.Request.Method) && report.ActionName is "Index" or "Details" or "Subject" or "Export" || HttpMethods.IsPost(context.HttpContext.Request.Method) && report.ActionName=="SaveDashboard") &&
                (context.ActionArguments.Values.OfType<Models.ViewModels.WorkspaceReportFilter>().SingleOrDefault()?.Mode ?? context.HttpContext.Request.Query["mode"].FirstOrDefault() ?? "management")=="management"){
                var user=context.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var store=new AuthorizationV2.RequestAuthorizationStoreV2(db);
                observer=user!=null && (await store.LoadAsync(user,context.HttpContext.RequestAborted))?.Account.EmployeeId==null &&
                    (await new AuthorizationV2.AuthorizationEngineV2(store).CheckAsync(user,"WorkReports.View",context.HttpContext.RequestAborted)).Allowed;
            }
            if(!observer){context.Result = new ForbidResult(); return;}
        }
        if (!HttpMethods.IsPost(context.HttpContext.Request.Method)) { await next(); return; }
        var ct = context.HttpContext.RequestAborted;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'QuanLyNhanSu.Workspaces.Mutations',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000; IF @r<0 THROW 51110,N'Không thể khóa không gian, hãy thử lại.',1;", ct);
        var committed=false;
        try{
        var result = await next();
        if(result.Exception is UnauthorizedAccessException){result.ExceptionHandled=true;result.Result=new ForbidResult();}
        if (result.Exception is RequestRuleException rule) {
            result.ExceptionHandled = true;
            result.Result = new BadRequestObjectResult(rule.Message);
        }
        if (result.Exception is DbUpdateConcurrencyException) {
            result.ExceptionHandled = true;
            result.Result = new ConflictObjectResult("Dữ liệu đã thay đổi. Vui lòng tải lại trước khi lưu.");
        }
        // Preview POSTs need binding and CSRF, but must never advance a task's RowVersion.
        if(context.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor preview &&
            preview.ControllerName=="MyWork" && preview.ActionName is "PreviewLibrary" or "PreviewRecurring" or "PreviewSchedule")return;
        if (result.Exception == null && !result.ExceptionHandled && result.Result is not (ForbidResult or BadRequestResult or BadRequestObjectResult or ConflictObjectResult or NotFoundResult or ObjectResult { StatusCode: >= 400 })) {
            // Detail writes advance the parent version too; a stale toggle/upload cannot silently win.
            var taskIds = db.ChangeTracker.Entries().Select(e => e.Entity switch {
                Models.WorkTaskChecklist c => c.WorkTaskId,
                Models.WorkTaskComment c => c.WorkTaskId,
                Models.WorkTaskAttachment a => a.WorkTaskId,
                Models.WorkTaskOperationalRequest r => r.WorkTaskId,
                _ => 0
            }).Where(id => id > 0).Distinct().ToArray();
            foreach (var task in await db.WorkTasks.Where(t => taskIds.Contains(t.Id)).ToListAsync(ct)) {
                task.UpdatedAtUtc = DateTime.UtcNow;
                db.Entry(task).Property(t => t.UpdatedAtUtc).IsModified = true;
            }
            try{
            var touched=db.ChangeTracker.Entries<Models.WorkTask>().Select(e=>e.Entity.Id).Concat(taskIds).Where(id=>id>0).Distinct().ToArray();
            if(touched.Length>0){
                var actor=await PersonalSpaceAccess.EmployeeIdAsync(db,context.HttpContext.User,ct);
                var user=context.HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if(actor==null && !(context.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor assignment && assignment.ControllerName=="SystemWork" && await SystemWorkAccess.IsAdmin(db,user,ct)))throw new UnauthorizedAccessException();
                await WorkTaskRollup.Apply(db,touched,actor,ct,user);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);committed=true;
            }catch(RequestRuleException aggregateRule){result.Result=new BadRequestObjectResult(aggregateRule.Message);}
            catch(DbUpdateConcurrencyException){result.Result=new ConflictObjectResult("Dữ liệu đã thay đổi. Hãy tải lại trước khi lưu.");}
        }
        }finally{if(!committed && context.HttpContext.Items.TryGetValue("WorkTaskUploadRollback",out var rollback) && rollback is Action cleanup)cleanup();}
    }
}
