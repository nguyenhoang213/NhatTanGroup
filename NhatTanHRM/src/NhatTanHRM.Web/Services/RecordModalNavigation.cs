using Microsoft.AspNetCore.Mvc;

namespace NhatTanHRM.Services;

public static class RecordModalNavigation
{
    public static IActionResult RecordSaved(this Controller controller, object id, IActionResult fallback,
        string detailAction = "Details", string? detailController = null, object? detailValues = null)
    {
        if (controller.Request.Headers["X-Record-Modal"] != "1") return fallback;
        var message = controller.TempData["Success"] as string;
        controller.TempData.Remove("Success");
        return controller.Json(new
        {
            success = true,
            id,
            detailUrl = controller.Url.Action(detailAction, detailController, detailValues ?? new { id }),
            message
        });
    }
}
