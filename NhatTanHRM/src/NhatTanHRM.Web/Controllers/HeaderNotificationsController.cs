using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using System.Security.Claims;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers
{
    [Authorize]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public sealed class HeaderNotificationsController(BrowserPushStore store, BrowserPushSender sender,
        ApplicationDbContext context) : Controller
    {
        [HttpGet]
        public IActionResult PublicKey() => Content(sender.GetPublicKey());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Subscription([FromForm] string endpoint, [FromForm] bool? enabled,
            CancellationToken cancellationToken, [FromForm] string? p256dh = null, [FromForm] string? auth = null)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId is null)
                return Forbid();
            if (!BrowserPushSender.IsSupportedEndpoint(endpoint))
                return BadRequest("Trình duyệt này chưa được hỗ trợ thông báo đẩy.");

            if ((p256dh != null || auth != null) && !BrowserPushEncryption.ValidKeys(p256dh,auth))
                return BadRequest("Khóa đăng ký thông báo không hợp lệ.");
            if (enabled == true || enabled == null && store.IsSubscribed(endpoint,userId) && p256dh != null)
            {
                var latest = await context.Notifications.Where(n => n.UserId == userId)
                    .MaxAsync(n => (long?)n.Id, cancellationToken) ?? 0;
                store.Subscribe(endpoint, userId, latest, p256dh, auth);
            }
            else if (enabled == false)
                store.Unsubscribe(endpoint, userId);

            return Json(store.IsSubscribed(endpoint, userId));
        }
    }
}
