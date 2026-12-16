using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed record ApprovalWorkflowSelection(IReadOnlyList<int> Level1, IReadOnlyList<int> Level2);

public sealed partial class ApprovalWorkflowService(ApplicationDbContext db, PermissionService permissions)
{
    public async Task<bool> CanReviewAsync(string userId, ApprovalRequestTypeDefinition type, CancellationToken ct, int? branchId = null)
    {
        if (await permissions.GetScopeAsync(userId, type.ViewPermission, ct) is null) return false;
        if (await permissions.GetScopeAsync(userId, type.ApprovePermission, ct) is null &&
            await permissions.GetScopeAsync(userId, type.RejectPermission, ct) is null) return false;
        if (type.Code == ApprovalRequestTypes.WorkSchedule && branchId.HasValue &&
            (!await permissions.AllowsAsync(userId, type.ViewPermission, new(BranchId: branchId), ct) ||
             !await permissions.AllowsAsync(userId, type.ApprovePermission, new(BranchId: branchId), ct))) return false;
        var download = type.ViewPermission[..^5] + ".Download";
        return AuthorizationV2.PermissionCatalogV2.Find(download) is null ||
            await permissions.GetScopeAsync(userId, download, ct) is not null;
    }
    public Task LockRequestAsync(int? workRequestId, int? profileRequestId, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) throw new InvalidOperationException("Cần transaction trước khi khóa đơn.");
        var resource = workRequestId.HasValue ? $"work-request:{workRequestId}" : $"profile-change:{profileRequestId}";
        return db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 51030, 'Không thể khóa đơn để xử lý.', 1;", ct);
    }
    public static readonly string MissingConfiguration =
        "Cơ sở của bạn chưa được thiết lập quy trình duyệt cho loại đơn này. Vui lòng liên hệ bộ phận quản trị hoặc HCNS.";

    public async Task<ApprovalWorkflow?> ResolveAsync(int branchId, int employeeId, string requestType, CancellationToken ct)
    {
        if (requestType is ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule)
            return await db.ApprovalWorkflows.AsNoTracking().Include(row => row.Steps).ThenInclude(row => row.Approvers)
                .SingleOrDefaultAsync(row => row.IsActive && row.BranchId == branchId && row.EmployeeId == null &&
                    row.DepartmentId == null && row.RequestTypeCode == requestType, ct);
        var departmentId = await db.Employees.AsNoTracking().Where(row => row.EmployeeID == employeeId && row.BranchID == branchId)
            .Select(row => row.DepartmentID).SingleOrDefaultAsync(ct);
        return await db.ApprovalWorkflows.AsNoTracking().Include(row => row.Steps).ThenInclude(row => row.Approvers)
            .Where(row => row.IsActive && row.BranchId == branchId && row.RequestTypeCode == requestType &&
                (row.EmployeeId == employeeId || row.EmployeeId == null && (row.DepartmentId == null || row.DepartmentId == departmentId)))
            .OrderByDescending(row => row.EmployeeId != null).ThenByDescending(row => row.DepartmentId != null).FirstOrDefaultAsync(ct);
    }

    public Task<ApprovalInstance?> ForWorkRequestAsync(int requestId, CancellationToken ct) =>
        db.ApprovalInstances.Include(row => row.Steps).ThenInclude(row => row.Approvers)
            .SingleOrDefaultAsync(row => row.WorkRequestId == requestId, ct);

    public Task<ApprovalInstance?> ForEmployeeChangeRequestAsync(int requestId, CancellationToken ct) =>
        db.ApprovalInstances.Include(row => row.Steps).ThenInclude(row => row.Approvers)
            .SingleOrDefaultAsync(row => row.EmployeeChangeRequestId == requestId, ct);

    public Task<ApprovalInstance?> TimelineForWorkRequestAsync(int requestId, CancellationToken ct) =>
        db.ApprovalInstances.AsNoTracking().Include(row => row.ActionLogs).Include(row => row.Steps)
            .ThenInclude(row => row.Approvers).ThenInclude(row => row.Employee)
            .SingleOrDefaultAsync(row => row.WorkRequestId == requestId, ct);

    public Task<ApprovalInstance?> TimelineForEmployeeChangeRequestAsync(int requestId, CancellationToken ct) =>
        db.ApprovalInstances.AsNoTracking().Include(row => row.ActionLogs).Include(row => row.Steps)
            .ThenInclude(row => row.Approvers).ThenInclude(row => row.Employee)
            .SingleOrDefaultAsync(row => row.EmployeeChangeRequestId == requestId, ct);

    public async Task ReassignAsync(ApprovalInstance instance, int oldEmployeeId, int newEmployeeId,
        string actorUserId, string reason, CancellationToken ct)
    {
        if (instance.RequestTypeCode is ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule)
            throw new RequestRuleException("Bảng công dùng snapshot người duyệt. Thu hồi và gửi phiên bản mới nếu phải đổi người duyệt.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 300)
            throw new RequestRuleException("Nhập lý do chuyển người duyệt (tối đa 300 ký tự).");
        if (instance.Status != ApprovalInstanceStatus.Pending || newEmployeeId == instance.RequesterEmployeeId || oldEmployeeId == newEmployeeId)
            throw new RequestRuleException("Không thể chuyển người duyệt cho đơn này.");
        var step = instance.Steps.Single(row => row.StepOrder == instance.CurrentStep &&
            row.Status == ApprovalStepStatus.Pending);
        var old = step.Approvers.SingleOrDefault(row => row.EmployeeId == oldEmployeeId)
            ?? throw new RequestRuleException("Người duyệt cũ không thuộc cấp đang chờ.");
        if (instance.Steps.SelectMany(row => row.Approvers).Any(row => row.EmployeeId == newEmployeeId))
            throw new RequestRuleException("Người duyệt mới đã thuộc snapshot của đơn.");
        var replacement = await db.Users.AsNoTracking().Where(row => row.EmployeeID == newEmployeeId &&
                row.isActive && (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow) &&
                row.Employee != null && row.Employee.isActive)
            .Select(row => new { row.Id, row.EmployeeID }).ToListAsync(ct);
        if (replacement.Count != 1)
            throw new RequestRuleException("Người duyệt mới cần một tài khoản đang hoạt động.");
        var definition = ApprovalRequestTypes.Find(instance.RequestTypeCode)
            ?? throw new RequestRuleException("Loại đơn không hợp lệ.");
        if (!await CanReviewAsync(replacement[0].Id, definition, ct))
            throw new RequestRuleException("Người duyệt mới cần quyền xem, xử lý và tải minh chứng của loại đơn.");
        var actor = await db.Users.AsNoTracking().Where(row => row.Id == actorUserId && row.isActive &&
                (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow))
            .Select(row => new { row.EmployeeID }).SingleOrDefaultAsync(ct);
        if (actor is null || !await permissions.AllowsAsync(actorUserId, "ApprovalWorkflows.Reassign",
                new PermissionResource(BranchId: instance.BranchId, DepartmentId: instance.DepartmentId), ct))
            throw new RequestRuleException("Tài khoản không có quyền chuyển người duyệt trong phạm vi đơn.");
        var before = new { old.EmployeeId, old.UserId };
        old.EmployeeId = newEmployeeId;
        old.UserId = replacement[0].Id;
        db.Entry(instance).Property(row => row.Status).IsModified = true;
        var change = JsonSerializer.Serialize(new { Before = before,
            After = new { old.EmployeeId, old.UserId }, Reason = reason.Trim() });
        db.ApprovalActionLogs.Add(new ApprovalActionLog
        {
            Instance = instance, StepOrder = step.StepOrder, Action = "Reassign",
            ActorUserId = actorUserId, ActorEmployeeId = actor.EmployeeID,
            PreviousStatus = instance.Status, NewStatus = instance.Status,
            Note = change.Length <= 500 ? change : reason.Trim(), CreatedAt = DateTimeOffset.UtcNow
        });
        db.AuditLogs.Add(new AuditLog
        {
            EmployeeID = instance.RequesterEmployeeId, UserID = actorUserId,
            EntityName = nameof(ApprovalInstance), EntityID = instance.Id.ToString(),
            Action = "Reassign", OldValues = JsonSerializer.Serialize(before),
            NewValues = JsonSerializer.Serialize(new { old.EmployeeId, old.UserId }),
            Description = reason.Trim()
        });
    }

    public async Task CancelAsync(ApprovalInstance instance, string actorUserId, CancellationToken ct)
    {
        if (instance.Status != ApprovalInstanceStatus.Pending)
            throw new RequestRuleException("Đơn đã được xử lý.");
        var actor = await db.Users.AsNoTracking().Where(row => row.Id == actorUserId && row.isActive)
            .Select(row => row.EmployeeID).SingleOrDefaultAsync(ct);
        if (actor != instance.RequesterEmployeeId)
            throw new RequestRuleException("Chỉ người gửi đơn được hủy đơn đang chờ duyệt.");
        var now = DateTimeOffset.UtcNow;
        var step = instance.Steps.Single(row => row.StepOrder == instance.CurrentStep);
        step.Status = ApprovalStepStatus.Skipped;
        step.CompletedAt = now;
        foreach (var waiting in instance.Steps.Where(row => row.Status == ApprovalStepStatus.Waiting))
            waiting.Status = ApprovalStepStatus.Skipped;
        instance.Status = ApprovalInstanceStatus.Cancelled;
        instance.CompletedAt = now;
        db.ApprovalActionLogs.Add(new ApprovalActionLog
        {
            Instance = instance, StepOrder = step.StepOrder, Action = "Cancel",
            ActorUserId = actorUserId, ActorEmployeeId = actor.Value,
            PreviousStatus = ApprovalInstanceStatus.Pending, NewStatus = ApprovalInstanceStatus.Cancelled,
            CreatedAt = now
        });
    }

    /// <summary>Caller owns the transaction and applies final business changes inside it.</summary>
    public async Task<bool> AdvanceAsync(ApprovalInstance instance, string actorUserId, bool approve,
        string? note, Func<Task> onFinalApproval, Func<Task> onReject, CancellationToken ct)
    {
        if (instance.Status != ApprovalInstanceStatus.Pending)
            throw new RequestRuleException("Đơn đã được xử lý.");
        if (!approve && string.IsNullOrWhiteSpace(note))
            throw new RequestRuleException("Vui lòng nhập lý do từ chối.");
        if (note?.Length > 500) throw new RequestRuleException("Ý kiến không được vượt quá 500 ký tự.");
        var actor = await db.Users.AsNoTracking().Where(row => row.Id == actorUserId && row.isActive &&
                (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow) &&
                row.Employee != null && row.Employee.isActive)
            .Select(row => row.EmployeeID).SingleOrDefaultAsync(ct);
        var closing = instance.RequestTypeCode is ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule;
        if (actor is null || actor == instance.RequesterEmployeeId)
            throw new RequestRuleException("Bạn không được xử lý đơn của chính mình.");
        if (approve && (instance.TotalSteps != 2 || !instance.Steps.Any(s => s.StepOrder == 2 &&
                s.Approvers.Any(a => a.EmployeeId != instance.RequesterEmployeeId))))
            throw new RequestRuleException("Đơn đang dùng quy trình cũ chưa có người duyệt cấp 2. Cần hủy và gửi lại theo cấu hình mới.");
        if (closing && instance.CurrentStep == 2 && instance.Steps.Any(step => step.StepOrder == 1 && step.ProcessedByEmployeeId == actor))
            throw new RequestRuleException("Người đã duyệt cấp 1 không được xử lý cấp 2 của cùng phiên bản.");
        var definition = ApprovalRequestTypes.Find(instance.RequestTypeCode)
            ?? throw new RequestRuleException("Loại đơn chưa được đăng ký.");
        var permission = approve ? definition.ApprovePermission : definition.RejectPermission;
        if (await permissions.GetScopeAsync(actorUserId, permission, ct) is null)
            throw new RequestRuleException("Tài khoản không còn quyền xử lý loại đơn này.");
        var step = instance.Steps.SingleOrDefault(row => row.StepOrder == instance.CurrentStep &&
            row.Status == ApprovalStepStatus.Pending);
        if (step is null || !step.Approvers.Any(row => row.EmployeeId == actor && row.UserId == actorUserId))
            throw new RequestRuleException("Bạn không được phân công ở cấp duyệt hiện tại.");
        var now = DateTimeOffset.UtcNow;
        var previous = instance.Status;
        step.Status = approve ? ApprovalStepStatus.Approved : ApprovalStepStatus.Rejected;
        step.CompletedAt = now;
        step.ProcessedByUserId = actorUserId;
        step.ProcessedByEmployeeId = actor;
        step.ReviewNote = note?.Trim();
        if (!approve)
        {
            await onReject();
            instance.Status = ApprovalInstanceStatus.Rejected;
            instance.CompletedAt = now;
            foreach (var waiting in instance.Steps.Where(row => row.Status == ApprovalStepStatus.Waiting))
                waiting.Status = ApprovalStepStatus.Skipped;
        }
        else if (instance.CurrentStep == instance.TotalSteps)
        {
            await onFinalApproval();
            instance.Status = ApprovalInstanceStatus.Approved;
            instance.CompletedAt = now;
        }
        else
        {
            instance.CurrentStep++;
            var next = instance.Steps.Single(row => row.StepOrder == instance.CurrentStep);
            next.Status = ApprovalStepStatus.Pending;
            next.ActivatedAt = now;
        }
        db.ApprovalActionLogs.Add(new ApprovalActionLog
        {
            Instance = instance, StepOrder = step.StepOrder, Action = approve ? "Approve" : "Reject",
            ActorUserId = actorUserId, ActorEmployeeId = actor.Value,
            PreviousStatus = previous, NewStatus = instance.Status,
            Note = note?.Trim(), CreatedAt = now
        });
        return instance.Status == ApprovalInstanceStatus.Approved;
    }

    public Task<Dictionary<int, string>> ValidateApproversAsync(string requestType,
        int requesterEmployeeId, ApprovalWorkflowSelection selection, CancellationToken ct, int? branchId = null)
        => ValidateApproversCoreAsync(requestType, requesterEmployeeId, selection, ct, branchId, true);

    private async Task<Dictionary<int, string>> ValidateApproversCoreAsync(string requestType,
        int requesterEmployeeId, ApprovalWorkflowSelection selection, CancellationToken ct, int? branchId, bool requirePermissions)
    {
        var definition = ApprovalRequestTypes.Find(requestType)
            ?? throw new RequestRuleException("Loại đơn chưa được đăng ký.");
        if (selection.Level2.Count == 0)
            throw new RequestRuleException("Cấp 2 bắt buộc phải có người duyệt. Có thể để trống cấp 1 để chuyển thẳng cấp 2.");
        if (requestType == ApprovalRequestTypes.Payroll && selection.Level1.Count == 0)
            throw new RequestRuleException("Bảng lương bắt buộc cấu hình đủ hai cấp duyệt độc lập.");
        var all = selection.Level1.Concat(selection.Level2).ToArray();
        if (all.Length != all.Distinct().Count())
            throw new RequestRuleException("Một người chỉ được xuất hiện một lần trong quy trình.");
        var users = await db.Users.AsNoTracking()
            .Where(row => row.EmployeeID.HasValue && all.Contains(row.EmployeeID.Value) && row.isActive &&
                (row.LockoutEnd == null || row.LockoutEnd <= DateTimeOffset.UtcNow) &&
                row.Employee != null && row.Employee.isActive)
            .Select(row => new { row.EmployeeID, row.Id }).ToListAsync(ct);
        var result = new Dictionary<int, string>();
        foreach (var id in all)
        {
            if (id == requesterEmployeeId && (selection.Level2.Contains(id) || requestType == ApprovalRequestTypes.Payroll)) continue;
            var matches = users.Where(row => row.EmployeeID == id).ToArray();
            if (matches.Length != 1)
                throw new RequestRuleException($"Nhân viên #{id} cần đúng một tài khoản đang hoạt động.");
            if (requirePermissions && !await CanReviewAsync(matches[0].Id, definition, ct, branchId))
                throw new RequestRuleException($"Nhân viên #{id} cần quyền xem, xử lý và tải minh chứng của loại đơn.");
            result[id] = matches[0].Id;
        }
        if (selection.Level1.Count > 0 && !selection.Level1.Any(result.ContainsKey) || !selection.Level2.Any(result.ContainsKey))
            throw new RequestRuleException("Đơn không còn người duyệt hợp lệ ở một cấp. Hãy cấu hình người thay thế.");
        return result;
    }

    public async Task<ApprovalInstance> CreateInstanceAsync(string requestType, int requesterEmployeeId,
        int branchId, int? departmentId, int? workRequestId, int? employeeChangeRequestId, CancellationToken ct,
        long? attendanceClosingVersionId = null, long? payrollBatchVersionId = null, long? scheduleReviewId = null)
    {
        var workflow = await ResolveAsync(branchId, requesterEmployeeId, requestType, ct)
            ?? throw new RequestRuleException(MissingConfiguration);
        var first = workflow.Steps.SingleOrDefault(row => row.StepOrder == 1);
        var second = workflow.Steps.SingleOrDefault(row => row.StepOrder == 2);
        var selection = new ApprovalWorkflowSelection(first?.Approvers.Select(row => row.EmployeeId).ToArray() ?? [],
            second?.Approvers.Select(row => row.EmployeeId).ToArray() ?? []);
        var users = await ValidateApproversAsync(requestType, requesterEmployeeId, selection, ct, branchId);
        var requesterUserId = await db.Users.AsNoTracking().Where(u => u.EmployeeID == requesterEmployeeId && u.isActive)
            .Select(u => u.Id).SingleOrDefaultAsync(ct) ?? throw new RequestRuleException("Người gửi cần một tài khoản đang hoạt động.");
        var instance = BuildSnapshot(workflow, requesterEmployeeId, requesterUserId, users, DateTimeOffset.UtcNow);
        instance.WorkRequestId = workRequestId;
        instance.EmployeeChangeRequestId = employeeChangeRequestId;
        instance.AttendanceClosingVersionId = attendanceClosingVersionId;
        instance.PayrollBatchVersionId = payrollBatchVersionId;
        instance.ScheduleReviewId = scheduleReviewId;
        instance.DepartmentId = departmentId;
        db.ApprovalInstances.Add(instance);
        return instance;
    }

    internal static ApprovalInstance BuildSnapshot(ApprovalWorkflow workflow, int requesterEmployeeId, string requesterUserId,
        IReadOnlyDictionary<int, string> users, DateTimeOffset now)
    {
        var first = workflow.Steps.SingleOrDefault(s => s.StepOrder == 1);
        var second = workflow.Steps.SingleOrDefault(s => s.StepOrder == 2);
        if (second is null || !second.Approvers.Any(a => a.EmployeeId != requesterEmployeeId && users.ContainsKey(a.EmployeeId)))
            throw new RequestRuleException("Cấp 2 phải có người duyệt hợp lệ khác người gửi.");
        var payroll = workflow.RequestTypeCode == ApprovalRequestTypes.Payroll;
        if (payroll && (first is null || !first.Approvers.Any(a => a.EmployeeId != requesterEmployeeId && users.ContainsKey(a.EmployeeId))))
            throw new RequestRuleException("Bảng lương phải có người duyệt cấp 1 hợp lệ khác người gửi.");
        var skipFirst = !payroll && (first is null || first.Approvers.Count == 0 || first.Approvers.Any(a => a.EmployeeId == requesterEmployeeId));
        var reason = first is null || first.Approvers.Count == 0
            ? "Bỏ qua cấp 1 vì không cấu hình người duyệt cấp 1. Chuyển duyệt cấp 2."
            : "Bỏ qua cấp 1 vì người gửi được phân công duyệt cấp 1. Chuyển duyệt cấp 2.";
        var instance = new ApprovalInstance
        {
            WorkflowId = workflow.Id, RequestTypeCode = workflow.RequestTypeCode,
            RequesterEmployeeId = requesterEmployeeId, BranchId = workflow.BranchId,
            TotalSteps = 2, CurrentStep = (byte)(skipFirst ? 2 : 1), CreatedAt = now,
            Steps = new[] { first ?? new ApprovalWorkflowStep { StepOrder = 1 }, second }.Select(row => new ApprovalInstanceStep
            {
                StepOrder = row.StepOrder,
                Status = row.StepOrder == 1 && skipFirst ? ApprovalStepStatus.Skipped : row.StepOrder == (skipFirst ? 2 : 1) ? ApprovalStepStatus.Pending : ApprovalStepStatus.Waiting,
                ActivatedAt = row.StepOrder == 1 || skipFirst ? now : null,
                CompletedAt = row.StepOrder == 1 && skipFirst ? now : null,
                ReviewNote = row.StepOrder == 1 && skipFirst ? reason : null,
                Approvers = row.Approvers.Where(approver => users.ContainsKey(approver.EmployeeId) &&
                        ((!payroll && row.StepOrder != 2) || approver.EmployeeId != requesterEmployeeId))
                    .Select(approver => new ApprovalInstanceApprover
                    {
                        EmployeeId = approver.EmployeeId, UserId = users[approver.EmployeeId]
                    }).ToList()
            }).ToList()
        };
        if (skipFirst) instance.ActionLogs.Add(new ApprovalActionLog
        {
            StepOrder = 1, Action = "SkipLevel1", ActorUserId = requesterUserId,
            ActorEmployeeId = requesterEmployeeId, PreviousStatus = ApprovalInstanceStatus.Pending,
            NewStatus = ApprovalInstanceStatus.Pending, Note = reason, CreatedAt = now
        });
        return instance;
    }

    private async Task<ApprovalWorkflow> SaveConfigurationCoreAsync(int branchId, int? employeeId, string requestType,
        ApprovalWorkflowSelection selection, string actorUserId, CancellationToken ct, int? departmentId = null)
    {
        await LockConfigurationAsync(branchId, ct);
        if (requestType is ApprovalRequestTypes.AttendanceClosing or ApprovalRequestTypes.Payroll or ApprovalRequestTypes.WorkSchedule && (employeeId.HasValue || departmentId.HasValue))
            throw new RequestRuleException("Loại yêu cầu này chỉ sử dụng cấu hình chung của chi nhánh.");
        if (employeeId.HasValue && departmentId.HasValue)
            throw new RequestRuleException("Chỉ chọn nhân viên hoặc phòng ban cho một cấu hình.");
        if (departmentId.HasValue && !await db.Departments.AnyAsync(row => row.DepartmentId == departmentId, ct))
            throw new RequestRuleException("Không tìm thấy phòng ban.");
        if (!await db.Branches.AnyAsync(row => row.BranchId == branchId, ct))
            throw new RequestRuleException("Không tìm thấy cơ sở.");
        if (employeeId.HasValue && !await db.Employees.AnyAsync(row => row.EmployeeID == employeeId && row.BranchID == branchId, ct))
            throw new RequestRuleException("Nhân viên không thuộc cơ sở này.");
        await ValidateApproversCoreAsync(requestType, employeeId ?? -1, selection, ct, branchId, false);
        var existing = await db.ApprovalWorkflows.Include(row => row.Steps).ThenInclude(row => row.Approvers)
            .SingleOrDefaultAsync(row => row.BranchId == branchId && row.EmployeeId == employeeId && row.DepartmentId == departmentId &&
                row.RequestTypeCode == requestType && row.IsActive, ct);
        var now = DateTimeOffset.UtcNow;
        var affected = (existing?.Steps.SelectMany(step => step.Approvers).Select(person => person.EmployeeId) ?? [])
            .Concat(selection.Level1).Concat(selection.Level2).Distinct().ToArray();
        var before = existing is null ? null : JsonSerializer.Serialize(existing.Steps
            .OrderBy(row => row.StepOrder).Select(row => new { row.StepOrder,
                Approvers = row.Approvers.Select(person => person.EmployeeId).OrderBy(id => id).ToArray() }));
        if (existing is null)
        {
            existing = new ApprovalWorkflow
            {
                BranchId = branchId, EmployeeId = employeeId, DepartmentId = departmentId, RequestTypeCode = requestType,
                CreatedAt = now, CreatedBy = actorUserId
            };
            db.ApprovalWorkflows.Add(existing);
        }
        foreach (var step in existing.Steps)
            db.Set<ApprovalWorkflowApprover>().RemoveRange(step.Approvers);
        db.Set<ApprovalWorkflowStep>().RemoveRange(existing.Steps);
        existing.Steps = new List<ApprovalWorkflowStep>
        {
            new() { StepOrder = 1, Approvers = selection.Level1.Select(id => new ApprovalWorkflowApprover { EmployeeId = id }).ToList() }
        };
        if (selection.Level2.Count > 0)
            existing.Steps.Add(new ApprovalWorkflowStep
            {
                StepOrder = 2, Approvers = selection.Level2.Select(id => new ApprovalWorkflowApprover { EmployeeId = id }).ToList()
            });
        existing.UpdatedAt = now;
        existing.UpdatedBy = actorUserId;
        db.AuditLogs.Add(new AuditLog
        {
            EmployeeID = employeeId, UserID = actorUserId, EntityName = nameof(ApprovalWorkflow),
            EntityID = $"{branchId}:{requestType}:{employeeId?.ToString() ?? (departmentId.HasValue ? "department-" + departmentId : "default")}",
            Action = before is null ? "Create" : "Update", OldValues = before,
            NewValues = JsonSerializer.Serialize(selection), Description = "Cấu hình quy trình duyệt"
        });
        await db.SaveChangesAsync(ct);
        await SynchronizeReviewerAuthorizationAsync(actorUserId, requestType, affected, ct);
        await ValidateApproversAsync(requestType, employeeId ?? -1, selection, ct, branchId);
        return existing;
    }

    private async Task ResetConfigurationCoreAsync(int branchId, int employeeId, string requestType,
        string actorUserId, CancellationToken ct, int? departmentId = null)
    {
        await LockConfigurationAsync(branchId, ct);
        var workflow = await db.ApprovalWorkflows.Include(row => row.Steps).ThenInclude(step => step.Approvers).SingleOrDefaultAsync(row => row.BranchId == branchId &&
            row.EmployeeId == (departmentId.HasValue ? null : (int?)employeeId) && row.DepartmentId == departmentId &&
            row.RequestTypeCode == requestType && row.IsActive, ct);
        if (workflow is null) return;
        var oldValue = JsonSerializer.Serialize(new { workflow.IsActive, workflow.RequestTypeCode });
        workflow.IsActive = false;
        workflow.UpdatedAt = DateTimeOffset.UtcNow;
        workflow.UpdatedBy = actorUserId;
        db.AuditLogs.Add(new AuditLog
        {
            EmployeeID = departmentId.HasValue ? null : employeeId, UserID = actorUserId, EntityName = nameof(ApprovalWorkflow),
            EntityID = workflow.Id.ToString(), Action = "Update",
            OldValues = oldValue,
            NewValues = JsonSerializer.Serialize(new { IsActive = false }),
            Description = "Khôi phục cấu hình mặc định cơ sở"
        });
        await db.SaveChangesAsync(ct);
        await SynchronizeReviewerAuthorizationAsync(actorUserId, requestType,
            workflow.Steps.SelectMany(step => step.Approvers).Select(person => person.EmployeeId).Distinct().ToArray(), ct);
    }

    public async Task<bool> IsAssignedAsync(long instanceId, string userId, CancellationToken ct) =>
        await db.ApprovalInstances.AsNoTracking().AnyAsync(row => row.Id == instanceId &&
            row.Status == ApprovalInstanceStatus.Pending && row.RequesterEmployeeId !=
                db.Users.Where(user => user.Id == userId).Select(user => user.EmployeeID).FirstOrDefault() &&
            row.Steps.Any(step => step.StepOrder == row.CurrentStep && step.Status == ApprovalStepStatus.Pending &&
                step.Approvers.Any(approver => approver.UserId == userId)), ct);

    private Task LockConfigurationAsync(int branchId, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null) return Task.CompletedTask;
        var resource = $"approval-configuration:{branchId}";
        return db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000; IF @result < 0 THROW 51030, 'Không thể khóa cấu hình để xử lý.', 1;", ct);
    }
}
