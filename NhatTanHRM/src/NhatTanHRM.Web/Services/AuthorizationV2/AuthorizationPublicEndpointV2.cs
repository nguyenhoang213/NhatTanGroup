using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Services.AuthorizationV2;

public static class AuthorizationPublicEndpointV2
{
    // AllowAnonymous alone never exempts a business endpoint from its registered permission.
    public static bool IsPublic(EndpointEntryV2? entry, ControllerActionDescriptor action) =>
        entry is not null && EndpointRegistryV2.Template(entry) is { Family: "Account" or "CandidatePublic", Operation: "Public" } &&
        (action.EndpointMetadata.OfType<IAllowAnonymous>().Any() ||
         action.MethodInfo.IsDefined(typeof(AllowAnonymousAttribute), true) ||
         action.ControllerTypeInfo.IsDefined(typeof(AllowAnonymousAttribute), true));
}
