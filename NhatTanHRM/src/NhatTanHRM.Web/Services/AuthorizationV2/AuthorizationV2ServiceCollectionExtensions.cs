using Microsoft.Extensions.DependencyInjection.Extensions;

namespace NhatTanHRM.Services.AuthorizationV2;

public static class AuthorizationV2ServiceCollectionExtensions
{
    // Existing V2 engine, endpoint authorization and audited administration; no release activation services.
    public static IServiceCollection AddAuthorizationV2(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IAuthorizationStoreV2, RequestAuthorizationStoreV2>();
        services.TryAddScoped<AuthorizationEngineV2>();
        services.TryAddScoped<AuthorizationConfigurationV2>();
        services.TryAddScoped<AuthorizationAdministrationV2>();
        services.TryAddScoped<SidebarServiceV2>();
        services.TryAddScoped<AuthorizationEnforcementFilterV2>();
        services.TryAddScoped<AuthorizationIdentityFilterV2>();
        return services;
    }
}
