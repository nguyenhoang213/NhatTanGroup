using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Services;
using Microsoft.Data.SqlClient;

namespace NhatTanHRM.ViewComponents;

public sealed class HeaderNotificationsViewComponent(
    NotificationInbox inbox,
    ILogger<HeaderNotificationsViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        {
            var actor = HttpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var engine = HttpContext.RequestServices.GetRequiredService<NhatTanHRM.Services.AuthorizationV2.AuthorizationEngineV2>();
            if (actor is null || !(await engine.CheckAsync(actor, "PersonalNotifications.View", HttpContext.RequestAborted)).Allowed) return Content(string.Empty);
        }
        if (HttpContext.User.Identity?.IsAuthenticated != true)
            return Content(string.Empty);

        var requestAborted = HttpContext.RequestAborted;
        if (requestAborted.IsCancellationRequested)
            return Content(string.Empty);

        try
        {
            return View(await inbox.GetHeaderAsync(HttpContext.User, false, requestAborted));
        }
        catch (OperationCanceledException) when (requestAborted.IsCancellationRequested)
        {
            return Content(string.Empty);
        }
        catch (SqlException ex) when (ex.Number == 208 &&
                                      (ex.Message.Contains("'Notifications'", StringComparison.OrdinalIgnoreCase) ||
                                       ex.Message.Contains("'dbo.Notifications'", StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogError(ex, "Thiếu bảng Notifications. Kiểm tra migration AddNotifications trên cơ sở dữ liệu của ứng dụng.");
            return Content(string.Empty);
        }
    }
}
