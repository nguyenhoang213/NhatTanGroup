using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ApprovalInboxController(ApplicationDbContext db,
    PermissionService permissions, ApprovalWorkflowService workflow) : Controller
{
    [HttpGet]
    public async Task<IActionResult> SearchReplacement(long instanceId, string? term, CancellationToken ct)
    {

        if (instanceId <= 0 || term?.Length > 80) return BadRequest();
        var instance = await db.ApprovalInstances.AsNoTracking().Where(row => row.Id == instanceId)
            .Select(row => new { row.BranchId, row.DepartmentId, row.RequestTypeCode, row.RequesterEmployeeId })
            .SingleOrDefaultAsync(ct);
        if (instance is null) return NotFound();
        if (instance.RequestTypeCode is ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule) return BadRequest("Bảng công giữ snapshot người duyệt; thu hồi để gửi phiên bản mới.");
        if (!await permissions.AllowsAsync("ApprovalWorkflows.Reassign",
            new PermissionResource(BranchId: instance.BranchId, DepartmentId: instance.DepartmentId), ct)) return Forbid();
        var existingApprovers = await db.Set<ApprovalInstanceApprover>().AsNoTracking()
            .Where(row => row.InstanceStep.InstanceId == instanceId).Select(row => row.EmployeeId).ToArrayAsync(ct);
        term = term?.Trim();
        var candidates = await db.Users.AsNoTracking().Where(row => row.isActive && row.EmployeeID.HasValue &&
                row.EmployeeID != instance.RequesterEmployeeId && !existingApprovers.Contains(row.EmployeeID.Value) && row.Employee != null && row.Employee.isActive &&
                (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow) &&
                (term == null || row.Employee.EmployeeCode.Contains(term) ||
                    (row.Employee.LastName + " " + row.Employee.FirstName).Contains(term)))
            .OrderBy(row => row.Employee!.LastName).ThenBy(row => row.Employee!.FirstName).Take(30)
            .Select(row => new { row.Id, row.EmployeeID, Name = row.Employee!.LastName + " " + row.Employee.FirstName,
                Code = row.Employee.EmployeeCode, Branch = row.Employee.Branch!.BranchName }).ToListAsync(ct);
        var definition = ApprovalRequestTypes.Find(instance.RequestTypeCode)!;
        var eligible = new List<object>();
        foreach (var candidate in candidates)
            if (await workflow.CanReviewAsync(candidate.Id, definition, ct))
                eligible.Add(new { id = candidate.EmployeeID, candidate.Name, candidate.Code, candidate.Branch });
        return Json(eligible);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reassign(long instanceId, int oldEmployeeId, int newEmployeeId,
        string reason, CancellationToken ct)
    {

        if (instanceId <= 0 || oldEmployeeId <= 0 || newEmployeeId <= 0 ||
            string.IsNullOrWhiteSpace(reason) || reason.Length > 300) return BadRequest();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (actor is null) return Forbid();
        var target = await db.ApprovalInstances.AsNoTracking().Where(row => row.Id == instanceId)
            .Select(row => new { row.WorkRequestId, row.EmployeeChangeRequestId, row.RequestTypeCode }).SingleOrDefaultAsync(ct);
        if (target is null) return NotFound();
        if (target.RequestTypeCode is ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule) return BadRequest("B?ng l??ng gi? snapshot; thu h?i v? g?i l?i ?? thay ng??i duy?t.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try { await workflow.LockRequestAsync(target.WorkRequestId, target.EmployeeChangeRequestId, ct); }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number is 1205 or 51030)
        { return Conflict("Đơn đang được xử lý. Tải lại và thử lại."); }
        var instance = await db.ApprovalInstances.Include(row => row.Steps).ThenInclude(row => row.Approvers)
            .SingleOrDefaultAsync(row => row.Id == instanceId, ct);
        if (instance is null) return NotFound();
        if (!await permissions.AllowsAsync("ApprovalWorkflows.Reassign",
                new PermissionResource(BranchId: instance.BranchId, DepartmentId: instance.DepartmentId), ct)) return Forbid();
        try
        {
            var oldUserId = instance.Steps.Single(row => row.StepOrder == instance.CurrentStep)
                .Approvers.Single(row => row.EmployeeId == oldEmployeeId).UserId;
            await workflow.ReassignAsync(instance, oldEmployeeId, newEmployeeId, actor, reason, ct);
            var newUserId = instance.Steps.Single(row => row.StepOrder == instance.CurrentStep)
                .Approvers.Single(row => row.EmployeeId == newEmployeeId).UserId;
            var notificationTarget = instance.RequestTypeCode switch
            {
                ApprovalRequestTypes.ProfileChange => NotificationTarget.ProfileReview,
                ApprovalRequestTypes.AttendanceExplanation => NotificationTarget.AttendanceExplanation,
                _ => NotificationTarget.WorkRequest
            };
            var referenceId = instance.WorkRequestId ?? instance.EmployeeChangeRequestId;
            var prefix = instance.RequestTypeCode switch
            {
                ApprovalRequestTypes.ProfileChange => "profile-change",
                ApprovalRequestTypes.AttendanceExplanation => "attendance-explanation",
                _ => "work-request"
            };
            var eventKey = $"{prefix}:{referenceId}:step:{instance.CurrentStep}";
            await db.Notifications.Where(row => row.Target == notificationTarget && row.ReferenceId == referenceId &&
                    row.UserId == oldUserId && row.EventKey == eventKey)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(row => row.ReadAtUtc, row => row.ReadAtUtc ?? DateTime.UtcNow)
                    .SetProperty(row => row.PushEligible, false), ct);
            var existing = await db.Notifications.SingleOrDefaultAsync(row => row.Target == notificationTarget &&
                row.ReferenceId == referenceId && row.UserId == newUserId && row.EventKey == eventKey, ct);
            if (existing is null) db.Notifications.Add(new Notification
            {
                UserId = newUserId, Category = NotificationCategory.System,
                Target = notificationTarget, ReferenceId = referenceId, EventKey = eventKey,
                Title = $"Đơn chờ duyệt cấp {instance.CurrentStep}",
                Message = $"Bạn được phân công xử lý đơn #{referenceId}.", SentAtUtc = DateTime.UtcNow
            });
            else
            {
                existing.ReadAtUtc = null;
                existing.DeletedAtUtc = null;
                existing.PushEligible = true;
                existing.SentAtUtc = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            TempData["Success"] = "Đã chuyển người duyệt.";
        }
        catch (RequestRuleException error) { TempData["Error"] = error.Message; }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "Đơn vừa được người khác xử lý. Tải lại và thử lại."; }
        catch (Microsoft.Data.SqlClient.SqlException error) when (error.Number is 1205 or 51030)
        { TempData["Error"] = "Đơn đang được xử lý. Tải lại và thử lại."; }
        catch (InvalidOperationException) { TempData["Error"] = "Người duyệt cũ không thuộc cấp đang chờ."; }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Index(string queue = "waiting", string? keyword = null, string? requestType = null,
        int? branchId = null, DateOnly? from = null, DateOnly? to = null, int page = 1, CancellationToken ct = default)
    {
        if (queue is not ("waiting" or "processed" or "approved" or "rejected")) return BadRequest();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null || !await db.Users.AsNoTracking().AnyAsync(row =>
                row.Id == userId && row.isActive &&
                (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow), ct))
            return Forbid();
        var grantedTypes = new List<string>();
        foreach (var type in ApprovalRequestTypes.All)
            if (await permissions.GetScopeAsync(userId, type.ApprovePermission, ct) is not null ||
                await permissions.GetScopeAsync(userId, type.RejectPermission, ct) is not null)
                grantedTypes.Add(type.Code);
        var query = db.ApprovalInstances.AsNoTracking().Where(instance =>
            grantedTypes.Contains(instance.RequestTypeCode));
        var closingView = await permissions.GetScopeAsync(userId, "AttendanceClosing.View", ct);
        var closingApprove = await permissions.GetScopeAsync(userId, "AttendanceClosing.Approve", ct);
        var allBranchIds = await db.Branches.AsNoTracking().Select(b => b.BranchId).ToArrayAsync(ct);
        var closingBranches = allBranchIds.Where(b => closingView?.Allows(closingView.EmployeeId, b, null) == true &&
            closingApprove?.Allows(closingApprove.EmployeeId, b, null) == true).ToArray();
        query = query.Where(i => i.RequestTypeCode != ApprovalRequestTypes.AttendanceClosing || closingBranches.Contains(i.BranchId));
        var payrollView = await permissions.GetScopeAsync(userId,"Payroll.View",ct);
        var payrollApprove = await permissions.GetScopeAsync(userId,"Payroll.Approve",ct);
        var payrollBranches = allBranchIds.Where(b => payrollView?.Allows(null,b,null) == true && payrollApprove?.Allows(null,b,null) == true).ToArray();
        query = query.Where(i => i.RequestTypeCode != ApprovalRequestTypes.Payroll || payrollBranches.Contains(i.BranchId));
        var scheduleView = await permissions.GetScopeAsync(userId, "Schedules.View", ct);
        var scheduleApprove = await permissions.GetScopeAsync(userId, "Schedules.Approve", ct);
        var scheduleBranches = allBranchIds.Where(b => scheduleView?.Allows(null,b,null) == true && scheduleApprove?.Allows(null,b,null) == true).ToArray();
        query = query.Where(i => i.RequestTypeCode != ApprovalRequestTypes.WorkSchedule || scheduleBranches.Contains(i.BranchId));
        query = queue == "waiting"
            ? query.Where(instance => instance.Status == ApprovalInstanceStatus.Pending &&
                instance.RequesterEmployeeId != db.Users.Where(user => user.Id == userId)
                    .Select(user => user.EmployeeID).FirstOrDefault() &&
                instance.Steps.Any(step => step.StepOrder == instance.CurrentStep &&
                    step.Status == ApprovalStepStatus.Pending &&
                    step.Approvers.Any(person => person.UserId == userId)))
            : query.Where(instance => instance.ActionLogs.Any(log => log.ActorUserId == userId));
        if (queue == "approved") query = query.Where(instance => instance.Status == ApprovalInstanceStatus.Approved);
        if (queue == "rejected") query = query.Where(instance => instance.Status == ApprovalInstanceStatus.Rejected);
        keyword = keyword?.Trim();
        if (!ModelState.IsValid || keyword?.Length > 100 ||
            (requestType != null && ApprovalRequestTypes.Find(requestType) == null) ||
            branchId <= 0 || (from.HasValue && to.HasValue && from > to)) return BadRequest();
        ViewBag.Branches = await query.Select(i => new { Id = i.BranchId, Name = db.Branches.Where(b => b.BranchId == i.BranchId).Select(b => b.BranchName).First(),
                Order = db.Branches.Where(b => b.BranchId == i.BranchId).Select(b => b.SortOrder).First() })
            .Distinct().OrderBy(b => b.Order <= 0 ? int.MaxValue : b.Order).ThenBy(b => b.Id).ToListAsync(ct);
        if (!string.IsNullOrEmpty(keyword)) query = query.Where(i => i.WorkRequestId.HasValue
            ? (i.WorkRequest!.Employee.LastName + " " + i.WorkRequest.Employee.FirstName).Contains(keyword) || i.WorkRequest.Employee.EmployeeCode.Contains(keyword)
            : (i.AttendanceClosingVersionId.HasValue || i.PayrollBatchVersionId.HasValue || i.ScheduleReviewId.HasValue) ? (i.Requester.LastName + " " + i.Requester.FirstName).Contains(keyword) || i.Requester.EmployeeCode.Contains(keyword)
            : (i.EmployeeChangeRequest!.Employee.LastName + " " + i.EmployeeChangeRequest.Employee.FirstName).Contains(keyword) || i.EmployeeChangeRequest.Employee.EmployeeCode.Contains(keyword));
        if (requestType != null) query = query.Where(i => i.RequestTypeCode == requestType);
        if (branchId.HasValue) query = query.Where(i => i.BranchId == branchId);
        if (from.HasValue)
        {
            var start = new DateTimeOffset(from.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));
            query = query.Where(i => i.CreatedAt >= start);
        }
        if (to.HasValue)
        {
            var end = new DateTimeOffset(to.Value.ToDateTime(TimeOnly.MaxValue), TimeSpan.FromHours(7));
            query = query.Where(i => i.CreatedAt <= end);
        }
        const int pageSize = 25;
        var total = await query.CountAsync(ct);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        ViewBag.Page = page; ViewBag.Pages = pages; ViewBag.Total = total;
        ViewBag.Keyword = keyword; ViewBag.RequestType = requestType; ViewBag.BranchId = branchId;
        ViewBag.From = from?.ToString("yyyy-MM-dd"); ViewBag.To = to?.ToString("yyyy-MM-dd");
        var rows = await query.OrderByDescending(instance => instance.CreatedAt).ThenByDescending(instance => instance.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(instance => new ApprovalInboxRow(instance.Id, instance.BranchId, instance.DepartmentId, instance.RequestTypeCode,
                instance.WorkRequestId, instance.EmployeeChangeRequestId,
                instance.WorkRequestId.HasValue
                    ? instance.WorkRequest!.Employee.LastName + " " + instance.WorkRequest.Employee.FirstName
                    : (instance.AttendanceClosingVersionId.HasValue || instance.PayrollBatchVersionId.HasValue || instance.ScheduleReviewId.HasValue) ? instance.Requester.LastName + " " + instance.Requester.FirstName
                    : instance.EmployeeChangeRequest!.Employee.LastName + " " + instance.EmployeeChangeRequest.Employee.FirstName,
                instance.CurrentStep, instance.Status, instance.CreatedAt)
                { ClosingMonth = instance.AttendanceClosingVersion == null ? null : instance.AttendanceClosingVersion.Period.Month, PayrollMonth = instance.PayrollBatchVersion == null ? null : instance.PayrollBatchVersion.Batch.Month })
            .ToListAsync(ct);
        var managedInstances = new HashSet<long>();
        foreach (var row in rows)
            if (row.TypeCode is not (ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule) && await permissions.AllowsAsync("ApprovalWorkflows.Reassign",
                new PermissionResource(BranchId: row.BranchId, DepartmentId: row.DepartmentId), ct)) managedInstances.Add(row.Id);
        ViewBag.ManagedInstances = managedInstances;
        var ids = managedInstances.ToArray();
        ViewBag.CurrentApprovers = await db.Set<ApprovalInstanceApprover>().AsNoTracking()
            .Where(row => ids.Contains(row.InstanceStep.InstanceId) &&
                row.InstanceStep.StepOrder == row.InstanceStep.Instance.CurrentStep &&
                row.InstanceStep.Instance.Status == ApprovalInstanceStatus.Pending)
            .Select(row => new ApprovalInboxApprover(row.InstanceStep.InstanceId, row.EmployeeId,
                row.Employee.LastName + " " + row.Employee.FirstName))
            .ToListAsync(ct);
        ViewData["Title"] = queue switch { "waiting" => "Chờ tôi duyệt", "approved" => "Đã duyệt", "rejected" => "Đã từ chối", _ => "Tôi đã xử lý" };
        ViewBag.Queue = queue;
        return View(rows);
    }
}

public sealed record ApprovalInboxRow(long Id, int BranchId, int? DepartmentId, string TypeCode, int? WorkRequestId,
    int? EmployeeChangeRequestId, string RequesterName, byte CurrentStep,
    ApprovalInstanceStatus Status, DateTimeOffset CreatedAt)
{
    public DateOnly? ClosingMonth { get; init; }
    public DateOnly? PayrollMonth { get; init; }
}
public sealed record ApprovalInboxApprover(long InstanceId, int EmployeeId, string Name);
