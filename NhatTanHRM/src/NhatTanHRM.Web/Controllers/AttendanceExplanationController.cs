using System.Security.Claims;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class AttendanceExplanationController(
    ApplicationDbContext db,
    IConfiguration configuration,
    ApprovalWorkflowService workflow,
    PermissionService permissions,
    PersonalAttendanceReport report,
    AttendanceExplanationFinalApprovalService finalApproval,
    WorkRequestAttachmentService attachmentService,
    WorkRequestNotificationAccess notificationAccess,
    ILogger<AttendanceExplanationController> logger) : Controller
{
    private const string Module = "AttendanceExplanation";

    private async Task<Employee?> CurrentEmployee(
        CancellationToken ct)
    {
        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        return await db.Users.AsNoTracking()
            .Where(user =>
                user.Id == userId &&
                user.isActive &&
                user.Employee != null &&
                user.Employee.isActive)
            .Select(user => user.Employee)
            .SingleOrDefaultAsync(ct);
    }

    private IQueryable<WorkRequest> Requests()
    {
        return db.WorkRequests
            .Where(row =>
                row.Kind ==
                    WorkRequestKind.AttendanceExplanation);
    }

    private async Task<bool> AssignedToCurrentStep(int requestId, string? userId, CancellationToken ct,
        bool currentOnly = true)
    {
        if (userId is null)
            return false;
        if (await permissions.GetScopeAsync(userId, $"{Module}.Approve", ct) is null &&
            await permissions.GetScopeAsync(userId, $"{Module}.Reject", ct) is null)
            return false;
        return await db.ApprovalInstances.AsNoTracking().AnyAsync(instance =>
            instance.WorkRequestId == requestId &&
            (!currentOnly || instance.Status == ApprovalInstanceStatus.Pending) &&
            instance.Steps.Any(step => (!currentOnly || step.StepOrder == instance.CurrentStep &&
                step.Status == ApprovalStepStatus.Pending) &&
                step.Approvers.Any(person => person.UserId == userId)), ct);
    }

    private async Task<bool> LockPeriod(long scheduleId, int periodIndex, CancellationToken ct)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock " +
            "@Resource = @resource, @LockMode = 'Exclusive', " +
            "@LockOwner = 'Transaction', @LockTimeout = 10000; SELECT @result;";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@resource";
        parameter.Value = $"attendance-explanation:{scheduleId}:{periodIndex}";
        command.Parameters.Add(parameter);
        return (int)(await command.ExecuteScalarAsync(ct) ?? -1) >= 0;
    }

    private async Task NotifyReviewers(WorkRequest request, string authorId, int? departmentId, CancellationToken ct)
    {
        var target = new PermissionResource(request.EmployeeId, request.BranchId, departmentId);
        var candidates = await db.Users.AsNoTracking()
            .Where(user => user.isActive && user.Id != authorId && user.EmployeeID != request.EmployeeId)
            .Select(user => new { user.Id, user.EmployeeID }).ToListAsync(ct);
        var count = 0;
        foreach (var candidate in candidates)
        {
            if (!await notificationAccess.CanReviewAsync(candidate.Id, candidate.EmployeeID,
                    WorkRequestKind.AttendanceExplanation, target, ct)) continue;
            var push = await notificationAccess.CanPushReviewAsync(candidate.Id, candidate.EmployeeID,
                WorkRequestKind.AttendanceExplanation, target, ct);
            db.Notifications.Add(new Notification
            {
                UserId = candidate.Id, Category = NotificationCategory.Attendance,
                Target = NotificationTarget.AttendanceExplanation, ReferenceId = request.Id,
                EventKey = $"attendance-explanation:{request.Id}:submit",
                Title = "Có đơn giải trình chờ xử lý",
                Message = $"Đơn giải trình chấm công #{request.Id} đang chờ xử lý.",
                SentAtUtc = DateTime.UtcNow, PushEligible = push
            });
            count++;
        }
        if (count > 0) return;
        var admins = await (from user in db.Users.AsNoTracking()
            join link in db.UserRoles.AsNoTracking() on user.Id equals link.UserId
            join role in db.Roles.AsNoTracking() on link.RoleId equals role.Id
            where user.isActive && user.Id != authorId && role.NormalizedName == "SUPERADMIN"
            select user.Id).Distinct().ToListAsync(ct);
        foreach (var adminId in admins)
            db.Notifications.Add(new Notification
            {
                UserId = adminId, Category = NotificationCategory.System,
                Target = NotificationTarget.AttendanceExplanation, ReferenceId = request.Id,
                EventKey = $"attendance-explanation:{request.Id}:no-reviewer",
                Title = "Đơn giải trình chưa có người xử lý",
                Message = $"Đơn #{request.Id} chưa có tài khoản đủ quyền và phạm vi xử lý.",
                SentAtUtc = DateTime.UtcNow
            });
        if (admins.Count == 0) logger.LogWarning("Đơn giải trình {RequestId} chưa có người xử lý.", request.Id);
    }

    private async Task NotifyOwner(WorkRequest request, string? note, CancellationToken ct)
    {
        var owner = await db.Users.AsNoTracking().Where(user => user.EmployeeID == request.EmployeeId && user.isActive)
            .Select(user => user.Id).SingleOrDefaultAsync(ct);
        if (owner is null) return;
        var target = new PermissionResource(request.EmployeeId, request.BranchId,
            request.Employee.DepartmentID);
        db.Notifications.Add(new Notification
        {
            UserId = owner, Category = NotificationCategory.Attendance,
            Target = NotificationTarget.AttendanceExplanation, ReferenceId = request.Id,
            EventKey = $"attendance-explanation:{request.Id}:result",
            Title = request.Status == WorkRequestStatus.Approved ? "Giải trình đã được duyệt" : "Giải trình bị từ chối",
            Message = $"Đơn giải trình #{request.Id}: {note ?? "Đã xử lý."}",
            SentAtUtc = DateTime.UtcNow,
            PushEligible = await notificationAccess.CanPushResultAsync(owner, target, ct)
        });
    }

    private async Task NotifyWorkflowStep(WorkRequest request, ApprovalInstance instance, CancellationToken ct)
    {
        var step = instance.Steps.Single(row => row.StepOrder == instance.CurrentStep);
        var department = await db.Employees.AsNoTracking().Where(row => row.EmployeeID == request.EmployeeId)
            .Select(row => row.DepartmentID).SingleAsync(ct);
        var target = new PermissionResource(request.EmployeeId, request.BranchId, department);
        foreach (var approver in step.Approvers)
        {
            db.Notifications.Add(new Notification
            {
                UserId = approver.UserId, Category = NotificationCategory.Attendance,
                Target = NotificationTarget.AttendanceExplanation, ReferenceId = request.Id,
                EventKey = $"attendance-explanation:{request.Id}:step:{step.StepOrder}",
                Title = $"Giải trình chờ duyệt cấp {step.StepOrder}",
                Message = $"Đơn giải trình #{request.Id} đang chờ bạn xử lý.",
                SentAtUtc = DateTime.UtcNow,
                PushEligible = await notificationAccess.CanPushReviewAsync(approver.UserId,
                    approver.EmployeeId, WorkRequestKind.AttendanceExplanation, target, ct)
            });
        }
    }

    private Task CloseWorkflowStepNotifications(int requestId, byte step, CancellationToken ct) =>
        db.Notifications.Where(row => row.Target == NotificationTarget.AttendanceExplanation &&
                row.ReferenceId == requestId &&
                row.EventKey == $"attendance-explanation:{requestId}:step:{step}")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.ReadAtUtc, row => row.ReadAtUtc ?? DateTime.UtcNow)
                .SetProperty(row => row.PushEligible, false), ct);

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1,
        CancellationToken ct = default)
    {
        if (page < 1 || page > 1_000_000) return BadRequest();
        var employee = await CurrentEmployee(ct);

        if (employee is null)
            return Forbid();

        var resource = new PermissionResource(
            employee.EmployeeID,
            employee.BranchID,
            employee.DepartmentID);

        var items = await Requests()
            .AsNoTracking()
            .Where(row =>
                row.EmployeeId == employee.EmployeeID)
            .Include(row => row.AttendanceExplanation)
            .Include(row => row.Branch)
            .OrderByDescending(row => row.CreatedAt)
            .Skip((page - 1) * 30).Take(30)
            .ToListAsync(ct);

        ViewBag.Page = page;

        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Create(
        long scheduleId,
        int periodIndex,
        CancellationToken ct)
    {
        var employee = await CurrentEmployee(ct);

        if (employee is null)
            return Forbid();

        var schedule = await db.WorkSchedules
            .AsNoTracking()
            .SingleOrDefaultAsync(row =>
                row.Id == scheduleId &&
                row.EmployeeId == employee.EmployeeID &&
                !row.IsDayOff &&
                row.Status ==
                    WorkScheduleStatus.Published, ct);

        if (schedule is null)
            return NotFound();

        var resource = new PermissionResource(
            employee.EmployeeID,
            schedule.BranchId,
            employee.DepartmentID);

        if (string.IsNullOrWhiteSpace(
                schedule.Configuration))
            return BadRequest("Ca chưa có cấu hình.");

        var shift = ShiftRules.Read(
            schedule.Configuration);

        var periods = shift.Periods
            .OrderBy(period =>
                ShiftRules.Interval(period).Start)
            .ToArray();

        if (periodIndex < 0 ||
            periodIndex >= periods.Length)
            return BadRequest("Khung ca không hợp lệ.");

        var period = periods[periodIndex];

        var (start, end) = ShiftRules.Interval(period);

        var origin = schedule.WorkDate
            .ToDateTime(TimeOnly.MinValue);

        var expectedStart = origin.AddMinutes(start);
        var expectedEnd = origin.AddMinutes(end);

        var now = DateTimeOffset.UtcNow
            .ToOffset(TimeSpan.FromHours(7))
            .DateTime;

        if (expectedEnd > now)
            return BadRequest(
                "Chỉ giải trình sau khi kết thúc khung ca.");

        var exists = await Requests().AnyAsync(row =>
            row.EmployeeId == employee.EmployeeID &&
            row.AttendanceExplanation != null &&
            row.AttendanceExplanation.WorkScheduleId
                == scheduleId &&
            row.AttendanceExplanation.PeriodIndex
                == periodIndex &&
            (row.Status == WorkRequestStatus.Pending ||
             row.Status == WorkRequestStatus.Approved),
            ct);

        if (exists)
            return BadRequest(
                "Khung ca này đã có đơn giải trình.");

        var month = new DateOnly(schedule.WorkDate.Year, schedule.WorkDate.Month, 1);
        var attendance = await report.BuildAsync(employee.EmployeeID, month, ct);
        var periodResult = attendance.Shifts.GetValueOrDefault(schedule.WorkDate)?
            .FirstOrDefault(row => row.ScheduleId == schedule.Id)?.Periods
            .FirstOrDefault(row => row.PeriodIndex == periodIndex);
        if (periodResult is null) return NotFound();
        var actionKind = AttendanceExplanationActions.For(periodResult);
        if (actionKind == AttendanceExplanationAction.None)
            return BadRequest("Khung ca đã chấm công đầy đủ và không có thời gian bất thường.");

        ViewBag.ExpectedStart = expectedStart;
        ViewBag.ExpectedEnd = expectedEnd;
        ViewBag.ShiftName = shift.Name;
        ViewBag.ActionKind = actionKind;
        ViewBag.MissingCheckIn = !periodResult.CheckIn.HasValue;
        ViewBag.MissingCheckOut = !periodResult.CheckOut.HasValue;
        ViewBag.LateArrival = periodResult.LateMinutes is > 0;
        ViewBag.EarlyDeparture = periodResult.EarlyMinutes is > 0;

        return PartialView("_CreateModal", new AttendanceExplanationForm
        {
            WorkScheduleId = scheduleId,
            PeriodIndex = periodIndex,
            WorkDate = schedule.WorkDate,
            Type = actionKind == AttendanceExplanationAction.Explain
                ? periodResult.LateMinutes is > 0 ? AttendanceExplanationType.LateArrival : AttendanceExplanationType.EarlyDeparture
                : periodResult.HasMissingPunch && !periodResult.CheckIn.HasValue
                    ? periodResult.CheckOut.HasValue ? AttendanceExplanationType.MissingCheckIn : AttendanceExplanationType.MissingBoth
                    : AttendanceExplanationType.MissingCheckOut
        });
    }
    [HttpPost]
    [RequestSizeLimit(26 * 1024 * 1024)]
    public async Task<IActionResult> Create(
    AttendanceExplanationForm form,
    CancellationToken ct)
    {
        var employee = await CurrentEmployee(ct);

        if (employee is null)
            return Forbid();

        if (!ModelState.IsValid ||
            !Enum.IsDefined(form.Type) ||
            string.IsNullOrWhiteSpace(form.Reason))
            return BadRequest(ModelState);

        var savedFiles = new List<WorkRequestAttachment>();
        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, ct);

        try
        {
            // 1. Kiểm tra lịch làm việc

            var schedule = await db.WorkSchedules
                .AsNoTracking()
                .SingleOrDefaultAsync(row =>
                    row.Id == form.WorkScheduleId &&
                    row.EmployeeId == employee.EmployeeID &&
                    !row.IsDayOff &&
                    row.Status == WorkScheduleStatus.Published,
                    ct);

            if (schedule is null)
                return NotFound();

            if (schedule.WorkDate != form.WorkDate)
                return BadRequest("Ngày công không hợp lệ.");

            // 2. Kiểm tra quyền gửi đơn

            var resource = new PermissionResource(
                employee.EmployeeID,
                schedule.BranchId,
                employee.DepartmentID);

            // 3. Kiểm tra khung giờ làm việc

            if (string.IsNullOrWhiteSpace(
                    schedule.Configuration))
                return BadRequest("Ca chưa có cấu hình.");

            var shift = ShiftRules.Read(
                schedule.Configuration);

            var periods = shift.Periods
                .OrderBy(period =>
                    ShiftRules.Interval(period).Start)
                .ToArray();

            if (form.PeriodIndex < 0 ||
                form.PeriodIndex >= periods.Length)
                return BadRequest("Khung ca không hợp lệ.");

            var period = periods[form.PeriodIndex];

            var (start, end) =
                ShiftRules.Interval(period);

            var origin = schedule.WorkDate
                .ToDateTime(TimeOnly.MinValue);

            var expectedStart = origin.AddMinutes(start);
            var expectedEnd = origin.AddMinutes(end);

            var vietnam = TimeSpan.FromHours(7);

            var now = DateTimeOffset.UtcNow
                .ToOffset(vietnam).DateTime;

            if (expectedEnd > now)
                return BadRequest(
                    "Chỉ giải trình sau khi kết thúc khung ca.");

            // 4. Chống gửi trùng đơn

            if (!await LockPeriod(schedule.Id, form.PeriodIndex, ct))
                return Conflict("Khung ca đang được xử lý. Vui lòng thử lại.");
            var exists = await Requests().AnyAsync(row =>
                row.EmployeeId == employee.EmployeeID &&
                row.AttendanceExplanation != null &&
                row.AttendanceExplanation.WorkScheduleId
                    == schedule.Id &&
                row.AttendanceExplanation.PeriodIndex
                    == form.PeriodIndex &&
                (row.Status == WorkRequestStatus.Pending ||
                 row.Status == WorkRequestStatus.Approved),
                ct);

            if (exists)
                return Conflict(
                    "Khung ca này đã có đơn giải trình.");

            // 5. Lấy kết quả chấm công thực tế

            var month = new DateOnly(
                schedule.WorkDate.Year,
                schedule.WorkDate.Month,
                1);

            var attendance = await report.BuildAsync(
                employee.EmployeeID, month, ct);

            if (!attendance.Shifts.TryGetValue(
                    schedule.WorkDate, out var dayShifts))
                return BadRequest(
                    "Không tìm thấy kết quả chấm công.");

            var shiftResult = dayShifts
                .FirstOrDefault(row =>
                    row.ScheduleId == schedule.Id);

            var periodResult = shiftResult?.Periods
                .FirstOrDefault(row =>
                    row.PeriodIndex == form.PeriodIndex);

            if (periodResult is null)
                return BadRequest(
                    "Không tìm thấy kết quả của khung ca.");

            var actionKind = AttendanceExplanationActions.For(periodResult);
            if (actionKind == AttendanceExplanationAction.None)
                return BadRequest(
                    "Khung ca đã chấm công đầy đủ và không có thời gian bất thường.");
            if (actionKind == AttendanceExplanationAction.MakeUpPunch &&
                form.Type is AttendanceExplanationType.LateArrival or AttendanceExplanationType.EarlyDeparture)
                return BadRequest("Khung ca thiếu lượt chấm công; hãy chọn chấm công bù.");

            // 6. Chuyển giờ đề nghị sang giờ Việt Nam

            DateTimeOffset? requestedIn =
                ToVietnamTime(form.RequestedCheckIn);

            DateTimeOffset? requestedOut =
                ToVietnamTime(form.RequestedCheckOut);

            var originalIn = periodResult.CheckIn;
            var originalOut = periodResult.CheckOut;

            // 7. Kiểm tra loại giải trình

            switch (form.Type)
            {
                case AttendanceExplanationType.MissingCheckIn:

                    if (originalIn.HasValue ||
                        !requestedIn.HasValue ||
                        requestedOut.HasValue)
                        return BadRequest(
                            "Kiểm tra lại giờ vào cần bổ sung.");

                    break;

                case AttendanceExplanationType.MissingCheckOut:

                    if (originalOut.HasValue ||
                        !requestedOut.HasValue ||
                        requestedIn.HasValue)
                        return BadRequest(
                            "Kiểm tra lại giờ ra cần bổ sung.");

                    break;

                case AttendanceExplanationType.MissingBoth:

                    if (originalIn.HasValue ||
                        originalOut.HasValue ||
                        !requestedIn.HasValue ||
                        !requestedOut.HasValue)
                        return BadRequest(
                            "Cần bổ sung cả giờ vào và giờ ra.");

                    break;

                case AttendanceExplanationType.LateArrival:

                    if (periodResult.LateMinutes
                        is not > 0)
                        return BadRequest(
                            "Khung ca không có đi muộn.");

                    if (requestedIn.HasValue ||
                        requestedOut.HasValue)
                        return BadRequest(
                            "Giải trình đi muộn không sửa giờ chấm công.");

                    break;

                case AttendanceExplanationType.EarlyDeparture:

                    if (periodResult.EarlyMinutes
                        is not > 0)
                        return BadRequest(
                            "Khung ca không có về sớm.");

                    if (requestedIn.HasValue ||
                        requestedOut.HasValue)
                        return BadRequest(
                            "Giải trình về sớm không sửa giờ chấm công.");

                    break;
            }

            // 8. Kiểm tra thời gian đề nghị

            var requiredStart =
                periodResult.RequiredStart ?? expectedStart;

            var requiredEnd =
                periodResult.RequiredEnd ?? expectedEnd;

            var earliestIn = ToVietnamTime(
                requiredStart.AddMinutes(
                    -shift.CheckInBefore));

            var latestIn = ToVietnamTime(
                requiredStart.AddMinutes(
                    shift.CheckInAfter));

            var earliestOut = ToVietnamTime(
                requiredEnd.AddMinutes(
                    -shift.CheckOutBefore));

            var latestOut = ToVietnamTime(
                requiredEnd.AddMinutes(
                    shift.CheckOutAfter));

            if (requestedIn.HasValue &&
                (requestedIn < earliestIn ||
                 requestedIn > latestIn ||
                 requestedIn > DateTimeOffset.UtcNow))
                return BadRequest(
                    "Giờ vào đề nghị nằm ngoài phạm vi cho phép.");

            if (requestedOut.HasValue &&
                (requestedOut < earliestOut ||
                 requestedOut > latestOut ||
                 requestedOut > DateTimeOffset.UtcNow))
                return BadRequest(
                    "Giờ ra đề nghị nằm ngoài phạm vi cho phép.");

            var effectiveIn = requestedIn ?? originalIn;
            var effectiveOut = requestedOut ?? originalOut;

            if (effectiveIn.HasValue &&
                effectiveOut.HasValue &&
                effectiveOut <= effectiveIn)
                return BadRequest(
                    "Giờ ra phải lớn hơn giờ vào.");

            var otherPunches = attendance.Shifts.Values.SelectMany(rows => rows)
                .SelectMany(row => row.Periods.Select(period => new { row.ScheduleId, Period = period }))
                .Where(row => row.ScheduleId != schedule.Id || row.Period.PeriodIndex != form.PeriodIndex)
                .SelectMany(row => new[] { row.Period.CheckIn, row.Period.CheckOut })
                .Where(value => value.HasValue).Select(value => value!.Value).ToHashSet();
            if (requestedIn.HasValue && otherPunches.Contains(requestedIn.Value) ||
                requestedOut.HasValue && otherPunches.Contains(requestedOut.Value))
                return BadRequest("Giờ đề nghị đã được sử dụng ở khung ca khác.");

            // File được lưu ngoài wwwroot; bản ghi file lưu cùng transaction với đơn.
            savedFiles = await attachmentService.SaveAsync(
                form.Attachments, User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);

            // 10. Tạo đơn giải trình

            var request = new WorkRequest
            {
                Kind =
                    WorkRequestKind.AttendanceExplanation,

                Status = WorkRequestStatus.Pending,

                EmployeeId = employee.EmployeeID,
                BranchId = schedule.BranchId,

                StartsAt = expectedStart,
                EndsAt = expectedEnd,

                Reason = form.Reason.Trim(),
                Attachments = savedFiles,

                CreatedAt = DateTimeOffset.UtcNow,

                AttendanceExplanation =
                    new AttendanceExplanation
                    {
                        WorkScheduleId = schedule.Id,
                        PeriodIndex = form.PeriodIndex,
                        WorkDate = schedule.WorkDate,

                        Type = form.Type,

                        ExpectedStart = expectedStart,
                        ExpectedEnd = expectedEnd,
                        ScheduleFingerprint = AttendanceExplanationFingerprint.Of(schedule.Configuration),

                        OriginalCheckIn = originalIn,
                        OriginalCheckOut = originalOut,

                        RequestedCheckIn = requestedIn,
                        RequestedCheckOut = requestedOut,

                        CreatedAt = DateTimeOffset.UtcNow
                    }
            };

            db.WorkRequests.Add(request);

            // 11. Lưu lịch sử gửi đơn

            db.WorkRequestHistory.Add(
                new WorkRequestHistory
                {
                    WorkRequest = request,

                    ActorId = User.FindFirstValue(
                        ClaimTypes.NameIdentifier)!,

                    Action = "Đã gửi giải trình",
                    Note = form.Reason.Trim(),

                    At = DateTimeOffset.UtcNow
                });

            await db.SaveChangesAsync(ct);
            if (configuration.GetValue<bool>($"ApprovalWorkflow:Enabled:{ApprovalRequestTypes.AttendanceExplanation}"))
            {

                var instance = await workflow.CreateInstanceAsync(ApprovalRequestTypes.AttendanceExplanation,
                    request.EmployeeId, request.BranchId, employee.DepartmentID, request.Id, null, ct);
                await NotifyWorkflowStep(request, instance, ct);
            }
            else await NotifyReviewers(request, User.FindFirstValue(ClaimTypes.NameIdentifier)!, employee.DepartmentID, ct);
            await db.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);

            TempData["Success"] =
                "Đã gửi đơn giải trình chấm công.";

            return this.RecordSaved(request.Id, RedirectToAction(
                nameof(Details), new { id = request.Id }));
        }
        catch (RequestRuleException error)
        {
            await transaction.RollbackAsync(ct);
            attachmentService.DeleteFiles(savedFiles);
            return Conflict(error.Message);
        }
        catch (ArgumentException error)
        {
            await transaction.RollbackAsync(ct);
            attachmentService.DeleteFiles(savedFiles);

            return BadRequest(error.Message);
        }
        catch (Microsoft.Data.SqlClient.SqlException error)
            when (error.Number is 1205 or 51030)
        {
            await transaction.RollbackAsync(ct);
            attachmentService.DeleteFiles(savedFiles);

            return Conflict(
                "Dữ liệu đang được cập nhật. Vui lòng thử lại.");
        }
        catch (DbUpdateException error)
            when (error.InnerException
                is Microsoft.Data.SqlClient.SqlException
            { Number: 1205 or 2601 or 2627 })
        {
            await transaction.RollbackAsync(ct);
            attachmentService.DeleteFiles(savedFiles);

            return Conflict(
                "Dữ liệu vừa thay đổi. Vui lòng kiểm tra lại.");
        }
        catch (DbUpdateException error)
        {
            await transaction.RollbackAsync(ct);
            attachmentService.DeleteFiles(savedFiles);
            logger.LogError(error, "Không thể lưu đơn giải trình chấm công.");
            return StatusCode(500, "Không thể lưu đơn. Vui lòng thử lại.");
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogError(error, "Không thể hoàn tất đơn giải trình chấm công.");
            // Trạng thái commit có thể không xác định; giữ file để đối chiếu bằng AuditAsync.
            return StatusCode(500, "Không thể hoàn tất đơn. Vui lòng kiểm tra lại trước khi gửi tiếp.");
        }
    }
    [HttpGet]
    public async Task<IActionResult> Review(
    WorkRequestStatus? status, string? keyword, int? branchId,
    DateOnly? fromDate, DateOnly? toDate, AttendanceExplanationType? type, int page = 1,
    CancellationToken ct = default)
    {
        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Forbid();

        if (page < 1 || page > 1_000_000 || keyword?.Length > 100 ||
            status.HasValue && !Enum.IsDefined(status.Value) ||
            type.HasValue && !Enum.IsDefined(type.Value) || fromDate > toDate)
            return BadRequest();

        var viewScope = await permissions.GetScopeAsync(
            userId, $"{Module}.View", ct);

        var approveScope = await permissions.GetScopeAsync(
            userId, $"{Module}.Approve", ct);

        var rejectScope = await permissions.GetScopeAsync(
            userId, $"{Module}.Reject", ct);

        var assignedIds = db.ApprovalInstances.AsNoTracking().Where(instance =>
                instance.RequestTypeCode == ApprovalRequestTypes.AttendanceExplanation &&
                instance.Status == ApprovalInstanceStatus.Pending &&
                instance.Steps.Any(step => step.StepOrder == instance.CurrentStep &&
                    step.Status == ApprovalStepStatus.Pending &&
                    step.Approvers.Any(person => person.UserId == userId)))
                .Select(instance => instance.WorkRequestId);
        var hasAssigned = (approveScope is not null || rejectScope is not null) &&

            await assignedIds.AnyAsync(ct);
        if ((viewScope is null || (approveScope is null && rejectScope is null)) && !hasAssigned)
            return Forbid();

        var query = viewScope is null
            ? Requests().AsNoTracking().Where(row => false)
            : Requests().AsNoTracking().Where(row => row.EmployeeId != viewScope.EmployeeId);

        if (viewScope is not null) query = LimitToScope(query, viewScope);
        var approvable = approveScope is null ? null : LimitToScope(query, approveScope);
        var rejectable = rejectScope is null ? null : LimitToScope(query, rejectScope);
        if (approvable is not null && rejectable is not null)
            query = query.Where(row => approvable.Select(item => item.Id).Contains(row.Id) ||
                rejectable.Select(item => item.Id).Contains(row.Id));
        else query = approvable ?? rejectable ?? query.Where(row => false);
        if (hasAssigned)
            query = query.Union(Requests().AsNoTracking().Where(row => assignedIds.Contains(row.Id)));

        ViewBag.Branches = await query.Select(row => new { row.BranchId, row.Branch.BranchName, row.Branch.SortOrder })
            .Distinct().OrderBy(row => row.SortOrder <= 0 ? int.MaxValue : row.SortOrder).ThenBy(row => row.BranchId)
            .Select(row => new SelectListItem(row.BranchName, row.BranchId.ToString()))
            .ToListAsync(ct);
        if (branchId.HasValue) query = query.Where(row => row.BranchId == branchId.Value);
        if (fromDate.HasValue) query = query.Where(row => row.AttendanceExplanation!.WorkDate >= fromDate.Value);
        if (toDate.HasValue) query = query.Where(row => row.AttendanceExplanation!.WorkDate <= toDate.Value);
        if (type.HasValue) query = query.Where(row => row.AttendanceExplanation!.Type == type.Value);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var search = keyword.Trim();
            query = query.Where(row => row.Employee.EmployeeCode.Contains(search) ||
                (row.Employee.LastName + " " + row.Employee.FirstName).Contains(search));
        }
        ViewBag.Counts = await query.GroupBy(row => row.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Status, row => row.Count, ct);

        if (status.HasValue) query = query.Where(row => row.Status == status.Value);
        var items = await query
            .OrderByDescending(row => row.CreatedAt)
            .Skip((page - 1) * 30).Take(30)
            .Include(row => row.Employee)
            .Include(row => row.Branch)
            .Include(row => row.AttendanceExplanation)
            .ToListAsync(ct);

        ViewBag.Status = status;
        ViewBag.Page = page;
        ViewBag.Keyword = keyword;
        ViewBag.BranchId = branchId;
        ViewBag.FromDate = fromDate;
        ViewBag.ToDate = toDate;
        ViewBag.Type = type;
        ViewBag.CanExport = await permissions.GetScopeAsync(userId, $"{Module}.Export", ct) is not null;

        return View(items);
    }

    private static IQueryable<WorkRequest> LimitToScope(IQueryable<WorkRequest> query,
        PermissionScopeSnapshot scope) => scope.Company ? query : query.Where(row =>
            scope.BranchIds.Contains(row.BranchId) ||
            row.Employee.DepartmentID.HasValue && scope.DepartmentIds.Contains(row.Employee.DepartmentID.Value) &&
                (scope.V2Scope == null || row.BranchId == scope.OwnBranchId) ||
            scope.Self && scope.EmployeeId == row.EmployeeId);

    [HttpGet]
    public async Task<IActionResult> Export(DateOnly? fromDate, DateOnly? toDate,
        int? branchId, int? departmentId, WorkRequestStatus? status,
        AttendanceExplanationType? type, CancellationToken ct)
    {
        if (fromDate > toDate || status.HasValue && !Enum.IsDefined(status.Value) ||
            type.HasValue && !Enum.IsDefined(type.Value)) return BadRequest();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Forbid();
        var view = await permissions.GetScopeAsync(userId, $"{Module}.View", ct);
        var export = await permissions.GetScopeAsync(userId, $"{Module}.Export", ct);
        if (view is null || export is null) return Forbid();
        var query = LimitToScope(LimitToScope(Requests().AsNoTracking(), view), export);
        if (branchId.HasValue) query = query.Where(row => row.BranchId == branchId.Value);
        if (departmentId.HasValue) query = query.Where(row => row.Employee.DepartmentID == departmentId.Value);
        if (fromDate.HasValue) query = query.Where(row => row.AttendanceExplanation!.WorkDate >= fromDate.Value);
        if (toDate.HasValue) query = query.Where(row => row.AttendanceExplanation!.WorkDate <= toDate.Value);
        if (status.HasValue) query = query.Where(row => row.Status == status.Value);
        if (type.HasValue) query = query.Where(row => row.AttendanceExplanation!.Type == type.Value);
        var rows = await query.OrderByDescending(row => row.Id).Take(5000)
            .Select(row => new { row.Id, row.Employee.EmployeeCode,
                Name = row.Employee.LastName + " " + row.Employee.FirstName,
                row.Branch.BranchName, row.Status, row.Reason,
                row.AttendanceExplanation!.WorkDate, row.AttendanceExplanation.PeriodIndex,
                row.AttendanceExplanation.Type }).ToListAsync(ct);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Giải trình chấm công");
        var headers = new[] { "Mã đơn", "Mã nhân viên", "Nhân viên", "Chi nhánh", "Ngày công", "Khung ca", "Loại", "Trạng thái", "Lý do" };
        for (var column = 0; column < headers.Length; column++) sheet.Cell(1, column + 1).Value = headers[column];
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index]; var number = index + 2;
            sheet.Cell(number, 1).Value = row.Id;
            sheet.Cell(number, 2).Value = row.EmployeeCode;
            sheet.Cell(number, 3).Value = row.Name;
            sheet.Cell(number, 4).Value = row.BranchName;
            sheet.Cell(number, 5).Value = row.WorkDate.ToString("dd/MM/yyyy");
            sheet.Cell(number, 6).Value = row.PeriodIndex + 1;
            sheet.Cell(number, 7).Value = row.Type.ToString();
            sheet.Cell(number, 8).Value = row.Status.ToString();
            sheet.Cell(number, 9).Value = row.Reason;
        }
        sheet.Columns().AdjustToContents();
        using var output = new MemoryStream(); workbook.SaveAs(output);
        return File(output.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "GiaiTrinhChamCong.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Details(
        int id,
        CancellationToken ct)
    {
        var item = await Requests()
            .AsNoTracking()
            .Include(row => row.AttendanceExplanation)
            .Include(row => row.Attachments)
            .Include(row => row.Employee)
            .Include(row => row.Branch)
            .SingleOrDefaultAsync(row => row.Id == id, ct);

        if (item is null)
            return NotFound();

        ViewBag.ApprovalTimeline = await workflow.TimelineForWorkRequestAsync(id, ct);

        var resource = new PermissionResource(
            item.EmployeeId,
            item.BranchId,
            item.Employee.DepartmentID);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var owner = await db.Users.AsNoTracking().AnyAsync(user =>
            user.Id == userId && user.isActive && user.EmployeeID == item.EmployeeId, ct);
        var assigned = await AssignedToCurrentStep(id, userId, ct);
        if (!owner && !await AssignedToCurrentStep(id, userId, ct, false) && !await permissions.AllowsAsync(
                $"{Module}.View", resource, ct))
            return Forbid();

        ViewData["AttendanceExplanationReview"] = !owner;
        ViewBag.IsOwner = owner;
        ViewBag.CanApprove = !owner && item.Status == WorkRequestStatus.Pending &&
            (assigned ? await permissions.GetScopeAsync(userId!, $"{Module}.Approve", ct) is not null :
                await permissions.AllowsAsync($"{Module}.Approve", resource, ct));
        ViewBag.CanReject = !owner && item.Status == WorkRequestStatus.Pending &&
            (assigned ? await permissions.GetScopeAsync(userId!, $"{Module}.Reject", ct) is not null :
                await permissions.AllowsAsync($"{Module}.Reject", resource, ct));

        ViewBag.History = await db.WorkRequestHistory
            .AsNoTracking()
            .Where(row => row.WorkRequestId == id)
            .OrderByDescending(row => row.Id)
            .ToListAsync(ct);

        return View(item);
    }

    private static DateTimeOffset? ToVietnamTime(
    DateTime? value)
    {
        if (!value.HasValue)
            return null;

        return new DateTimeOffset(
            DateTime.SpecifyKind(
                value.Value,
                DateTimeKind.Unspecified),
            TimeSpan.FromHours(7));
    }

    [HttpPost]
    public async Task<IActionResult> Decide(
    AttendanceExplanationDecisionForm form,
    CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Forbid();

        var action = form.ActionName
            .Trim()
            .ToLowerInvariant();

        var permissionCode = action switch
        {
            "approve" => $"{Module}.Approve",
            "reject" => $"{Module}.Reject",
            "cancel" => $"{Module}.Cancel",
            _ => null
        };

        if (permissionCode is null)
            return BadRequest("Thao tác không hợp lệ.");

        var note = form.Note?.Trim();

        if ((action == "reject" || action == "cancel") &&
            string.IsNullOrWhiteSpace(note))
            return BadRequest(
                "Vui lòng nhập lý do xử lý đơn.");

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                ct);

        try
        {
            // 1. Lấy đơn giải trình
            await workflow.LockRequestAsync(form.Id, null, ct);

            var request = await Requests()
                .Include(row => row.Employee)
                .Include(row => row.AttendanceExplanation)
                .SingleOrDefaultAsync(
                    row => row.Id == form.Id, ct);

            if (request?.AttendanceExplanation is null)
                return NotFound();



            var explanation =
                request.AttendanceExplanation;

            // 2. Kiểm tra tài khoản xử lý

            var actor = await db.Users
                .AsNoTracking()
                .SingleOrDefaultAsync(row =>
                    row.Id == userId &&
                    row.isActive, ct);

            if (actor is null)
                return Forbid();

            var isOwner =
                actor.EmployeeID == request.EmployeeId;

            var instance = await workflow.ForWorkRequestAsync(request.Id, ct);
            if (instance is not null)
            {
                var currentStep = instance.CurrentStep;
                if (action == "cancel")
                {
                    await workflow.CancelAsync(instance, userId, ct);
                    request.Status = WorkRequestStatus.Cancelled;
                }
                else
                {
                    await workflow.AdvanceAsync(instance, userId, action == "approve", note,
                        async () =>
                        {
                            var error = await finalApproval.ApplyAsync(request, explanation, form, note, ct);
                            if (error is not null) throw new RequestRuleException(error.Message);
                            request.Status = WorkRequestStatus.Approved;
                            explanation.ReviewNote = note;
                            explanation.ReviewedByUserId = userId;
                            explanation.ReviewedAt = DateTimeOffset.UtcNow;
                        },
                        () =>
                        {
                            request.Status = WorkRequestStatus.Rejected;
                            explanation.ReviewNote = note;
                            explanation.ReviewedByUserId = userId;
                            explanation.ReviewedAt = DateTimeOffset.UtcNow;
                            return Task.CompletedTask;
                        }, ct);
                }
                db.WorkRequestHistory.Add(new WorkRequestHistory
                {
                    WorkRequestId = request.Id, ActorId = userId,
                    Action = action == "cancel" ? "Đã hủy giải trình" :
                        instance.Status == ApprovalInstanceStatus.Pending ? $"Đã duyệt cấp {currentStep}" :
                        action == "approve" ? "Đã duyệt giải trình" : "Đã từ chối giải trình",
                    Note = note ?? string.Empty, At = DateTimeOffset.UtcNow
                });
                await CloseWorkflowStepNotifications(request.Id, currentStep, ct);
                if (instance.Status == ApprovalInstanceStatus.Pending)
                    await NotifyWorkflowStep(request, instance, ct);
                else if (action != "cancel") await NotifyOwner(request, note, ct);
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                TempData["Success"] = "Đã xử lý cấp duyệt.";
                return RedirectToAction(nameof(Details), new { id = request.Id });
            }

            // 3. Kiểm tra quyền

            var resource = new PermissionResource(
                request.EmployeeId,
                request.BranchId,
                request.Employee.DepartmentID);

            if (action != "cancel" &&
                (!await permissions.AllowsAsync($"{Module}.View", resource, ct) ||
                 !await permissions.AllowsAsync(permissionCode, resource, ct)))
                return Forbid();

            // Không được tự duyệt hoặc từ chối đơn

            if (isOwner && action != "cancel")
                return Forbid();

            // Chỉ chủ đơn được tự hủy

            if (action == "cancel" && !isOwner)
                return Forbid();

            // 4. Kiểm tra trạng thái

            if (request.Status !=
                WorkRequestStatus.Pending)
                return Conflict(
                    "Đơn này đã được xử lý.");

            var oldStatus = request.Status;

            // 5. Xử lý duyệt đơn

            if (action == "approve")
            {
                var validation = await finalApproval.ApplyAsync(request, explanation, form, note, ct);
                if (validation is not null)
                    return StatusCode(validation.StatusCode, validation.Message);
                request.Status = WorkRequestStatus.Approved;
            }
            else if (action == "reject")
            {
                request.Status =
                    WorkRequestStatus.Rejected;
            }
            else
            {
                request.Status =
                    WorkRequestStatus.Cancelled;
            }

            // 6. Lưu thông tin xử lý

            explanation.ReviewNote = note;
            explanation.ReviewedByUserId = userId;
            explanation.ReviewedAt =
                DateTimeOffset.UtcNow;

            // 7. Lưu lịch sử

            db.WorkRequestHistory.Add(
                new WorkRequestHistory
                {
                    WorkRequestId = request.Id,

                    ActorId = userId,

                    Action = action switch
                    {
                        "approve" => "Duyệt giải trình",
                        "reject" => "Từ chối giải trình",
                        _ => "Hủy giải trình"
                    },

                    Note = note ?? string.Empty,

                    At = DateTimeOffset.UtcNow,

                    Changes =
                        System.Text.Json.JsonSerializer.Serialize(
                            new
                            {
                                OldStatus = oldStatus.ToString(),

                                NewStatus =
                                    request.Status.ToString(),

                                explanation.ApprovedCheckIn,
                                explanation.ApprovedCheckOut,
                                explanation.ExcuseLateArrival,
                                explanation.ExcuseEarlyDeparture
                            })
                });

            await db.SaveChangesAsync(ct);

            await db.Notifications.Where(item => item.Target == NotificationTarget.AttendanceExplanation &&
                    item.ReferenceId == request.Id &&
                    item.EventKey == $"attendance-explanation:{request.Id}:submit")
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.ReadAtUtc, item => item.ReadAtUtc ?? DateTime.UtcNow)
                    .SetProperty(item => item.PushEligible, false), ct);
            if (action != "cancel") await NotifyOwner(request, note, ct);
            await db.SaveChangesAsync(ct);

            await transaction.CommitAsync(ct);

            TempData["Success"] =
                "Đã xử lý đơn giải trình.";

            return RedirectToAction(
                nameof(Details),
                new { id = request.Id });
        }
        catch (RequestRuleException error)
        {
            await transaction.RollbackAsync(ct);
            return Conflict(error.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);

            return Conflict(
                "Đơn vừa được người khác xử lý.");
        }
        catch (Microsoft.Data.SqlClient.SqlException error)
            when (error.Number is 1205 or 51030)
        {
            await transaction.RollbackAsync(ct);

            return Conflict(
                "Dữ liệu đang được cập nhật. Vui lòng thử lại.");
        }
        catch (DbUpdateException error)
            when (error.InnerException
                is Microsoft.Data.SqlClient.SqlException
            { Number: 1205 or 2601 or 2627 })
        {
            await transaction.RollbackAsync(ct);

            return Conflict(
                "Dữ liệu vừa thay đổi. Vui lòng thử lại.");
        }
    }
    [HttpGet]
    public async Task<IActionResult> Evidence(
    int id,
    CancellationToken ct)
    {
        var item = await Requests()
            .AsNoTracking()
            .Where(row => row.Id == id)
            .Select(row => new
            {
                row.Id,
                row.EmployeeId,
                row.BranchId,
                row.Employee.DepartmentID,
                row.EvidencePdf
            })
            .SingleOrDefaultAsync(ct);

        if (item is null)
            return NotFound();

        var resource = new PermissionResource(
            item.EmployeeId,
            item.BranchId,
            item.DepartmentID);

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var owner = await db.Users.AsNoTracking().AnyAsync(user =>
            user.Id == userId && user.isActive && user.EmployeeID == item.EmployeeId, ct);
        if (!owner && !await AssignedToCurrentStep(id, userId, ct, false) &&
            (!await permissions.AllowsAsync($"{Module}.View", resource, ct) ||
            !await permissions.AllowsAsync($"{Module}.Download", resource, ct)))
            return Forbid();

        if (item.EvidencePdf is null ||
            item.EvidencePdf.Length == 0)
            return NotFound();

        return File(
            item.EvidencePdf,
            "application/pdf",
            $"GiaiTrinh_{item.Id}.pdf");
    }

    [HttpGet]
    public async Task<IActionResult> Attachment(long id, bool download, CancellationToken ct)
    {
        var file = await db.WorkRequestAttachments.AsNoTracking()
            .Where(row => row.Id == id && row.WorkRequest.Kind == WorkRequestKind.AttendanceExplanation)
            .Select(row => new { row.FileName, row.StoragePath, row.ContentType,
                WorkRequestId = row.WorkRequestId,
                row.WorkRequest.EmployeeId, row.WorkRequest.BranchId,
                row.WorkRequest.Employee.DepartmentID })
            .SingleOrDefaultAsync(ct);
        if (file is null) return NotFound();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var owner = await db.Users.AsNoTracking().AnyAsync(user =>
            user.Id == userId && user.isActive && user.EmployeeID == file.EmployeeId, ct);
        var resource = new PermissionResource(file.EmployeeId, file.BranchId, file.DepartmentID);
        if (!owner && !await AssignedToCurrentStep(file.WorkRequestId, userId, ct, false) &&
            (!await permissions.AllowsAsync($"{Module}.View", resource, ct) ||
            !await permissions.AllowsAsync($"{Module}.Download", resource, ct))) return Forbid();

        var stream = attachmentService.OpenRead(file.StoragePath);
        if (stream is null) return NotFound();
        var safeContentType = Path.GetExtension(file.FileName).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };
        Response.Headers.XContentTypeOptions = "nosniff";
        if (safeContentType == "application/octet-stream") download = true;
        return download ? File(stream, safeContentType, file.FileName)
            : File(stream, safeContentType);
    }
}
