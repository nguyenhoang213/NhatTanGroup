using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Identity;
using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Services;

public sealed class PermissionHandler(UserManager<WebsiteUser> users) : AuthorizationHandler<OperationAuthorizationRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, OperationAuthorizationRequirement requirement)
    {
        var user = await users.GetUserAsync(context.User);
        if (user == null || !user.IsActive) return;
        if(requirement.Name.StartsWith("users.")&&!context.User.IsInRole("SuperAdmin"))return;
        if (context.User.IsInRole("SuperAdmin") ||
            (context.User.IsInRole("Admin") && !requirement.Name.StartsWith("users.")) ||
            context.User.HasClaim("permission", requirement.Name)) context.Succeed(requirement);
    }
}
