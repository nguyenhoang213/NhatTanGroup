using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController(NotificationInbox inbox, NhatTanHRM.Data.ApplicationDbContext? db = null) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] NotificationFilter filter, CancellationToken cancellationToken)
    {
        const int pageSize = 20;
        var query = (await inbox.ForUserAsync(User, cancellationToken)).AsNoTracking();
        var counts = await query.Where(n => n.ReadAtUtc == null).GroupBy(n => n.Category)
            .Select(group => new { Category = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Category, group => group.Count, cancellationToken);
        if (filter.Category is { } category && Enum.IsDefined(category))
            query = query.Where(n => n.Category == category);
        if (filter.Unread is { } unread)
            query = query.Where(n => (n.ReadAtUtc == null) == unread);
        if (!string.IsNullOrWhiteSpace(filter.Keyword))
        {
            var keyword = filter.Keyword.Trim();
            query = query.Where(n => n.Title.Contains(keyword) || n.Message.Contains(keyword));
        }
        if (filter.From > filter.To)
            ModelState.AddModelError(string.Empty, "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");
        if (filter.From is { } from)
        {
            var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
            query = query.Where(n => n.SentAtUtc >= start);
        }
        if (filter.To is { } to && to != DateOnly.MaxValue)
        {
            var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
            query = query.Where(n => n.SentAtUtc < end);
        }
        var total = await query.CountAsync(cancellationToken);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        filter.PageNumber = Math.Clamp(filter.PageNumber, 1, pages);
        var items = await query.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.SentAtUtc)
            .ThenByDescending(n => n.Id).Skip((filter.PageNumber - 1) * pageSize).Take(pageSize)
            .ToListAsync(cancellationToken);
        return View(new NotificationCenter(filter, items, counts, pages, total));
    }

    [HttpGet]
    public async Task<IActionResult> Header(bool unread, CancellationToken cancellationToken)
    {
        try { return PartialView("_HeaderList", await inbox.GetHeaderAsync(User, unread, cancellationToken)); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return new EmptyResult(); }
    }

    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken)
    {
        try { return Json(await inbox.CountUnreadAsync(User, cancellationToken)); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return new EmptyResult(); }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAll(bool header, string? returnUrl, CancellationToken cancellationToken)
    {
        await inbox.MarkAllReadAsync(User, cancellationToken);
        return header ? NoContent() : Back(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(long id, string operation, string? returnUrl, CancellationToken cancellationToken)
    {
        var owned = (await inbox.ForUserAsync(User, cancellationToken)).Where(n => n.Id == id);
        var now = DateTime.UtcNow;
        int updates;
        switch (operation)
        {
            case "read":
                updates = await owned.ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAtUtc, n => n.ReadAtUtc ?? now), cancellationToken);
                break;
            case "unread":
                updates = await owned.ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAtUtc, (DateTime?)null), cancellationToken);
                break;
            case "pin":
            case "unpin":
                updates = await owned.ExecuteUpdateAsync(setters => setters.SetProperty(n => n.IsPinned, operation == "pin"), cancellationToken);
                break;
            case "delete":
                updates = await owned.ExecuteUpdateAsync(setters => setters.SetProperty(n => n.DeletedAtUtc, now), cancellationToken);
                break;
            default:
                return BadRequest();
        }

        return updates == 0 ? NotFound() : Back(returnUrl);
    }

    private IActionResult Back(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction(nameof(Index));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Open(long id, CancellationToken cancellationToken)
    {
        var owned = (await inbox.ForUserAsync(User, cancellationToken)).Where(n => n.Id == id);
        var notification = await owned.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (notification is null)
            return NotFound();

        await owned.Where(n => n.ReadAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(n => n.ReadAtUtc, DateTime.UtcNow), cancellationToken);

        if (notification.Target == NotificationTarget.ScheduleReview)
        {
            if (db == null) return NotFound();
            var branch = await db.ScheduleReviews.Where(r => r.Id == notification.ReferenceId).Select(r => (int?)r.BranchId).SingleOrDefaultAsync(cancellationToken);
            return branch == null ? NotFound() : RedirectToAction("Index", "WorkSchedule", new { branchId = branch.Value });
        }
        if (notification.Target == NotificationTarget.News) return RedirectToAction("Details", "News", new { id = notification.ReferenceId });
        if (notification.Target == NotificationTarget.PayrollBatch)
        {
            if (db is null) return NotFound();
            var batch = await db.PayrollBatches.AsNoTracking().Where(b => b.Id == notification.ReferenceId).Select(b => new { b.BranchId,b.Month }).SingleOrDefaultAsync(cancellationToken);
            return batch is null ? NotFound() : RedirectToAction("Index","Payroll",new { branchId = batch.BranchId,year = batch.Month.Year,month = batch.Month.Month });
        }
        if (notification.Target == NotificationTarget.AttendanceClosing)
        {
            if (db is null) return NotFound();
            var period = await db.AttendanceClosingPeriods.AsNoTracking().Where(p => p.Id == notification.ReferenceId)
                .Select(p => new { p.BranchId, p.Month }).SingleOrDefaultAsync(cancellationToken);
            return period is null ? NotFound() : RedirectToAction("Index", "AttendanceClosing", new { branchId = period.BranchId, year = period.Month.Year, month = period.Month.Month });
        }
        return notification.Target switch
        {
            NotificationTarget.ProfileReview => RedirectToAction("Details", "EmployeeChangeRequests", new { id = notification.ReferenceId }),
            NotificationTarget.PersonalProfileRequest => RedirectToAction("RequestDetails", "MyProfile", new { id = notification.ReferenceId }),
            NotificationTarget.ExpiringContracts => RedirectToAction("Index", "EmployeeContract", new { expiring = true }),
            NotificationTarget.PersonalContract => RedirectToAction("MineDetails", "EmployeeContract", new { id = notification.ReferenceId }),
            NotificationTarget.PersonalSchedule => RedirectToAction("Index", "MySchedule"),
            NotificationTarget.WorkRequest => RedirectToAction("Details", "WorkRequests", new { id = notification.ReferenceId }),
            NotificationTarget.AttendanceExplanation => RedirectToAction("Details", "AttendanceExplanation", new { id = notification.ReferenceId }),
            NotificationTarget.WorkTask => RedirectToAction("Details", "MyWork", new { id = notification.ReferenceId }),
            NotificationTarget.PersonalPayslip => RedirectToAction("Detail","MyPayslips",new{id=notification.ReferenceId}),
            _ => RedirectToAction("Index")
        };
    }
}
