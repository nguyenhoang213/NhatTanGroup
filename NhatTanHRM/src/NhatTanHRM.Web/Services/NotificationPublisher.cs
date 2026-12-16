using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public sealed class NotificationPublisher(IServiceScopeFactory scopeFactory, ILogger<NotificationPublisher> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));
        do
        {
            try
            {
                await PublishAsync(stoppingToken);
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(error, "Không thể đồng bộ thông báo nghiệp vụ.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task PublishAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var now = DateTime.UtcNow;
        var today = DateTime.Today;
        var recentRequests = today.AddDays(-30);
        var recentContracts = now.AddDays(-30);
        var recipients = await context.Users.AsNoTracking().Where(u => u.isActive &&
            (u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow)).Select(u => new { u.Id, u.EmployeeID }).ToArrayAsync(cancellationToken);
        var expiring = context.EmployeeContracts.ExpiringWithinWarningPeriod(today);
        foreach (var recipient in recipients)
        {
            var state = await new EfAuthorizationStoreV2(context).LoadAsync(recipient.Id, cancellationToken);
            if (state is null) continue;
            var engine = new AuthorizationEngineV2(new RuntimeSnapshotStoreV2(state));
            if (!(await engine.CheckAsync(recipient.Id, "PersonalNotifications.View", cancellationToken)).Allowed) continue;
            var profileAccess = await engine.CheckAsync(recipient.Id, "ProfileChanges.View", cancellationToken);
            var contractAccess = await engine.CheckAsync(recipient.Id, "Contracts.View", cancellationToken);
            var expiringCount = contractAccess.Allowed && contractAccess.Scope is { } contractScope
                ? await expiring.Where(contractScope.Predicate<EmployeeContract>(c => c.EmployeeID, c => c.Employee!.BranchID, c => c.Employee!.DepartmentID)).CountAsync(cancellationToken) : 0;
            var previous = context.Notifications.Where(n => n.UserId == recipient.Id);
            var pending = context.EmployeeChangeRequests.AsNoTracking();
            var scopedPending = profileAccess.Allowed && profileAccess.Scope is { } profileScope
                ? pending.Where(profileScope.Predicate<EmployeeChangeRequest>(r => r.EmployeeID, r => r.Employee!.BranchID, r => r.Employee!.DepartmentID)) : pending.Where(r => false);
            if (profileAccess.Allowed && ((await engine.CheckAsync(recipient.Id, "ProfileChanges.Approve", cancellationToken)).Allowed ||
                (await engine.CheckAsync(recipient.Id, "ProfileChanges.Reject", cancellationToken)).Allowed))
                scopedPending = scopedPending.Union(pending.Where(r => context.ApprovalInstances.Any(i => i.EmployeeChangeRequestId == r.RequestID &&
                    i.RequestTypeCode == ApprovalRequestTypes.ProfileChange && i.Steps.Any(s => s.Approvers.Any(a => a.UserId == recipient.Id)))));
            pending = scopedPending;
            if (profileAccess.Allowed || contractAccess.Allowed)
            {
                var requests = await pending.Where(r => (r.Status == "Pending" || r.RequestDate >= recentRequests) &&
                        !previous.Any(n => n.EventKey == "profile:review:" + r.RequestID))
                    .OrderByDescending(r => r.RequestDate).ThenByDescending(r => r.RequestID).Take(100)
                    .Select(r => new { r.RequestID, r.RequestDate, r.Status,
                        Name = r.Employee.LastName + " " + r.Employee.FirstName })
                    .ToListAsync(cancellationToken);
                context.Notifications.AddRange(requests.Select(r => New(recipient.Id, NotificationCategory.Profile,
                    NotificationTarget.ProfileReview, $"profile:review:{r.RequestID}", r.RequestID,
                    "Yêu cầu cập nhật hồ sơ", $"{r.Name} đã gửi yêu cầu #{r.RequestID}.",
                    r.RequestDate.ToUniversalTime(), r.Status == "Pending")));

                if (expiringCount > 0)
                {
                    var week = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
                    var key = $"contract:summary:{week:yyyyMMdd}";
                    var summary = await previous.SingleOrDefaultAsync(n => n.EventKey == key, cancellationToken);
                    var message = $"Có {expiringCount} hợp đồng còn tối đa {ContractExpiry.WarningDays} ngày hiệu lực.";
                    if (summary is null)
                        context.Notifications.Add(New(recipient.Id, NotificationCategory.Contract,
                            NotificationTarget.ExpiringContracts, key, null, "Hợp đồng sắp hết hạn", message, now, true));
                    else if (summary.DeletedAtUtc is null)
                        summary.Message = message;
                }
            }

            if (recipient.EmployeeID is int employeeId)
            {
                var mayReadChanges = (await engine.CheckAsync(recipient.Id, "PersonalProfileChanges.View", cancellationToken)).Allowed;
                var mayReadContracts = (await engine.CheckAsync(recipient.Id, "PersonalContracts.View", cancellationToken)).Allowed;
                var results = await context.EmployeeChangeRequests.AsNoTracking().Where(r => mayReadChanges && r.EmployeeID == employeeId &&
                        r.ReviewDate >= recentRequests && (r.Status == "Approved" || r.Status == "Rejected") &&
                        !previous.Any(n => n.EventKey == "profile:result:" + r.RequestID))
                    .OrderByDescending(r => r.ReviewDate).ThenByDescending(r => r.RequestID).Take(100)
                    .Select(r => new { r.RequestID, r.ReviewDate, r.Status }).ToListAsync(cancellationToken);
                context.Notifications.AddRange(results.Select(r => New(recipient.Id, NotificationCategory.Profile,
                    NotificationTarget.PersonalProfileRequest, $"profile:result:{r.RequestID}", r.RequestID,
                    "Kết quả cập nhật hồ sơ", $"Yêu cầu #{r.RequestID} đã được {(r.Status == "Approved" ? "duyệt" : "từ chối")}.",
                    r.ReviewDate.GetValueOrDefault().ToUniversalTime(), true)));

                var contracts = await context.EmployeeContracts.Where(c => mayReadContracts && c.EmployeeID == employeeId &&
                        c.Status != ContractStatus.Draft && (c.UpdatedAt ?? c.CreatedAt) >= recentContracts &&
                        !previous.Any(n => n.EventKey == "contract:status:" + c.ContractID + ":" + (int)c.Status))
                    .OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt).ThenByDescending(c => c.ContractID)
                    .Take(100).Select(c => new { c.ContractID, c.ContractCode, c.Status, SentAt = c.UpdatedAt ?? c.CreatedAt })
                    .ToListAsync(cancellationToken);
                context.Notifications.AddRange(contracts.Select(c => New(recipient.Id, NotificationCategory.Contract,
                    NotificationTarget.PersonalContract, $"contract:status:{c.ContractID}:{(int)c.Status}", c.ContractID,
                    "Cập nhật hợp đồng của bạn", $"Hợp đồng {c.ContractCode} · {c.Status.GetLabel()}.", c.SentAt,
                    c.Status is ContractStatus.Active or ContractStatus.Terminated or ContractStatus.Cancelled)));

                var personalExpirations = await expiring.Where(c => mayReadContracts && c.EmployeeID == employeeId)
                    .Select(c => new
                    {
                        c.ContractID, c.ContractCode, End = c.EndDate!.Value,
                        DayKey = c.EndDate.Value.Year * 10000 + c.EndDate.Value.Month * 100 + c.EndDate.Value.Day
                    })
                    .Where(c => !previous.Any(n => n.EventKey == "contract:expiry:" + c.ContractID + ":" + c.DayKey))
                    .OrderBy(c => c.End).ThenBy(c => c.ContractID).Take(100).ToListAsync(cancellationToken);
                context.Notifications.AddRange(personalExpirations.Select(c => New(recipient.Id, NotificationCategory.Contract,
                    NotificationTarget.PersonalContract, $"contract:expiry:{c.ContractID}:{c.DayKey}", c.ContractID,
                    "Hợp đồng của bạn sắp hết hạn", $"Hợp đồng {c.ContractCode} hết hạn ngày {c.End:dd/MM/yyyy}.", now, true)));
            }

            try
            {
                await context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
            {
                logger.LogDebug("Thông báo đã được tác vụ khác tạo. Sẽ đồng bộ lại ở lượt tiếp theo.");
            }
            finally
            {
                context.ChangeTracker.Clear();
            }
        }
    }

    private static Notification New(string userId, NotificationCategory category, NotificationTarget target,
        string eventKey, int? referenceId, string title, string message, DateTime sentAtUtc, bool pushEligible) => new()
    {
        UserId = userId, Category = category, Target = target, EventKey = eventKey, ReferenceId = referenceId,
        Title = title, Message = message, SentAtUtc = sentAtUtc, PushEligible = pushEligible
    };
}
