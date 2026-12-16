using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]

public sealed partial class WorkRequestsController(ApplicationDbContext db, IConfiguration configuration,
    PermissionService permissions, WorkRequestNotificationAccess notificationAccess,
    WorkRequestFinalApprovalService finalApproval,
    ApprovalWorkflowService workflow,
    ILogger<WorkRequestsController> logger) : Controller
{
    private const int EvidenceLimit = 2 * 1024 * 1024;
    private const int PageSize = 30;

    private static bool IsSupportedKind(WorkRequestKind kind)
    {
        return kind is WorkRequestKind.Leave
            or WorkRequestKind.Overtime;
    }

    [HttpGet]
    public async Task<IActionResult> Index(WorkRequestKind kind = WorkRequestKind.Leave, bool review = false, int page = 1,
        int? branchId = null, string? keyword = null, WorkRequestStatus? status = null,
        string? queue = null, CancellationToken ct = default)
    {
        keyword = keyword?.Trim();
        if (!ModelState.IsValid ||
            !IsSupportedKind(kind) ||
            status.HasValue && !Enum.IsDefined(status.Value) ||
            page is < 1 or > 100000 ||
            branchId is <= 0 ||
            keyword?.Length > 100 || queue is not (null or "waiting" or "processed") ||
            queue is not null && !review)
        {
            return BadRequest();
        }
        var scope = await ScopeAsync(ct);
        var definition = ApprovalRequestTypes.Find(kind == WorkRequestKind.Leave
            ? ApprovalRequestTypes.Leave : ApprovalRequestTypes.Overtime)!;
        var hasWorkflowPermission = scope.UserId is not null &&
            (await permissions.GetScopeAsync(scope.UserId, definition.ApprovePermission, ct) is not null ||
             await permissions.GetScopeAsync(scope.UserId, definition.RejectPermission, ct) is not null);
        var assigned = review && hasWorkflowPermission &&
            scope.UserId is not null && await db.ApprovalInstances.AsNoTracking()
            .AnyAsync(instance => instance.RequestTypeCode == (kind == WorkRequestKind.Leave
                    ? ApprovalRequestTypes.Leave : ApprovalRequestTypes.Overtime) &&
                instance.Status == ApprovalInstanceStatus.Pending &&
                instance.Steps.Any(step => step.StepOrder == instance.CurrentStep &&
                    step.Status == ApprovalStepStatus.Pending &&
                    step.Approvers.Any(person => person.UserId == scope.UserId)), ct);
        var processed = review && queue == "processed" && hasWorkflowPermission &&
             scope.UserId is not null &&
            await db.ApprovalActionLogs.AsNoTracking().AnyAsync(log => log.ActorUserId == scope.UserId &&
                log.Instance.RequestTypeCode == definition.Code, ct);
        if (review ? !scope.CanReviewKind(kind) && !assigned && !processed : scope.Employee is null) return Forbid();
        ViewData["CanReviewWorkRequests"] = scope.CanReviewKind(kind) || assigned || processed;
        ViewData["WorkflowQueue"] = queue;
        var scoped = Accessible(scope, includeOwn: !review);
        if (review && scope.UserId is not null)
        {
            var permission = await permissions.GetScopeAsync(scope.UserId,
                kind == WorkRequestKind.Leave ? "Leave.View" : "Overtime.View", ct);
            if (permission is null && !assigned && !processed) return Forbid();
            if (permission is not null && !permission.Company)
            {
                var branchIds = permission.BranchIds.ToArray();
                var departmentIds = permission.DepartmentIds.ToArray();
                scoped = scoped.Where(row => branchIds.Contains(row.BranchId) ||
                    row.Employee.DepartmentID != null && departmentIds.Contains(row.Employee.DepartmentID.Value) &&
                    (permission.V2Scope == null || row.BranchId == permission.OwnBranchId));
            }
        }
        var query = scoped.Where(row => row.Kind == kind);
        if (!review) query = query.Where(row => row.EmployeeId == scope.Employee);
        if (status.HasValue) query = query.Where(row => row.Status == status.Value);
        if (review && branchId is int branch) query = query.Where(row => row.BranchId == branch);
        if (review && !string.IsNullOrEmpty(keyword))
            query = query.Where(row => row.Employee.EmployeeCode.Contains(keyword) ||
                (row.Employee.LastName + " " + row.Employee.FirstName).Contains(keyword));
        if (assigned)
        {
            var assignedRows = db.WorkRequests.Where(row => row.Kind == kind &&
                db.ApprovalInstances.Any(instance => instance.WorkRequestId == row.Id &&
                    instance.Status == ApprovalInstanceStatus.Pending &&
                    instance.Steps.Any(step => step.StepOrder == instance.CurrentStep &&
                        step.Status == ApprovalStepStatus.Pending &&
                        step.Approvers.Any(person => person.UserId == scope.UserId))));
            if (status.HasValue) assignedRows = assignedRows.Where(row => row.Status == status.Value);
            query = query.Union(assignedRows);
        }
        if (queue is not null)
        {
            query = db.WorkRequests.Where(row => row.Kind == kind &&
                (queue == "waiting"
                    ? db.ApprovalInstances.Any(instance => instance.WorkRequestId == row.Id &&
                        instance.Status == ApprovalInstanceStatus.Pending &&
                        instance.Steps.Any(step => step.StepOrder == instance.CurrentStep &&
                            step.Status == ApprovalStepStatus.Pending &&
                            step.Approvers.Any(person => person.UserId == scope.UserId)))
                    : db.ApprovalActionLogs.Any(log => log.Instance.WorkRequestId == row.Id &&
                        log.ActorUserId == scope.UserId)));
            if (status.HasValue) query = query.Where(row => row.Status == status.Value);
        }
        // Bộ lọc nhân viên/chi nhánh chỉ áp dụng cho đơn thuộc phạm vi quản lý.
        // Người duyệt luôn xem được đơn của chính mình trong trang duyệt.
        if (review && queue is null && scope.Employee is int ownEmployee)
        {
            var own = db.WorkRequests.Where(row => row.EmployeeId == ownEmployee && row.Kind == kind);
            if (status.HasValue) own = own.Where(row => row.Status == status.Value);
            query = query.Union(own);
        }
        ViewData["WorkRequestReview"] = review;
        ViewData["WorkRequestKind"] = kind;
        ViewData["WorkRequestStatus"] = status;
        var items = await query.AsNoTracking().OrderByDescending(row => row.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(row => new WorkRequestSummary(row.Id, row.Employee.EmployeeCode, row.Employee.LastName + " " + row.Employee.FirstName, row.Branch.BranchName,
                row.LeaveTypeName ?? "Tăng ca", row.StartsAt, row.EndsAt, row.FullDay, row.Status, row.ApprovedMinutes, row.ActualMinutes,
                row.PayrollMinutes, row.ApprovedEnd))
            .ToListAsync(ct);
        var balances = review || kind != WorkRequestKind.Leave ? [] : await db.LeaveBalances.AsNoTracking()
            .Where(row => row.EmployeeId == scope.Employee).OrderByDescending(row => row.Year).Take(12).ToListAsync(ct);
        var branches = review ? await scoped.Select(row => new { row.BranchId, row.Branch.BranchName, row.Branch.SortOrder }).Distinct()
            .OrderBy(row => row.SortOrder <= 0 ? int.MaxValue : row.SortOrder).ThenBy(row => row.BranchId)
            .ToDictionaryAsync(row => row.BranchId, row => row.BranchName, ct) : [];
        return View(new WorkRequestList(kind, review, page, items, balances)
        { BranchId = review ? branchId : null, Keyword = review ? keyword : null, Branches = branches });
    }

    [HttpGet]
    public async Task<IActionResult> Create(WorkRequestKind kind, CancellationToken ct)
    {
        if (!ModelState.IsValid || !IsSupportedKind(kind))
            return BadRequest();
        var scope = await ScopeAsync(ct);
        if (scope.Employee is null) return Forbid();
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(WorkRequestRules.VietnamOffset).DateTime);
        return await Form(new WorkRequestForm { Kind = kind, BranchId = scope.HomeBranch, From = today, To = today }, ct);
    }

    [HttpPost]
    [RequestSizeLimit(EvidenceLimit + 16384)]
    public async Task<IActionResult> Create(WorkRequestForm form, CancellationToken ct)
    {
        if (!IsSupportedKind(form.Kind))
            return BadRequest();
        var scope = await ScopeAsync(ct);
        if (scope.Employee is not int employee || scope.UserId is null) return Forbid();
        if (!ModelState.IsValid) return await Form(form, ct);
        try
        {
            var (start, end) = WorkRequestRules.Interval(form);
            var evidence = await ReadEvidence(form.Evidence, ct);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var leave = form.Kind == WorkRequestKind.Leave;
            var branch = (leave ? scope.HomeBranch : form.BranchId) ?? 0;
            if (!await db.Branches.AnyAsync(item => item.BranchId == branch && item.isActive, ct))
                throw new RequestRuleException("Chọn chi nhánh đang hoạt động. Đơn nghỉ dùng chi nhánh chính của bạn.");
            var item = new WorkRequest
            {
                Kind = form.Kind,
                EmployeeId = employee,
                BranchId = branch,
                StartsAt = start,
                EndsAt = end,
                Reason = form.Reason.Trim(),
                FullDay = form.IsFullDayLeave,
                EvidencePdf = evidence,
                CreatedAt = DateTimeOffset.UtcNow
            };
            if (leave)
            {
                var type = await db.LeaveTypes.AsNoTracking().SingleOrDefaultAsync(row => row.Id == form.LeaveTypeId && row.IsActive, ct)
                    ?? throw new RequestRuleException("Chọn loại nghỉ đang sử dụng.");
                if (type.RequiresEvidence && evidence is null) throw new RequestRuleException("Loại nghỉ này yêu cầu minh chứng PDF.");
                if (type.DeductAnnualLeave && start.Year != end.AddTicks(-1).Year)
                    throw new RequestRuleException("Tách đơn theo năm để trừ đúng số dư phép.");
                item.LeaveTypeId = type.Id;
                item.LeaveTypeName = type.Name;
                item.PaidLeave = type.IsPaid;
                item.DeductAnnualLeave = type.DeductAnnualLeave;
                item.LeaveUnit = type.Unit;
                var schedules = await WorkRequestRules.Schedules(db, employee, start, end, ct);
                var impact = WorkRequestRules.LeaveImpact(schedules, start, end);
                item.ScheduledLeaveMinutes = impact.Minutes;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(form.WorkContent)) throw new RequestRuleException("Nhập nội dung công việc tăng ca.");
                if (form.Breaks.Count > 0)
                    throw new RequestRuleException("Biểu mẫu nghỉ giữa giờ đã thay đổi. Hãy tải lại trang và nhập một khoảng nghỉ cho đơn tăng ca; dữ liệu chưa được gửi.");
                var pause = OvertimeRules.Break(start, end, BreakStart(form.BreakDate, form.BreakTime), form.BreakMinutes);
                var analysis = await OvertimeRules.Analyze(db, employee, 0, start, end, pause, ct);
                if (analysis.OverlapsShift) throw new RequestRuleException("Khoảng tăng ca trùng giờ của ca đã công bố.");
                item.WorkContent = form.WorkContent.Trim();
                item.RequestedBreakStart = pause?.Start;
                item.RequestedBreakMinutes = form.BreakMinutes;
            }

            if (await db.WorkRequests.AnyAsync(row =>
                row.EmployeeId == employee &&

                (row.Kind == WorkRequestKind.Leave ||
                 row.Kind == WorkRequestKind.Overtime) &&

                (row.Status == WorkRequestStatus.Pending ||
                 row.Status == WorkRequestStatus.Approved) &&

                row.StartsAt < end &&
                start < row.EndsAt, ct))
            {
                throw new RequestRuleException(
                    "Trùng với một đơn nghỉ hoặc tăng ca đang chờ duyệt hoặc đã duyệt.");
            }


            db.WorkRequests.Add(item);
            History(item, scope.UserId, "Đã gửi đơn", "");
            await db.SaveChangesAsync(ct);
            var typeCode = leave ? ApprovalRequestTypes.Leave : ApprovalRequestTypes.Overtime;
            if (configuration.GetValue<bool>($"ApprovalWorkflow:Enabled:{typeCode}"))
            {

                var department = await db.Employees.AsNoTracking().Where(row => row.EmployeeID == employee)
                    .Select(row => row.DepartmentID).SingleAsync(ct);
                var instance = await workflow.CreateInstanceAsync(typeCode, employee,
                    scope.HomeBranch ?? throw new RequestRuleException(ApprovalWorkflowService.MissingConfiguration),
                    department, item.Id, null, ct);
                await NotifyWorkflowStep(item, instance, ct);
            }
            else await NotifyReviewers(item, scope.UserId, ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return RedirectToAction(nameof(Details), new { id = item.Id });
        }
        catch (RequestRuleException error)
        {
            ModelState.AddModelError("", error.Message);
        }
        catch (Exception error) when (IsConflict(error))
        {
            ModelState.AddModelError("", "Có yêu cầu khác đang cập nhật. Kiểm tra danh sách đơn rồi thử lại.");
        }
        return await Form(form, ct);
    }

    [HttpGet]
    public async Task<IActionResult> OvertimePreview(DateOnly? from, DateOnly? to, TimeOnly? startTime, TimeOnly? endTime,
        DateOnly? breakDate, TimeOnly? breakTime, int? breakMinutes, CancellationToken ct)
    {
        if ((await ScopeAsync(ct)).Employee is not int employee) return Forbid();
        if (!ModelState.IsValid) return BadRequest(new { error = "Kiểm tra định dạng ngày hoặc giờ." });
        try
        {
            var (start, end) = WorkRequestRules.Interval(new()
            {
                Kind = WorkRequestKind.Overtime,
                From = from,
                To = to,
                StartTime = startTime,
                EndTime = endTime
            });
            var pause = OvertimeRules.Break(start, end, BreakStart(breakDate, breakTime), breakMinutes);
            var analysis = await OvertimeRules.Analyze(db, employee, 0, start, end, pause, ct);
            return Json(new
            {
                analysis.Minutes,
                analysis.OverlapsShift,
                analysis.MissingDay,
                rows = analysis.Segments.Select(row => new {
                    start = row.Start.ToString("dd/MM HH:mm"),
                    end = row.End.ToString("dd/MM HH:mm"),
                    band = row.Band.HasValue ? OvertimeRules.Label(row.Band.Value) : "Cần kiểm tra",
                    percent = row.Percent?.ToString("0.########", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")),
                    row.ConfirmedRate
                })
            });
        }
        catch (RequestRuleException error) { return BadRequest(new { error = error.Message }); }
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        var assigned = await IsCurrentWorkflowApproverAsync(id, scope.UserId, ct);
        var participant = assigned || await IsWorkflowParticipantAsync(id, scope.UserId, ct);
        var item = await Accessible(scope).AsNoTracking().Include(row => row.Employee).Include(row => row.Branch)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (item is null && participant)
            item = await db.WorkRequests.AsNoTracking().Include(row => row.Employee).Include(row => row.Branch)
                .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (item is null) return NotFound();
        ViewBag.ApprovalTimeline = await workflow.TimelineForWorkRequestAsync(id, ct);
        var workflowPending = item.Status == WorkRequestStatus.Pending &&
            ViewBag.ApprovalTimeline is ApprovalInstance;
        var canReview = workflowPending ? assigned : scope.CanReviewKind(item.Kind);
        var history = await db.WorkRequestHistory.AsNoTracking().Where(row => row.WorkRequestId == id)
            .OrderByDescending(row => row.Id).ToListAsync(ct);
        var actorIds = history.Select(row => row.ActorId).Distinct().ToArray();
        ViewBag.Actors = await db.Users.AsNoTracking().Where(user => EF.Parameter(actorIds).Contains(user.Id))
            .Select(user => new {
                user.Id,
                Name = user.Employee == null ? "Quản trị hệ thống" :
                user.Employee.LastName + " " + user.Employee.FirstName
            }).ToDictionaryAsync(user => user.Id, user => user.Name, ct);
        ViewData["WorkRequestReview"] = scope.Employee != item.EmployeeId && canReview;
        ViewData["WorkRequestKind"] = item.Kind;
        if (item.Kind == WorkRequestKind.Overtime)
        {
            ViewBag.OvertimeLabels = await WorkRequestRules.OvertimeLabels(db, ct);
            var pause = OvertimeRules.Break(item.StartsAt, item.EndsAt, item.RequestedBreakStart, item.RequestedBreakMinutes);
            ViewBag.OvertimeAnalysis = await OvertimeRules.Analyze(db, item.EmployeeId, item.Id, item.StartsAt, item.EndsAt, pause, ct);
            ViewBag.PayrollSegments = item.OvertimePayrollSnapshot is { } snapshot
                ? JsonSerializer.Deserialize<OvertimeRules.Segment[]>(snapshot) : null;
        }
        var schedules = await WorkRequestRules.Schedules(db, item.EmployeeId, item.StartsAt, item.EndsAt, ct);
        if (item.Kind == WorkRequestKind.Leave)
        {
            if (item.Status == WorkRequestStatus.Pending)
                ViewBag.LeaveHasScheduledHours = WorkRequestRules.LeaveImpact(schedules, item.StartsAt, item.EndsAt).Minutes > 0;
            ViewBag.Holidays = await CompanyHolidayCalendar.ActiveInRange(db, DateOnly.FromDateTime(item.StartsAt),
                DateOnly.FromDateTime(item.EndsAt.AddTicks(-1))).OrderBy(row => row.StartsOn).ToListAsync(ct);
        }
        var punches = item.Kind == WorkRequestKind.Overtime && scope.CanReviewKind(item.Kind) && scope.Employee != item.EmployeeId
            ? await Punches(item).OrderBy(row => row.OccurredAt).Take(200).ToListAsync(ct) : [];
        return View(new WorkRequestDetails(item, canReview && scope.Employee != item.EmployeeId, scope.Employee == item.EmployeeId,
            history, schedules, punches, item.EvidencePdf is not null));
    }

    [HttpGet]
    public async Task<IActionResult> Evidence(int id, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        var data = await Accessible(scope).Where(row => row.Id == id)
            .Select(row => row.EvidencePdf).FirstOrDefaultAsync(ct);
        if (data is null && await IsWorkflowParticipantAsync(id, scope.UserId, ct))
            data = await db.WorkRequests.AsNoTracking().Where(row => row.Id == id)
                .Select(row => row.EvidencePdf).FirstOrDefaultAsync(ct);
        if (data is null) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(data, "application/octet-stream", $"minh-chung-{id}.pdf");
    }

    [HttpPost]
    public async Task<IActionResult> Decide(int id, string actionName, string? note, decimal? quantity,
        DateTime? approvedStart, DateTime? approvedEnd, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        if (!ModelState.IsValid || note?.Length > 500 || scope.UserId is null) return BadRequest();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            await LockRequestAsync(id, ct);
            var instance = await workflow.ForWorkRequestAsync(id, ct);
            if (instance is not null && actionName == "cancel")
            {
                var workflowItem = await db.WorkRequests.FirstOrDefaultAsync(row => row.Id == id, ct);
                if (workflowItem is null) return NotFound();
                await workflow.CancelAsync(instance, scope.UserId, ct);
                workflowItem.Status = WorkRequestStatus.Cancelled;
                await CloseWorkflowStepNotifications(workflowItem, instance.CurrentStep, ct);
                History(workflowItem, scope.UserId, "Đã hủy đơn", note ?? "");
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                TempData["Success"] = "Đã hủy đơn.";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (instance is not null && actionName is ("approve" or "reject"))
            {
                var workflowItem = await db.WorkRequests.FirstOrDefaultAsync(row => row.Id == id, ct);
                if (workflowItem is null) return NotFound();
                var completed = await workflow.AdvanceAsync(instance, scope.UserId, actionName == "approve", note,
                    async () =>
                    {
                        await finalApproval.ApproveAsync(workflowItem, scope.UserId, quantity,
                            approvedStart, approvedEnd, ct);
                        workflowItem.Status = WorkRequestStatus.Approved;
                    },
                    () => { workflowItem.Status = WorkRequestStatus.Rejected; return Task.CompletedTask; }, ct);
                await CloseWorkflowStepNotifications(workflowItem, (byte)(completed ? instance.TotalSteps : instance.CurrentStep - (instance.Status == ApprovalInstanceStatus.Pending ? 1 : 0)), ct);
                if (instance.Status == ApprovalInstanceStatus.Pending)
                {
                    await NotifyWorkflowStep(workflowItem, instance, ct);
                    await NotifyOwner(workflowItem, "Đã duyệt cấp 1, chờ cấp 2", "step-progress", ct);
                }
                else await NotifyOwner(workflowItem, StatusName(workflowItem.Status), actionName, ct);
                History(workflowItem, scope.UserId, instance.Status == ApprovalInstanceStatus.Pending
                    ? "Đã duyệt cấp 1" : StatusName(workflowItem.Status), note ?? "");
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                TempData["Success"] = "Đã xử lý cấp duyệt.";
                return RedirectToAction(nameof(Details), new { id });
            }
            if (instance is not null && actionName != "adjust")
                throw new RequestRuleException("Đơn thuộc quy trình duyệt mới; thao tác này chưa được hỗ trợ.");
            var item = await Accessible(scope).FirstOrDefaultAsync(row => row.Id == id, ct);
            if (item is null) return NotFound();

            var reviewer = scope.CanReviewKind(item.Kind) && item.EmployeeId != scope.Employee;
            if (actionName is not ("approve" or "reject" or "cancel" or "adjust")) return BadRequest();
            if (actionName == "cancel" ? !reviewer && item.EmployeeId != scope.Employee : !reviewer) return Forbid();
            if ((actionName is "reject" or "cancel" or "adjust") && string.IsNullOrWhiteSpace(note))
                throw new RequestRuleException("Nhập lý do từ chối, hủy hoặc điều chỉnh.");
            var adjusting = actionName == "adjust";
            if (adjusting && (item.Kind != WorkRequestKind.Overtime || item.Status != WorkRequestStatus.Approved ||
                item.PayrollMinutes.HasValue))
                throw new RequestRuleException("Chỉ điều chỉnh giờ của đơn tăng ca đã duyệt và chưa xác nhận tính lương.");
            var next = adjusting ? item.Status : WorkRequestRules.Decision(item.Status, actionName, reviewer);
            var before = new { item.ApprovedStart, item.ApprovedEnd, item.ApprovedMinutes };
            if (actionName == "cancel" && item.PayrollMinutes.HasValue)
                throw new RequestRuleException("Đơn đã xác nhận tính lương. Cần xử lý điều chỉnh theo kỳ lương.");
            if (actionName == "approve")
                await finalApproval.ApproveAsync(item, scope.UserId, quantity, approvedStart, approvedEnd, ct);
            else if (adjusting && item.Kind == WorkRequestKind.Overtime)
                await finalApproval.SetApprovedOvertimeAsync(item, approvedStart, approvedEnd, ct);
            if (actionName == "cancel" && item.Status == WorkRequestStatus.Approved && item.DeductAnnualLeave)
                await finalApproval.ApplyBalanceAsync(item, -item.LeaveQuantity!.Value, scope.UserId, ct);
            item.Status = next;
            var label = adjusting ? "Đã điều chỉnh giờ duyệt" : StatusName(item.Status);
            History(item, scope.UserId, label, note ?? "", new
            {
                item.LeaveQuantity,
                item.ScheduledLeaveMinutes,
                item.ApprovedStart,
                item.ApprovedEnd,
                item.ApprovedMinutes,
                Before = adjusting ? before : null
            });
            if (actionName != "cancel" || scope.Employee != item.EmployeeId)
                await NotifyOwner(item, label, adjusting ? $"adjust:{Guid.NewGuid():N}" : actionName, ct);
            if (!adjusting && item.Status != WorkRequestStatus.Pending)
                await CloseReviewerNotifications(item, label, ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            TempData["Success"] = label + ".";
        }
        catch (RequestRuleException error) { TempData["Error"] = error.Message; }
        catch (Exception error) when (IsConflict(error)) { TempData["Error"] = "Dữ liệu vừa thay đổi. Tải lại và thử lại."; }
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> ConfirmOvertime(int id, long? inPunch, long? outPunch, int? actualBreakMinutes,
        DateTime? actualBreakStart, bool forPayroll, DateTime? payrollStart, DateTime? payrollEnd, string? note, CancellationToken ct)
    {
        var scope = await ScopeAsync(ct);
        if (!ModelState.IsValid || scope.UserId is null || string.IsNullOrWhiteSpace(note) || note.Length > 500) return BadRequest();
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var item = await Accessible(scope).SingleOrDefaultAsync(row => row.Id == id && row.Kind == WorkRequestKind.Overtime, ct);
            if (item is null) return NotFound();
            if (!scope.CanReviewKind(item.Kind) || item.EmployeeId == scope.Employee) return Forbid();
            if (item.Status != WorkRequestStatus.Approved || item.PayrollMinutes.HasValue)
                throw new RequestRuleException("Chỉ xác nhận đơn đã duyệt và chưa xác nhận tính lương.");
            var prior = new { item.ActualStart, item.ActualEnd, item.ActualMinutes };
            if (!forPayroll)
            {
                var punches = await Punches(item).Where(row => row.Id == inPunch || row.Id == outPunch)
                    .Select(row => new { row.Id, row.OccurredAt }).ToListAsync(ct);
                var start = punches.SingleOrDefault(row => row.Id == inPunch)?.OccurredAt?.ToOffset(WorkRequestRules.VietnamOffset).DateTime;
                var end = punches.SingleOrDefault(row => row.Id == outPunch)?.OccurredAt?.ToOffset(WorkRequestRules.VietnamOffset).DateTime;
                if (start is null || end is null || actualBreakMinutes is not int pause)
                    throw new RequestRuleException("Chọn hai lượt chấm công theo thứ tự và nhập thời gian nghỉ hợp lệ.");
                var actual = WorkRequestRules.ActualOvertimeMinutes(start.Value, end.Value, pause);
                OvertimeRules.Break(start.Value, end.Value, actualBreakStart, pause);
                await finalApproval.EnsureNoActualOverlapAsync(item, start.Value, end.Value, ct);
                item.ActualStart = start;
                item.ActualEnd = end;
                item.ActualBreakStart = actualBreakStart;
                item.ActualBreakMinutes = pause;
                item.ActualMinutes = actual;
                History(item, scope.UserId, "Ghi nhận thực tế", note,
                    new { Before = prior, item.ActualStart, item.ActualEnd, item.ActualMinutes, inPunch, outPunch, pause, actualBreakStart });
                await NotifyOwner(item, "Đã ghi nhận giờ tăng ca thực tế", $"actual:{Guid.NewGuid():N}", ct);
            }
            else
            {
                if (item.ActualStart is null || item.ActualEnd is null || item.ActualBreakMinutes is null ||
                    payrollStart is not { } start || payrollEnd is not { } end || end <= start ||
                    start < item.ActualStart || end > item.ActualEnd ||
                    start < (item.ApprovedStart ?? item.StartsAt) || end > (item.ApprovedEnd ?? item.EndsAt))
                    throw new RequestRuleException("Chọn khoảng tính lương nằm trong cả giờ thực tế đã đối chiếu và giờ đã duyệt. Đối chiếu lại giờ thực tế nếu thiếu thông tin nghỉ giữa giờ.");
                var pause = WorkRequestFinalApprovalService.ClipBreak(OvertimeRules.Break(item.ActualStart.Value, item.ActualEnd.Value, item.ActualBreakStart,
                    item.ActualBreakMinutes), start, end);
                var analysis = await OvertimeRules.Analyze(db, item.EmployeeId, item.Id, start, end, pause, ct);
                if (analysis.OverlapsShift || analysis.MissingDay || analysis.Segments.Any(row => !row.ConfirmedRate || !row.Percent.HasValue))
                    throw new RequestRuleException("Khoảng tính lương cần có loại ngày rõ ràng, hệ số đã xác nhận và nằm ngoài giờ ca đã công bố.");
                var minutes = (int)analysis.Minutes;
                if (minutes <= 0 || minutes != analysis.Minutes || minutes > item.ActualMinutes || minutes > item.ApprovedMinutes)
                    throw new RequestRuleException("Thời lượng tính lương cần theo phút tròn, lớn hơn 0 và trong giới hạn đã duyệt, thực tế.");
                await finalApproval.CheckOvertimeLimitsAsync(item, start, end, minutes, ct);
                item.PayrollMinutes = minutes;
                item.OvertimePayrollSnapshot = JsonSerializer.Serialize(analysis.Segments);
                History(item, scope.UserId, "Xác nhận tính lương", note, new { minutes, start, end });
                await NotifyOwner(item, "Đã xác nhận thời gian tăng ca tính lương", "payroll", ct);
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            TempData["Success"] = "Đã lưu xác nhận.";
        }
        catch (RequestRuleException error) { TempData["Error"] = error.Message; }
        catch (Exception error) when (IsConflict(error)) { TempData["Error"] = "Dữ liệu vừa thay đổi. Tải lại và thử lại."; }
        return RedirectToAction(nameof(Details), new { id });
    }

    private static DateTime? BreakStart(DateOnly? date, TimeOnly? time)
    {
        if (date is null && time is null) return null;
        if (date is null || time is null) throw new RequestRuleException("Nhập cả ngày và giờ bắt đầu nghỉ giữa giờ.");
        return date.Value.ToDateTime(time.Value);
    }

    private IQueryable<AttendanceEvent> Punches(WorkRequest item)
    {
        var from = WorkRequestRules.Utc(item.StartsAt.Date);
        var to = WorkRequestRules.Utc(item.EndsAt.Date.AddDays(1));
        return db.AttendanceEvents.AsNoTracking().Where(row => row.EmployeeId == item.EmployeeId &&
            row.BranchId == item.BranchId && row.Kind == AttendanceEventKind.Punch &&
            row.Status == AttendanceEventStatus.Mapped && row.OccurredAt >= from && row.OccurredAt < to);
    }

    private async Task<IActionResult> Form(WorkRequestForm form, CancellationToken ct)
    {
        ViewData["WorkRequestKind"] = form.Kind;
        ViewBag.Types = new SelectList(await db.LeaveTypes.AsNoTracking().Where(row => row.IsActive)
            .OrderBy(row => row.Name).ToListAsync(ct), "Id", "Name");
        ViewBag.Branches = new SelectList(await db.Branches.AsNoTracking().Where(row => row.isActive)
            .InDisplayOrder().ToListAsync(ct), "BranchId", "BranchName");
        return View("Create", form);
    }

    private async Task<Scope> ScopeAsync(CancellationToken ct)
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var leaveView = id is null ? null : await permissions.GetScopeAsync(id, "Leave.View", ct);
        var overtimeView = id is null ? null : await permissions.GetScopeAsync(id, "Overtime.View", ct);
        var leaveDecision = id is not null && (await permissions.GetScopeAsync(id, "Leave.Approve", ct) is not null ||
            await permissions.GetScopeAsync(id, "Leave.Reject", ct) is not null);
        var overtimeDecision = id is not null && (await permissions.GetScopeAsync(id, "Overtime.Approve", ct) is not null ||
            await permissions.GetScopeAsync(id, "Overtime.Reject", ct) is not null);
        if (HttpContext.Request.RouteValues["action"]?.ToString() is "OvertimeReport" or "ExportOvertime") overtimeDecision = true;
        var profile = await db.Users.AsNoTracking().Where(user => user.Id == id && user.isActive &&
            user.Employee != null && user.Employee.isActive)
            .Select(user => new {
                user.EmployeeID,
                user.Employee!.BranchID,
                Global = user.Employee.Position != null && user.Employee.Position.isActive &&
                    user.Employee.Position.CanApproveAllDepartments,
                Assigned = db.Set<DepartmentRequestReviewer>().Any(row => row.EmployeeId == user.EmployeeID)
            })
            .SingleOrDefaultAsync(ct);
        return new(id, profile?.EmployeeID, profile?.BranchID,
            User.IsInRole("SuperAdmin") || profile?.Global == true, User.IsInRole("Admin"), profile?.Assigned == true,
            ReviewAccess.From(leaveDecision ? leaveView : null), ReviewAccess.From(overtimeDecision ? overtimeView : null));
    }


    private async Task<bool> IsCurrentWorkflowApproverAsync(int requestId, string? userId, CancellationToken ct)
    {
        if (userId is null) return false;
        var type = await db.ApprovalInstances.AsNoTracking().Where(instance => instance.WorkRequestId == requestId &&
                instance.Status == ApprovalInstanceStatus.Pending &&
                instance.Steps.Any(step => step.StepOrder == instance.CurrentStep &&
                    step.Status == ApprovalStepStatus.Pending &&
                    step.Approvers.Any(approver => approver.UserId == userId)))
            .Select(instance => instance.RequestTypeCode).SingleOrDefaultAsync(ct);
        var definition = type is null ? null : ApprovalRequestTypes.Find(type);
        return definition is not null &&
            (await permissions.GetScopeAsync(userId, definition.ApprovePermission, ct) is not null ||
             await permissions.GetScopeAsync(userId, definition.RejectPermission, ct) is not null);
    }

    private async Task<bool> IsWorkflowParticipantAsync(int requestId, string? userId, CancellationToken ct)
    {
        if (userId is null) return false;
        var type = await db.ApprovalInstances.AsNoTracking().Where(instance => instance.WorkRequestId == requestId &&
                instance.Steps.Any(step => step.Approvers.Any(person => person.UserId == userId)))
            .Select(instance => instance.RequestTypeCode).SingleOrDefaultAsync(ct);
        var definition = type is null ? null : ApprovalRequestTypes.Find(type);
        return definition is not null &&
            (await permissions.GetScopeAsync(userId, definition.ApprovePermission, ct) is not null ||
             await permissions.GetScopeAsync(userId, definition.RejectPermission, ct) is not null);
    }

    private IQueryable<WorkRequest> Accessible(
        Scope scope,
        bool includeOwn = true)
    {
        var leaveBranches = scope.LeaveReview.BranchIds;
        var leaveDepartments = scope.LeaveReview.DepartmentIds;

        var overtimeBranches = scope.OvertimeReview.BranchIds;
        var overtimeDepartments = scope.OvertimeReview.DepartmentIds;

        var granted = db.WorkRequests.Where(row =>
            row.Kind == WorkRequestKind.Leave &&
            (
                scope.LeaveReview.Company ||
                leaveBranches.Contains(row.BranchId) ||
                row.Employee.DepartmentID != null &&
                (scope.LeaveReview.DepartmentBranch == null || row.BranchId == scope.LeaveReview.DepartmentBranch) &&
                leaveDepartments.Contains(
                    row.Employee.DepartmentID.Value)
            )
            ||
            row.Kind == WorkRequestKind.Overtime &&
            (
                scope.OvertimeReview.Company ||
                overtimeBranches.Contains(row.BranchId) ||
                row.Employee.DepartmentID != null &&
                (scope.OvertimeReview.DepartmentBranch == null || row.BranchId == scope.OvertimeReview.DepartmentBranch) &&
                overtimeDepartments.Contains(
                    row.Employee.DepartmentID.Value)
            ));

        var own = includeOwn && scope.Employee.HasValue
            ? db.WorkRequests.Where(row => row.EmployeeId == scope.Employee.Value)
            : db.WorkRequests.Where(row => false);
        return own.Union(granted)
            .Where(row =>
                row.Kind == WorkRequestKind.Leave ||
                row.Kind == WorkRequestKind.Overtime);
    }

    private void History(WorkRequest row, string actor, string action, string note, object? changes = null) =>
        db.WorkRequestHistory.Add(new()
        {
            WorkRequest = row,
            ActorId = actor,
            Action = action,
            Note = note.Trim(),
            At = DateTimeOffset.UtcNow,
            Changes = changes is null ? null : JsonSerializer.Serialize(changes)
        });

    private async Task NotifyReviewers(WorkRequest row, string submittingUserId, CancellationToken ct)
    {
        var departmentId = await db.Employees.AsNoTracking().Where(item => item.EmployeeID == row.EmployeeId)
            .Select(item => item.DepartmentID).SingleAsync(ct);
        var target = new PermissionResource(row.EmployeeId, row.BranchId, departmentId);
        var candidates = await db.Users.AsNoTracking().Where(user => user.isActive && user.Id != submittingUserId &&
                user.EmployeeID != row.EmployeeId)
            .Select(user => new { user.Id, user.EmployeeID }).ToListAsync(ct);
        var recipients = 0;
        foreach (var candidate in candidates)
        {
            if (!await notificationAccess.CanReviewAsync(candidate.Id, candidate.EmployeeID, row.Kind, target, ct))
                continue;
            var push = await notificationAccess.CanPushReviewAsync(candidate.Id, candidate.EmployeeID, row.Kind, target, ct);
            Notify(row, candidate.Id, "Có đơn chờ duyệt", "submit",
                row.Kind == WorkRequestKind.Leave ? "Có đơn nghỉ phép mới cần xử lý." : "Có đơn tăng ca mới cần xử lý.", push);
            recipients++;
        }

        if (recipients > 0) return;
        var superAdminIds = await (from user in db.Users.AsNoTracking()
                                   join link in db.UserRoles.AsNoTracking() on user.Id equals link.UserId
                                   join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id
                                   where user.isActive && user.Id != submittingUserId && role.NormalizedName == "SUPERADMIN"
                                   select user.Id).Distinct().ToListAsync(ct);
        foreach (var superAdminId in superAdminIds)
        {
            var push = await notificationAccess.CanPushResultAsync(superAdminId, target, ct);
            db.Notifications.Add(new Notification
            {
                UserId = superAdminId,
                Category = NotificationCategory.System,
                Target = NotificationTarget.WorkRequest,
                ReferenceId = row.Id,
                EventKey = $"work-request:{row.Id}:no-reviewer",
                Title = "Đơn chưa có người đủ quyền duyệt",
                Message = $"Đơn #{row.Id} chưa có tài khoản đủ quyền và phạm vi duyệt. Kiểm tra phân quyền.",
                SentAtUtc = DateTime.UtcNow,
                PushEligible = push
            });
        }
        if (superAdminIds.Count == 0)
            logger.LogWarning("Đơn {RequestId} chưa có người đủ quyền duyệt và không có SuperAdmin khác để cảnh báo.", row.Id);
    }

    private async Task NotifyWorkflowStep(WorkRequest row, ApprovalInstance instance, CancellationToken ct)
    {
        var step = instance.Steps.Single(item => item.StepOrder == instance.CurrentStep);
        var department = await db.Employees.AsNoTracking().Where(item => item.EmployeeID == row.EmployeeId)
            .Select(item => item.DepartmentID).SingleAsync(ct);
        var target = new PermissionResource(row.EmployeeId, row.BranchId, department);
        foreach (var approver in step.Approvers)
        {
            var push = await notificationAccess.CanPushReviewAsync(approver.UserId, approver.EmployeeId,
                row.Kind, target, ct);
            Notify(row, approver.UserId, $"Đơn chờ duyệt cấp {step.StepOrder}",
                $"step:{step.StepOrder}", $"Đơn #{row.Id} đang chờ bạn xử lý ở cấp {step.StepOrder}.", push);
        }
    }

    private Task CloseWorkflowStepNotifications(WorkRequest row, byte step, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return db.Notifications.Where(item => item.Target == NotificationTarget.WorkRequest &&
                item.ReferenceId == row.Id && item.EventKey == $"work-request:{row.Id}:step:{step}")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ReadAtUtc, item => item.ReadAtUtc ?? now)
                .SetProperty(item => item.PushEligible, false), ct);
    }

    private async Task NotifyOwner(WorkRequest row, string title, string action, CancellationToken ct)
    {
        var owner = await db.Users.AsNoTracking().Where(item => item.EmployeeID == row.EmployeeId && item.isActive)
            .Select(item => new { item.Id, item.EmployeeID, DepartmentId = item.Employee!.DepartmentID })
            .FirstOrDefaultAsync(ct);
        if (owner is null) return;
        var push = await notificationAccess.CanPushResultAsync(owner.Id,
            new PermissionResource(row.EmployeeId, row.BranchId, owner.DepartmentId), ct);
        Notify(row, owner.Id, title, action, $"Đơn #{row.Id}: {title}.", push);
    }

    private Task CloseReviewerNotifications(WorkRequest row, string result, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return db.Notifications.Where(item => item.Target == NotificationTarget.WorkRequest &&
                item.ReferenceId == row.Id && item.EventKey == $"work-request:{row.Id}:submit")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.ReadAtUtc, item => item.ReadAtUtc ?? now)
                .SetProperty(item => item.PushEligible, false)
                .SetProperty(item => item.Message, $"Đơn #{row.Id}: {result}."), ct);
    }

    private void Notify(WorkRequest row, string user, string title, string action, string message, bool push) =>
        db.Notifications.Add(new()
        {
            UserId = user,
            Category = row.Kind == WorkRequestKind.Leave ? NotificationCategory.Leave : NotificationCategory.Overtime,
            Target = NotificationTarget.WorkRequest,
            ReferenceId = row.Id,
            EventKey = $"work-request:{row.Id}:{action}",
            Title = title,
            Message = message,
            SentAtUtc = DateTime.UtcNow,
            PushEligible = push
        });
    private static async Task<byte[]?> ReadEvidence(IFormFile? file, CancellationToken ct)
    {
        if (file is null) return null;
        if (file.Length is < 5 or > EvidenceLimit || !Path.GetExtension(file.FileName).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            throw new RequestRuleException("Minh chứng phải là PDF tối đa 2 MB.");
        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, ct);
        var bytes = stream.ToArray();
        if (!bytes.AsSpan().StartsWith("%PDF-"u8)) throw new RequestRuleException("Nội dung tệp PDF không hợp lệ.");
        return bytes;
    }

    private Task LockRequestAsync(int id, CancellationToken ct)
    {
        var resource = $"work-request:{id}";
        return db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 51030, 'Không thể khóa đơn để xử lý.', 1;", ct);
    }

    private static bool IsConflict(Exception error) => error is DbUpdateConcurrencyException or SqlException { Number: 1205 or 51030 } ||
        error.InnerException is SqlException { Number: 1205 or 2601 or 2627 or 51030 };
    public static string StatusName(WorkRequestStatus status) => status switch
    { WorkRequestStatus.Approved => "Đã duyệt", WorkRequestStatus.Rejected => "Đã từ chối", WorkRequestStatus.Cancelled => "Đã hủy", _ => "Chờ duyệt" };
    public static string StatusBadgeClass(WorkRequestStatus status) => status switch
    {
        WorkRequestStatus.Approved => "text-bg-success",
        WorkRequestStatus.Rejected => "text-bg-danger",
        WorkRequestStatus.Pending => "text-bg-warning",
        _ => "text-bg-secondary"
    };
    public static string OvertimeStatus(WorkRequestStatus status, int? actual, DateTime end) =>
        status == WorkRequestStatus.Pending ? "Chờ phê duyệt" :
        status != WorkRequestStatus.Approved ? StatusName(status) :
        actual.HasValue ? "Đã xác nhận thực tế" :
        end <= DateTimeOffset.UtcNow.ToOffset(WorkRequestRules.VietnamOffset).DateTime ? "Chờ xác nhận thực tế" : "Đã phê duyệt";
    private sealed record ReviewAccess(bool Company, int[] BranchIds, int[] DepartmentIds, int? DepartmentBranch = null)
    {
        public bool Any => Company || BranchIds.Length > 0 || DepartmentIds.Length > 0;
        public static ReviewAccess From(PermissionScopeSnapshot? scope) => scope is null
            ? new(false, [], []) : new(scope.Company && !scope.DenyCompany,
                scope.BranchIds.Except(scope.DeniedBranchIds).ToArray(),
                scope.DepartmentIds.Except(scope.DeniedDepartmentIds).ToArray(), scope.V2Scope is null ? null : scope.OwnBranchId);
    }
    private sealed record Scope(string? UserId, int? Employee, int? HomeBranch, bool GlobalReview, bool Admin, bool Assigned,
        ReviewAccess LeaveReview, ReviewAccess OvertimeReview)
    {
        public bool CanReview => GlobalReview || Assigned || Admin && HomeBranch.HasValue || LeaveReview.Any || OvertimeReview.Any;
        public bool CanReviewKind(WorkRequestKind kind) =>
            (kind == WorkRequestKind.Leave ? LeaveReview : OvertimeReview).Any;
    }
}
