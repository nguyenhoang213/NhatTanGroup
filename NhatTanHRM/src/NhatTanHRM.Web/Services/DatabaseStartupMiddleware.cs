using Microsoft.AspNetCore.Mvc.Controllers;
namespace NhatTanHRM.Services;

public sealed class DatabaseStartupMiddleware(RequestDelegate next,DatabaseStartupStatus status)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if(!status.Updated && context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is not null){
            context.Response.StatusCode=503;
            context.Response.ContentType="text/plain; charset=utf-8";
            context.Response.Headers.CacheControl="no-store";
            await context.Response.WriteAsync(status.Message,context.RequestAborted);
            return;
        }
        await next(context);
    }
}
