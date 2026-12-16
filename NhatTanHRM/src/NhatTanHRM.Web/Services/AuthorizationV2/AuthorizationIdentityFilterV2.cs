using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using NhatTanHRM.Data;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Services.AuthorizationV2;

// Identity and registry gate runs before model binding and anti-forgery; resource guards run after binding.
public sealed class AuthorizationIdentityFilterV2(IAuthorizationStoreV2 store) : IAsyncAuthorizationFilter, IOrderedFilter
{
    public int Order => int.MinValue;
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var ct = context.HttpContext.RequestAborted;
        if (context.ActionDescriptor is not ControllerActionDescriptor action) { context.Result = new ForbidResult(); return; }
        var admin = action.ControllerTypeInfo.FullName == "NhatTanHRM.Controllers.AuthorizationV2.AuthorizationV2Controller";
        var entry = EndpointRegistryV2.Find(action.ControllerName, action.ActionName, context.HttpContext.Request.Method);
        if (!admin && entry is null) { context.Result = new ForbidResult(); return; }
        if (AuthorizationPublicEndpointV2.IsPublic(entry, action)) return;
        var actor = context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) { context.Result = new ChallengeResult(); return; }
        if (action.ControllerName == "Account" && action.ActionName == "Logout") return;
        var state = await store.LoadAsync(actor, ct);
        if (state is null || state.PolicyVersion < 1 || !state.Account.Active || state.Account.LockoutEnd > DateTimeOffset.UtcNow || state.Account.RoleCount != 1)
        { context.Result = new ForbidResult(); return; }
        if (admin && !await new AuthorizationEngineV2(new RuntimeSnapshotStoreV2(state)).IsSuperAdminAsync(actor, ct)) context.Result = new ForbidResult();
    }
}
