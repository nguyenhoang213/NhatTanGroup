using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed class BrowserPushWorker(IServiceScopeFactory scopeFactory, BrowserPushStore store,
    BrowserPushSender sender, ILogger<BrowserPushWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await SendUpdates(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Không thể cập nhật hàng đợi thông báo trình duyệt.");
            }
        }
    }

    private async Task SendUpdates(CancellationToken cancellationToken)
    {
        var subscriptions = store.GetSubscriptions();
        if (subscriptions.Count == 0)
            return;

        await using var scope = scopeFactory.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var requestAccess = scope.ServiceProvider.GetRequiredService<WorkRequestNotificationAccess>();
        var permissions = scope.ServiceProvider.GetRequiredService<PermissionService>();
        var expiring = context.EmployeeContracts.ExpiringWithinWarningPeriod(DateTime.Today);
        foreach (var group in subscriptions.GroupBy(subscription => subscription.UserId))
        {
            var user = await users.FindByIdAsync(group.Key);
            if (user?.isActive != true)
            {
                foreach (var subscription in group)
                    store.Remove(subscription);
                continue;
            }

            var inbox = scope.ServiceProvider.GetRequiredService<NotificationInbox>();
            var principal = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                [new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, user.Id)], "InternalNotificationWorker"));
            var visible = await inbox.ForUserAsync(principal, cancellationToken);
            if (!await permissions.AllowsAsync(user.Id, "PersonalNotifications.Subscribe", ct: cancellationToken))
                visible = visible.Where(n => false);
            visible=WorkTaskNotices.Filter(context,visible,true);
            var latest = await context.Notifications.Where(n => n.UserId == user.Id)
                .MaxAsync(n => (long?)n.Id, cancellationToken) ?? 0;

            foreach (var subscription in group)
            {
                if (subscription.LastNotificationId is null)
                {
                    // Đăng ký cũ bắt đầu từ hộp thư hiện tại để tránh gửi lại cảnh báo đã phát.
                    store.TrySetCursor(subscription, latest);
                    continue;
                }

                var cursor = subscription.LastNotificationId.Value;
                if (cursor >= latest)
                    continue;

                var pending = await visible.Where(n => n.Id > cursor && n.Id <= latest && n.PushEligible)
                    .OrderBy(n => n.Id).ToListAsync(cancellationToken);
                Notification? summary = null;
                var summaryCount = 0;
                foreach (var notification in pending)
                {
                    if (notification.Target == NotificationTarget.ProfileReview &&
                        !await context.EmployeeChangeRequests.AnyAsync(r => r.RequestID == notification.ReferenceId &&
                            r.Status == "Pending", cancellationToken)) continue;
                    if (notification.Target == NotificationTarget.ExpiringContracts &&
                        !await expiring.AnyAsync(cancellationToken)) continue;
                    if (notification.Target == NotificationTarget.WorkRequest)
                    {
                        var request = await context.WorkRequests.AsNoTracking().Where(row => row.Id == notification.ReferenceId)
                            .Select(row => new { row.Kind, row.Status, row.EmployeeId, row.BranchId,
                                DepartmentId = row.Employee.DepartmentID }).SingleOrDefaultAsync(cancellationToken);
                        if (request is null) continue;
                        var target = new PermissionResource(request.EmployeeId, request.BranchId, request.DepartmentId);
                        if (notification.EventKey.EndsWith(":submit", StringComparison.Ordinal))
                        {
                            if (request.Status != WorkRequestStatus.Pending ||
                                !await requestAccess.CanPushReviewAsync(user.Id, user.EmployeeID, request.Kind, target, cancellationToken))
                                continue;
                        }
                        else if (!await requestAccess.CanPushResultAsync(user.Id, target, cancellationToken)) continue;
                    }
                    if (notification.Category == NotificationCategory.Attendance) continue;
                    summary = notification;
                    summaryCount++;
                }

                if (summary == null)
                {
                    store.TrySetCursor(subscription, latest);
                    continue;
                }

                if (await SendUpdate(subscription, BrowserPushContent.From(summary,summaryCount), cancellationToken))
                    store.TrySetCursor(subscription, latest);
            }
        }
    }

    private async Task<bool> SendUpdate(BrowserPushSubscription subscription, BrowserPushContent content, CancellationToken cancellationToken)
    {
        // Ownership may have changed since this minute's subscription snapshot was loaded.
        if (!store.IsCurrent(subscription)) return false;
        if (!BrowserPushSender.IsSupportedEndpoint(subscription.Endpoint))
        {
            store.Remove(subscription);
            return false;
        }

        try
        {
            var status = await sender.SendAsync(subscription, content, cancellationToken);
            if (status is HttpStatusCode.Gone or HttpStatusCode.NotFound)
            {
                store.Remove(subscription);
                return false;
            }
            if ((int)status is < 200 or >= 300)
            {
                logger.LogWarning("Dịch vụ Web Push trả về HTTP {StatusCode}.", (int)status);
                return false;
            }
            return true;
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested &&
            exception is HttpRequestException or OperationCanceledException)
        {
            // Dịch vụ có thể đã nhận yêu cầu trước khi kết nối bị ngắt.
            logger.LogWarning(exception, "Không xác nhận được kết quả gửi Web Push.");
            return false;
        }
    }
}
