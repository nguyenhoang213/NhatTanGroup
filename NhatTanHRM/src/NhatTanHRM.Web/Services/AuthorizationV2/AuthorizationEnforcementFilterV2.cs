using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Services.AuthorizationV2;

// Runs after binding (resource guards need trusted persisted relationships), before every business action.
public sealed class AuthorizationEnforcementFilterV2(ApplicationDbContext db, IAuthorizationStoreV2? store = null) : IAsyncActionFilter, IOrderedFilter
{
    public int Order => int.MinValue + 1;
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor action) { context.Result = new ForbidResult(); return; }
        // Device intake lives outside MVC business controllers and is never assigned an Identity permission.
        if (action.ControllerTypeInfo.FullName == "NhatTanHRM.Controllers.AuthorizationV2.AuthorizationV2Controller") { await next(); return; }
        if (action.ControllerTypeInfo.Namespace != "NhatTanHRM.Controllers") { context.Result = new ForbidResult(); return; }
        var entry = EndpointRegistryV2.Find(action.ControllerName, action.ActionName, context.HttpContext.Request.Method);
        if (entry is null) { context.Result = new ForbidResult(); return; }
        var template = EndpointRegistryV2.Template(entry);
        if (AuthorizationPublicEndpointV2.IsPublic(entry, action)) { await next(); return; }
        var id = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id is null) { context.Result = new ChallengeResult(); return; }
        if (action.ControllerName == "Account" && action.ActionName == "Logout") { await next(); return; }
        var ct = context.HttpContext.RequestAborted;
        var state = await (store ?? new RequestAuthorizationStoreV2(db)).LoadAsync(id, ct);
        if (state is null || state.PolicyVersion < 1 || !state.Account.Active || state.Account.RoleCount != 1 || state.Account.LockoutEnd > DateTimeOffset.UtcNow)
        { context.Result = new ForbidResult(); return; }
        var engine = new AuthorizationEngineV2(new RuntimeSnapshotStoreV2(state));
        var resolution = await new EndpointResourceResolverV2(db).ResolveAsync(entry,
            new Dictionary<string, object?>(context.ActionArguments), state.Account, ct);
        if (template.Family == "Schedule" && entry.Verb == "POST")
            foreach (var code in resolution.Permissions)
                if (!(await engine.CheckAsync(id, code, ct)).Allowed) {
                    // Approvers enter planning only through their scoped View/Approve boundary.
                    // The runtime policy checks actual before/after dates and level 2 assignment.
                    var candidate=resolution with { Permissions=["Schedules.View","Schedules.Approve"] };
                    if(entry.Action is not ("Plan" or "SaveBatch") ||
                        (await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync(id,candidate,state.PolicyVersion,ct)).Allowed!=true){context.Result=new ForbidResult();return;}
                }
        resolution = await AuthorizationRuntimePolicyV2.ResolveAsync(db, entry, context.ActionArguments, state, resolution, ct);
        var decision = await new EndpointAuthorizationEvaluatorV2(engine).EvaluateAsync(id, resolution, state.PolicyVersion, ct);
        if (decision.Allowed != true)
        {
            if (resolution.Reason == "WorkTaskVersionConflict") { context.Result = new ConflictObjectResult("Công việc đã thay đổi, hãy tải lại trước khi lưu."); return; }
            if (resolution.Reason == "InvalidSchedulePlan") { context.Result = new BadRequestObjectResult("Dữ liệu hoặc phạm vi lịch không hợp lệ."); return; }
            context.Result = resolution.Reason is "NotificationOwnerMismatch" or "ContractOwnerMismatch" or "PersonalGroupOwnerMismatch" or "ProfileRequestOwnerMismatch" or "ExplanationScheduleOwnerMismatch" ? new NotFoundResult() : new ForbidResult();
            return;
        }
        // Report business validation only after identity, source access and action permission have passed.
        if (resolution.ValidationError is { } validationError) {
            context.Result = new BadRequestObjectResult(validationError);
            return;
        }
        // Collection protection is applied before Count, projection, paging, includes and Excel materialization.
        db.ConfigureAuthorizationScopeV2(state, action.ControllerName, action.ActionName);
        if (action.ControllerName == "MyWork" && action.ActionName is "Index" or "Create" or "Details")
            db.AuthorizationPersonalGroupsV2Visible = (await engine.CheckAsync(id, "PersonalWorkGroups.View", ct)).Allowed;
        var executed = await next();
        if (executed.Exception is UnauthorizedAccessException)
        { executed.ExceptionHandled = true; executed.Result = new ForbidResult(); }
    }
}

internal sealed class RuntimeSnapshotStoreV2(AuthorizationStateV2 state) : IAuthorizationStoreV2
{
    public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) =>
        Task.FromResult<AuthorizationStateV2?>(userId == state.Account.UserId ? state : null);
}
