using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using static NhatTanHRM.Services.AttendanceClosingProjection;

namespace NhatTanHRM.Services;

public sealed partial class AttendanceClosingService(ApplicationDbContext db, PermissionService permissions,
    PersonalAttendanceReport report, ApprovalWorkflowService workflow)
{
    private readonly Dictionary<string, PermissionScopeSnapshot?> scopes = new();
    public static DateOnly Month(int year, int month) => year is >= 1901 and <= 9997 && month is >= 1 and <= 12
        ? new(year, month, 1) : throw new RequestRuleException("Tháng hoặc năm không hợp lệ.");
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;
    private static DateTime LocalNow => Now.ToOffset(TimeSpan.FromHours(7)).DateTime;
    private async Task<bool> Can(string user, string action, int branch, CancellationToken ct)
    {
        var key = user + ":" + action;
        if (!scopes.TryGetValue(key, out var scope)) scopes[key] = scope = await permissions.GetScopeAsync(user, "AttendanceClosing." + action, ct);
        return scope?.Allows(scope.EmployeeId, branch, null) == true;
    }
    public async Task Require(string user, string action, int branch, CancellationToken ct)
    {
        if (!await Can(user, "View", branch, ct) || !await Can(user, action, branch, ct))
            throw new UnauthorizedAccessException("Không có quyền trong phạm vi chi nhánh này.");
    }
    public async Task<AttendanceClosingPage> PageAsync(string user, DateOnly month, int? branch, string? status, CancellationToken ct)
    {
        using var metadata = db.SuspendAuthorizationScopeV2();
        var all = await db.Branches.AsNoTracking().InDisplayOrder()
            .Select(b => new ManagedAttendanceBranch(b.BranchId, b.BranchName)).ToListAsync(ct);
        var allowed = new List<ManagedAttendanceBranch>();
        foreach (var item in all) if (await Can(user, "View", item.Id, ct)) allowed.Add(item);
        if (branch.HasValue && allowed.All(b => b.Id != branch)) throw new UnauthorizedAccessException();
        if (allowed.Count == 0) throw new UnauthorizedAccessException();
        var ids = allowed.Where(b => !branch.HasValue || b.Id == branch).Select(b => b.Id).ToArray();
        var periods = await db.AttendanceClosingPeriods.AsNoTracking().Where(p => p.Month == month && ids.Contains(p.BranchId)).ToListAsync(ct);
        var periodIds = periods.Select(p => p.Id).ToArray();
        var versions = await db.AttendanceClosingVersions.AsNoTracking().Where(v => periodIds.Contains(v.PeriodId))
            .Select(v => new { v.Id, v.PeriodId, v.Number }).ToListAsync(ct);
        var selectedVersionIds = periods.Where(p => !Editable(p.Status)).Select(p => versions.SingleOrDefault(v => v.PeriodId == p.Id && v.Number == p.LatestVersion)?.Id).OfType<long>().ToArray();
        var resultRows = await db.AttendanceClosingResults.AsNoTracking().Where(r => periodIds.Contains(r.PeriodId) &&
            (r.VersionId == null || selectedVersionIds.Contains(r.VersionId.Value)))
            .Select(r => new { r.PeriodId, r.VersionId, r.EmployeeId, r.EmployeeCode, r.EmployeeName, r.SummaryJson, r.IssuesJson }).ToListAsync(ct);
        var instances = await db.ApprovalInstances.AsNoTracking().Where(i => i.AttendanceClosingVersionId.HasValue &&
                selectedVersionIds.Contains(i.AttendanceClosingVersionId.Value))
            .Include(i => i.Steps).ThenInclude(s => s.Approvers).AsSplitQuery().ToListAsync(ct);
        var groups = new List<AttendanceClosingBranch>();
        var actorEmployee = instances.Count == 0 ? null : await ActorEmployee(user, ct);
        foreach (var item in allowed.Where(b => ids.Contains(b.Id)))
        {
            var period = periods.SingleOrDefault(p => p.BranchId == item.Id);
            var state = period?.Status ?? AttendanceClosingStatus.Draft;
            if (status == "closed" && state != AttendanceClosingStatus.Closed || status == "reopened" && state != AttendanceClosingStatus.Reopened ||
                status == "open" && state == AttendanceClosingStatus.Closed) continue;
            var selectedVersion = period is null || Editable(state) ? null : versions.SingleOrDefault(v => v.PeriodId == period.Id && v.Number == period.LatestVersion);
            var people = resultRows.Where(r => r.PeriodId == period?.Id && r.VersionId == selectedVersion?.Id)
                .OrderBy(r => r.EmployeeCode).Select(r => new AttendanceClosingPerson(r.EmployeeId, r.EmployeeCode, r.EmployeeName,
                    Read<AttendanceClosingSummary>(r.SummaryJson), Read<AttendanceClosingIssue[]>(r.IssuesJson))).ToArray();
            var actions = new HashSet<string>();
            foreach (var action in new[] { "Recalculate", "Submit", "Reopen", "History", "Export", "Confirm", "Adjust" })
                if (await Can(user, action, item.Id, ct)) actions.Add(action);
            var instance = instances.SingleOrDefault(i => i.AttendanceClosingVersionId == selectedVersion?.Id);
            if (instance is not null && instance.Status == ApprovalInstanceStatus.Pending)
            {
                var current = instance.Steps.Single(s => s.StepOrder == instance.CurrentStep);
                if (instance.RequesterEmployeeId != actorEmployee && await Can(user, "Approve", item.Id, ct) && current.Approvers.Any(a => a.UserId == user) &&
                    !(instance.CurrentStep == 2 && instance.Steps.Any(s => s.StepOrder == 1 && s.ProcessedByUserId == user))) actions.Add("Decide");
                if ((instance.CurrentStep == 1 || instance.Steps.Any(s => s.StepOrder == 1 && s.Status == ApprovalStepStatus.Skipped)) && instance.RequesterEmployeeId == actorEmployee ||
                    instance.CurrentStep == 2 && instance.Steps.Any(s => s.StepOrder == 1 && s.ProcessedByUserId == user)) actions.Add("Withdraw");
            }
            if (period != null)
            {
                if (await IsLevel2Async(user, period, ct)) actions.Add(period.Level1EditingLocked ? "UnlockEditing" : "LockEditing");
                if (!await MayEditLockedAsync(user, period, ct))
                    actions.ExceptWith(["Recalculate", "Submit", "Confirm", "Adjust", "Withdraw"]);
            }
            groups.Add(new(period?.Id, item.Id, item.Name, month, state, period?.LatestVersion ?? 0,
                period is null ? "" : Convert.ToBase64String(period.RowVersion), period?.SourceChanged ?? false,
                period?.CalculatedAt, people, actions) { Level1EditingLocked = period?.Level1EditingLocked == true, Level1Skipped = instance?.Steps.Any(s => s.StepOrder == 1 && s.Status == ApprovalStepStatus.Skipped) == true });
        }
        return new(month, branch, status, groups, allowed);
    }

    private async Task<int?> ActorEmployee(string user, CancellationToken ct) => await db.Users.AsNoTracking()
        .Where(u => u.Id == user && u.isActive && u.Employee != null && u.Employee.isActive &&
            (u.LockoutEnd == null || u.LockoutEnd <= Now)).Select(u => u.EmployeeID).SingleOrDefaultAsync(ct);

    internal Task Lock(int branch, DateOnly month, CancellationToken ct)
    {
        var resource = $"attendance-closing:{branch}:{month:yyyy-MM}";
        return db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51030, 'Bảng công đang được xử lý.', 1;", ct);
    }
    private async Task<AttendanceClosingPeriod> Period(int branch, DateOnly month, string? expected, bool create, CancellationToken ct)
    {
        await Lock(branch, month, ct);
        var period = await db.AttendanceClosingPeriods.SingleOrDefaultAsync(p => p.BranchId == branch && p.Month == month, ct);
        if (period is null)
        {
            if (!create || !string.IsNullOrEmpty(expected)) throw new RequestRuleException("Kỳ công chưa tồn tại hoặc đã thay đổi.");
            period = new() { BranchId = branch, Month = month, UpdatedAt = Now };
            db.AttendanceClosingPeriods.Add(period);
            await db.SaveChangesAsync(ct);
        }
        else if (!string.Equals(Convert.ToBase64String(period.RowVersion), expected, StringComparison.Ordinal))
            throw new DbUpdateConcurrencyException("Bảng công đã thay đổi. Làm mới trước khi thao tác.");
        return period;
    }
    private static void CheckEditable(AttendanceClosingPeriod period)
    {
        if (!Editable(period.Status)) throw new RequestRuleException("Không được sửa bảng công đang duyệt hoặc đã chốt.");
    }
    private static string Reason(string? reason) => !string.IsNullOrWhiteSpace(reason) && reason.Trim().Length <= 500
        ? reason.Trim() : throw new RequestRuleException("Nhập lý do bắt buộc, tối đa 500 ký tự.");
    private void Audit(AttendanceClosingPeriod period, string user, string action, string? reason, object? before = null, object? after = null)
    {
        db.AuditLogs.Add(new AuditLog { EntityName = nameof(AttendanceClosingPeriod), EntityID = period.Id.ToString(), UserID = user,
            Action = action, Description = reason, OldValues = before is null ? null : Write(before), NewValues = after is null ? null : Write(after) });
        period.Revision++;
        period.UpdatedAt = Now;
    }
    public async Task RefreshAsync(string user, AttendanceClosingCommand command, CancellationToken ct)
    {
        var month = Month(command.Year, command.Month);
        await Require(user, "Recalculate", command.BranchId, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var period = await Period(command.BranchId, month, command.RowVersion, true, ct);
        CheckEditable(period);
        await CheckEditLockAsync(user, period, ct);
        await Recalculate(period, ct);
        Audit(period, user, "Recalculate", "Tính lại bằng bộ tính chấm công dùng chung");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private sealed record Person(int Id, string Code, string Name, int? BranchId, DateTime? StartDate, bool Active,
        int? DepartmentId, string? DepartmentName);
    private async Task<Person[]> Candidates(AttendanceClosingPeriod period, CancellationToken ct)
    {
        var end = period.Month.AddMonths(1);
        return await db.Employees.AsNoTracking().Where(e =>
            e.BranchID == period.BranchId && (!e.StartDate.HasValue || e.StartDate < end.ToDateTime(TimeOnly.MinValue)))
            .OrderBy(e => e.EmployeeID).Select(e => new Person(e.EmployeeID, e.EmployeeCode, e.LastName + " " + e.FirstName,
                e.BranchID, e.StartDate, e.isActive, e.DepartmentID, e.Department == null ? null : e.Department.DepartmentName)).ToArrayAsync(ct);
    }
    private static string PersonBasis(Person person) => Write(new { person.BranchId, person.StartDate, person.Active });
    private static DateOnly? StartsOn(Person person) => person.StartDate.HasValue ? DateOnly.FromDateTime(person.StartDate.Value) : null;
    private static string Source(Person person, AttendanceSourceBatch batch, IReadOnlyList<AttendanceClosingConfirmation> confirmations)
    {
        var schedules = batch.Schedules.Where(s => s.EmployeeId == person.Id).OrderBy(s => s.Id).Select(s => new
        {
            s.Id, s.WorkDate, s.BranchId, s.Status, s.IsDayOff, s.WorkMinutes,
            Configuration = s.Configuration is null ? null : ShiftRules.Read(s.Configuration)
        });
        // Additional copies of the same instant do not change matching or block approval.
        var punches = batch.Punches.Where(p => p.EmployeeId == person.Id).Select(p => p.OccurredAt.ToUniversalTime()).Distinct().Order().ToArray();
        var scheduleIds = batch.Schedules.Where(s => s.EmployeeId == person.Id).Select(s => s.Id).ToHashSet();
        return Write(new { Employee = PersonBasis(person), person.DepartmentId, person.DepartmentName, schedules, punches,
            Requests = batch.Requests.Where(r => r.EmployeeId == person.Id).OrderBy(r => r.Id),
            Explanations = batch.Explanations.Where(e => scheduleIds.Contains(e.WorkScheduleId) && e.Status is WorkRequestStatus.Pending or WorkRequestStatus.Approved or WorkRequestStatus.Rejected)
                .GroupBy(e => (e.WorkScheduleId, e.PeriodIndex)).Select(g => g.First()).OrderBy(e => e.WorkScheduleId).ThenBy(e => e.PeriodIndex),
            Holidays = batch.HolidayDates.Order(),
            Confirmations = confirmations.Where(c => c.EmployeeId == person.Id && c.Kind != AttendanceClosingConfirmationKind.Employment).OrderBy(c => c.Day).ThenBy(c => c.Kind)
                .Select(c => new { c.Day, c.Kind, c.Eligible, c.Credit, c.BasisJson, c.Reason, c.ActorUserId, c.ConfirmedAt }) });
    }
    private async Task Recalculate(AttendanceClosingPeriod period, CancellationToken ct, int[]? affectedEmployees = null)
    {
        var people = await Candidates(period, ct);
        if (affectedEmployees is not null) people = people.Where(p => affectedEmployees.Contains(p.Id)).ToArray();
        var confirmations = await db.AttendanceClosingConfirmations.AsNoTracking().Where(c => c.PeriodId == period.Id).ToListAsync(ct);
        var batch = await report.BuildManyAsync(people.Select(p => p.Id).ToArray(), period.Month, ct, confirmations);
        var old = await db.AttendanceClosingResults.Where(r => r.PeriodId == period.Id && r.VersionId == null &&
            (affectedEmployees == null || affectedEmployees.Contains(r.EmployeeId))).ToDictionaryAsync(r => r.EmployeeId, ct);
        foreach (var person in people)
        {
            var model = batch.Reports[person.Id];
            var (summary, issues) = Build(person.Id, period.Month, model, batch, confirmations, StartsOn(person));
            summary = summary with { DepartmentId = person.DepartmentId, DepartmentName = person.DepartmentName };
            var owned = summary.Days.Select(d => d.Day).ToHashSet();
            var target = old.GetValueOrDefault(person.Id);
            if (target is null) { target = new() { PeriodId = period.Id, EmployeeId = person.Id }; db.AttendanceClosingResults.Add(target); }
            target.EmployeeCode = person.Code; target.EmployeeName = person.Name;
            target.SummaryJson = Write(summary); target.IssuesJson = Write(issues);
            target.ReportJson = Write(Restrict(model, owned)); target.SourceJson = Source(person, batch, confirmations); target.CalculatedAt = Now;
        }
        db.AttendanceClosingResults.RemoveRange(old.Values.Where(r => people.All(p => p.Id != r.EmployeeId)));
        period.SourceChanged = false; period.CalculatedAt = Now;
    }

    public async Task ConfirmAsync(string user, AttendanceClosingConfirmCommand command, CancellationToken ct)
    {
        var month = Month(command.Year, command.Month);
        var action = command.Kind == AttendanceClosingConfirmationKind.Adjustment ? "Adjust" : "Confirm";
        await Require(user, action, command.BranchId, ct);
        var reason = Reason(command.Reason);
        if (command.Kind is not (AttendanceClosingConfirmationKind.Holiday or AttendanceClosingConfirmationKind.Anomaly or AttendanceClosingConfirmationKind.Adjustment) ||
            command.EmployeeIds.Length is < 1 or > 500 || command.EmployeeIds.Distinct().Count() != command.EmployeeIds.Length ||
            command.From < month || command.Until >= month.AddMonths(1) || command.Until < command.From || command.Credit < 0)
            throw new RequestRuleException("Nhân viên, khoảng ngày hoặc giá trị xác nhận không hợp lệ.");
        using var metadata = db.SuspendAuthorizationScopeV2();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var period = await Period(command.BranchId, month, command.RowVersion, false, ct);
        CheckEditable(period);
        await CheckEditLockAsync(user, period, ct);
        var people = await Candidates(period, ct);
        if (command.EmployeeIds.Any(id => people.All(p => p.Id != id))) throw new UnauthorizedAccessException("Nhân viên không thuộc phạm vi bảng công.");
        var rows = await db.AttendanceClosingConfirmations.Where(c => c.PeriodId == period.Id && command.EmployeeIds.Contains(c.EmployeeId)).ToListAsync(ct);
        var batch = await report.BuildManyAsync(command.EmployeeIds, month, ct, rows);
        foreach (var id in command.EmployeeIds.Order())
        {
            var person = people.Single(p => p.Id == id);
            for (var day = month; day < month.AddMonths(1); day = day.AddDays(1))
            {
                var inRange = day >= command.From && day <= command.Until;
                if (!inRange) continue;
                var existing = rows.SingleOrDefault(c => c.EmployeeId == id && c.Day == day && c.Kind == command.Kind);
                var eligible = inRange && command.Eligible;
                if (StartsOn(person) is { } startsOn && day < startsOn)
                    throw new RequestRuleException("Ngày được chọn nằm trước ngày vào làm của nhân viên.");
                var model = batch.Reports[id];
                var shifts = model.Shifts.GetValueOrDefault(day) ?? [];
                if (command.Kind == AttendanceClosingConfirmationKind.Holiday && !batch.HolidayDates.Contains(day))
                    throw new RequestRuleException("Ngày được chọn không thuộc danh mục ngày lễ đang có hiệu lực.");
                if (command.Kind == AttendanceClosingConfirmationKind.Holiday && eligible && shifts.Count == 0 && !command.Credit.HasValue)
                    throw new RequestRuleException("Ngày lễ không có lịch phải nhập định mức công được xác nhận.");
                if (command.Kind == AttendanceClosingConfirmationKind.Adjustment && !command.Credit.HasValue)
                    throw new RequestRuleException("Nhập tổng công hưởng lương sau điều chỉnh.");
                var rawToday = model.PunchEvidence.Where(p => DateOnly.FromDateTime(p.OccurredAt.ToOffset(TimeSpan.FromHours(7)).DateTime) == day)
                    .Select(p => p.OccurredAt).Distinct().Order().ToArray();
                var basis = PersonBasis(person);
                if (command.Kind == AttendanceClosingConfirmationKind.Anomaly) basis = Write(new { shifts, rawToday });
                if (command.Kind == AttendanceClosingConfirmationKind.Adjustment)
                {
                    var projected = Build(id, month, model, batch, rows.Where(c => c.Kind != AttendanceClosingConfirmationKind.Adjustment || c.Day != day).ToArray(), StartsOn(person)).Summary.Days.Single(d => d.Day == day);
                    var limit = shifts.Count > 0 ? projected.Planned : projected.Holiday;
                    if (command.Credit > limit) throw new RequestRuleException("Tổng công điều chỉnh vượt định mức đã có. Cần bổ sung lịch/định mức hoặc chính sách được xác nhận trước khi điều chỉnh.");
                    var actual = projected.Actual; var paidLeave = projected.PaidLeave; var holiday = projected.Holiday; var total = projected.Total;
                    basis = Write(new { actual, paidLeave, holiday, total, shifts });
                }
                var before = existing is null ? null : Write(new { existing.Eligible, existing.Credit, existing.Reason, existing.BasisJson });
                if (existing is null) { existing = new() { PeriodId = period.Id, EmployeeId = id, Day = day, Kind = command.Kind }; db.AttendanceClosingConfirmations.Add(existing); }
                existing.Eligible = eligible;
                existing.Credit = command.Kind == AttendanceClosingConfirmationKind.Holiday && shifts.Count > 0 ? null : command.Credit;
                existing.Reason = reason;
                existing.BasisJson = basis; existing.ActorUserId = user; existing.ConfirmedAt = Now;
                db.AuditLogs.Add(new AuditLog { EmployeeID = id, UserID = user, EntityName = nameof(AttendanceClosingConfirmation),
                    EntityID = $"{period.Id}:{id}:{day:yyyy-MM-dd}:{command.Kind}", Action = "Confirm", Description = reason,
                    OldValues = before, NewValues = Write(new { existing.Eligible, existing.Credit, existing.BasisJson }) });
            }
        }
        await db.SaveChangesAsync(ct);
        await Recalculate(period, ct);
        Audit(period, user, "Confirm", reason);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<bool> SourcesMatch(AttendanceClosingPeriod period, long? versionId, CancellationToken ct, int[]? affectedEmployees = null)
    {
        var people = await Candidates(period, ct);
        if (affectedEmployees is not null) people = people.Where(p => affectedEmployees.Contains(p.Id)).ToArray();
        var confirmations = await db.AttendanceClosingConfirmations.AsNoTracking().Where(c => c.PeriodId == period.Id).ToListAsync(ct);
        var source = await report.BuildManyAsync(people.Select(p => p.Id).ToArray(), period.Month, ct, confirmations, calculate: false);
        var saved = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.PeriodId == period.Id && r.VersionId == versionId &&
                (affectedEmployees == null || affectedEmployees.Contains(r.EmployeeId)))
            .Select(r => new { r.EmployeeId, r.SourceJson }).ToDictionaryAsync(r => r.EmployeeId, ct);
        return people.Length == saved.Count && people.All(p => saved.TryGetValue(p.Id, out var row) && row.SourceJson == Source(p, source, confirmations));
    }
    public async Task SubmitAsync(string user, AttendanceClosingCommand command, CancellationToken ct)
    {
        var month = Month(command.Year, command.Month);
        await Require(user, "Submit", command.BranchId, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var period = await Period(command.BranchId, month, command.RowVersion, false, ct);
        CheckEditable(period);
        await CheckEditLockAsync(user, period, ct);
        if (LocalNow < month.AddMonths(1).ToDateTime(TimeOnly.MinValue)) throw new RequestRuleException("Chưa kết thúc tháng, chỉ được xem dữ liệu tạm tính.");
        if (period.CalculatedAt is null || !await SourcesMatch(period, null, ct)) throw new RequestRuleException("Dữ liệu nguồn đã thay đổi hoặc chưa tính. Làm mới và kiểm tra lại.");
        var rows = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.PeriodId == period.Id && r.VersionId == null).ToListAsync(ct);
        if (rows.Count == 0) throw new RequestRuleException("Chưa có danh sách nhân viên đã được kiểm tra.");
        var issues = rows.SelectMany(r => Read<AttendanceClosingIssue[]>(r.IssuesJson)).ToArray();
        if (issues.Any(i => i.Blocking)) throw new RequestRuleException($"Còn {issues.Count(i => i.Blocking)} bất thường chưa xử lý. Kiểm tra toàn bộ chi nhánh trước khi gửi.");
        if (rows.SelectMany(r => Read<PersonalAttendanceViewModel>(r.ReportJson).Shifts.Values).SelectMany(s => s)
            .SelectMany(s => s.Periods).Any(p => p.ExpectedEnd > LocalNow)) throw new RequestRuleException("Ca qua đêm thuộc kỳ công chưa kết thúc.");
        var employee = await ActorEmployee(user, ct) ?? throw new RequestRuleException("Người gửi phải liên kết với nhân viên đang hoạt động.");
        var version = new AttendanceClosingVersion { PeriodId = period.Id, Number = period.LatestVersion + 1,
            Status = AttendanceClosingStatus.PendingLevel1, SubmittedBy = user, SubmittedAt = Now, ChecksJson = Write(issues) };
        db.AttendanceClosingVersions.Add(version);
        await db.SaveChangesAsync(ct);
        var instance = await workflow.CreateInstanceAsync(ApprovalRequestTypes.AttendanceClosing, employee, period.BranchId, null, null, null, ct, version.Id);
        foreach (var approver in instance.Steps.SelectMany(s => s.Approvers))
            if (!await Can(approver.UserId, "View", period.BranchId, ct) || !await Can(approver.UserId, "Approve", period.BranchId, ct))
                throw new RequestRuleException("Người duyệt chưa có đủ quyền xem/duyệt trong phạm vi chi nhánh.");
        foreach (var row in rows) db.AttendanceClosingResults.Add(new()
        {
            PeriodId = period.Id, VersionId = version.Id, EmployeeId = row.EmployeeId, EmployeeCode = row.EmployeeCode,
            EmployeeName = row.EmployeeName, ReportJson = row.ReportJson, SourceJson = row.SourceJson,
            SummaryJson = row.SummaryJson, IssuesJson = row.IssuesJson, CalculatedAt = row.CalculatedAt
        });
        // Persist the entire snapshot before advancing the period's version pointer.
        // The pointer seals inserts into this version in the same transaction.
        await db.SaveChangesAsync(ct);
        period.LatestVersion = version.Number;
        period.Status = version.Status = instance.CurrentStep == 2 ? AttendanceClosingStatus.PendingLevel2 : AttendanceClosingStatus.PendingLevel1;
        period.SourceChanged = false;
        Audit(period, user, "Submit", "Gửi duyệt chốt công hai cấp", after: new { version.Number });
        await db.SaveChangesAsync(ct);
        await NotifyAsync(period, "Submit", $"Bảng công chờ duyệt cấp {instance.CurrentStep}", $"Người được phân công cấp {instance.CurrentStep} cần kiểm tra và duyệt.", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<(AttendanceClosingVersion Version, ApprovalInstance Instance)> Active(AttendanceClosingPeriod period, CancellationToken ct)
    {
        var version = await db.AttendanceClosingVersions.SingleAsync(v => v.PeriodId == period.Id && v.Number == period.LatestVersion, ct);
        var instance = await db.ApprovalInstances.Include(i => i.Steps).ThenInclude(s => s.Approvers)
            .SingleAsync(i => i.AttendanceClosingVersionId == version.Id, ct);
        return (version, instance);
    }
    public async Task DecideAsync(string user, AttendanceClosingCommand command, CancellationToken ct)
    {
        var month = Month(command.Year, command.Month);
        await Require(user, "Approve", command.BranchId, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var period = await Period(command.BranchId, month, command.RowVersion, false, ct);
        var (version, instance) = await Active(period, ct);
        if (command.Version != version.Number) throw new RequestRuleException("Phiên bản đang xem không còn là phiên bản chờ duyệt.");
        if (command.Approve && !await SourcesMatch(period, version.Id, ct)) throw new RequestRuleException("Căn cứ công đã thay đổi. Phải thu hồi/trả lại và gửi phiên bản mới từ cấp 1.");
        if (command.Approve) period.SourceChanged = false;
        var final = await workflow.AdvanceAsync(instance, user, command.Approve, command.Reason, () =>
        {
            period.Status = version.Status = AttendanceClosingStatus.Closed;
            period.OfficialVersion = version.Number;
            period.ClosedAt = version.ClosedAt = Now;
            period.ClosedBy = version.ClosedBy = user;
            return Task.CompletedTask;
        }, () =>
        {
            period.Status = version.Status = AttendanceClosingStatus.Rejected;
            return Task.CompletedTask;
        }, ct);
        if (command.Approve && !final) period.Status = version.Status = AttendanceClosingStatus.PendingLevel2;
        Audit(period, user, command.Approve ? "Approve" : "Reject", command.Reason, after: new { version.Number, period.Status });
        await NotifyAsync(period, command.Approve ? final ? "Closed" : "Level1Approved" : "Rejected",
            command.Approve ? final ? "Đã chốt công" : "Bảng công chờ duyệt cấp 2" : "Bảng công bị trả lại", command.Reason ?? "Kiểm tra tiến độ xử lý bảng công.", ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task WithdrawAsync(string user, AttendanceClosingCommand command, CancellationToken ct)
    {
        var month = Month(command.Year, command.Month);
        await Require(user, "View", command.BranchId, ct);
        var reason = Reason(command.Reason);
        using var metadata = db.SuspendAuthorizationScopeV2();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var period = await Period(command.BranchId, month, command.RowVersion, false, ct);
        await CheckEditLockAsync(user, period, ct);
        var (version, instance) = await Active(period, ct);
        if (version.Number != command.Version || instance.Status != ApprovalInstanceStatus.Pending) throw new RequestRuleException("Không thể thu hồi phiên bản này.");
        var actor = await ActorEmployee(user, ct);
        var noFirstApproval = instance.CurrentStep == 1 || instance.Steps.Any(s => s.StepOrder == 1 && s.Status == ApprovalStepStatus.Skipped);
        if (noFirstApproval ? actor != instance.RequesterEmployeeId :
            !instance.Steps.Any(s => s.StepOrder == 1 && s.Status == ApprovalStepStatus.Approved && s.ProcessedByUserId == user))
            throw new UnauthorizedAccessException("Chỉ người gửi hoặc chính người đã duyệt cấp 1 được thu hồi ở bước tương ứng.");
        foreach (var step in instance.Steps.Where(s => s.Status is ApprovalStepStatus.Pending or ApprovalStepStatus.Waiting))
        { step.Status = ApprovalStepStatus.Skipped; step.CompletedAt = Now; }
        instance.Status = ApprovalInstanceStatus.Cancelled; instance.CompletedAt = Now;
        db.ApprovalActionLogs.Add(new() { Instance = instance, StepOrder = instance.CurrentStep, Action = "Withdraw",
            ActorUserId = user, ActorEmployeeId = actor, PreviousStatus = ApprovalInstanceStatus.Pending,
            NewStatus = ApprovalInstanceStatus.Cancelled, Note = reason, CreatedAt = Now });
        period.Status = version.Status = AttendanceClosingStatus.Withdrawn;
        Audit(period, user, noFirstApproval ? "Withdraw" : "WithdrawLevel1", reason);
        await NotifyAsync(period, noFirstApproval ? "Withdraw" : "WithdrawLevel1", "Bảng công đã thu hồi", reason, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task ReopenAsync(string user, AttendanceClosingCommand command, CancellationToken ct)
    {
        var month = Month(command.Year, command.Month);
        await Require(user, "Reopen", command.BranchId, ct);
        var reason = Reason(command.Reason);
        using var metadata = db.SuspendAuthorizationScopeV2();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var period = await Period(command.BranchId, month, command.RowVersion, false, ct);
        if (period.Status != AttendanceClosingStatus.Closed) throw new RequestRuleException("Chỉ được mở lại bảng công đã chốt.");
        // Payroll integration must add its official-consumption guard here; no payroll module exists today.
        period.Status = AttendanceClosingStatus.Reopened;
        Audit(period, user, "Reopen", reason, before: new { period.OfficialVersion });
        await NotifyAsync(period, "Reopen", "Bảng công đã mở lại", reason, ct);
        await Recalculate(period, ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<AttendanceClosingDetail> DayAsync(string user, int branch, DateOnly month, int employee,
        DateOnly day, int versionNumber, CancellationToken ct)
    {
        await Require(user, versionNumber > 0 ? "History" : "View", branch, ct);
        if (day < month || day >= month.AddMonths(1)) throw new RequestRuleException("Ngày không thuộc kỳ công.");
        using var metadata = db.SuspendAuthorizationScopeV2();
        var period = await db.AttendanceClosingPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.BranchId == branch && p.Month == month, ct)
            ?? throw new RequestRuleException("Kỳ công chưa tồn tại.");
        long? version = null;
        if (versionNumber > 0 || !Editable(period.Status))
            version = await db.AttendanceClosingVersions.Where(v => v.PeriodId == period.Id && v.Number == (versionNumber > 0 ? versionNumber : period.LatestVersion))
                .Select(v => (long?)v.Id).SingleOrDefaultAsync(ct) ?? throw new RequestRuleException("Phiên bản không tồn tại.");
        var row = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.PeriodId == period.Id && r.VersionId == version && r.EmployeeId == employee)
            .Select(r => new { r.SummaryJson, r.ReportJson }).SingleOrDefaultAsync(ct)
            ?? throw new UnauthorizedAccessException("Không có dữ liệu nhân viên trong phiên bản này.");
        var summary = Read<AttendanceClosingSummary>(row.SummaryJson);
        if (!summary.Days.Any(d => d.Day == day)) throw new UnauthorizedAccessException("Ngày không thuộc khoảng làm việc của nhân viên trong kỳ công.");
        return new(new(day, Read<PersonalAttendanceViewModel>(row.ReportJson), false), summary.Days.Single(d => d.Day == day),
            branch, month, period.Status, Convert.ToBase64String(period.RowVersion), employee, version.HasValue,
            !version.HasValue && await MayEditLockedAsync(user, period, ct) && await Can(user, "Confirm", branch, ct), !version.HasValue && await MayEditLockedAsync(user, period, ct) && await Can(user, "Adjust", branch, ct));
    }
    public async Task<AttendanceClosingBranch> VersionAsync(string user, int branch, DateOnly month, int number, CancellationToken ct)
    {
        await Require(user, "History", branch, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        var version = await db.AttendanceClosingVersions.AsNoTracking().Where(v => v.Period.BranchId == branch && v.Period.Month == month && v.Number == number)
            .Select(v => new { v.Id, v.PeriodId, v.Number, v.Status, v.SubmittedAt, v.Period.Branch.BranchName }).SingleOrDefaultAsync(ct)
            ?? throw new RequestRuleException("Phiên bản không tồn tại.");
        var rows = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.VersionId == version.Id).OrderBy(r => r.EmployeeCode)
            .Select(r => new { r.EmployeeId, r.EmployeeCode, r.EmployeeName, r.SummaryJson, r.IssuesJson }).ToListAsync(ct);
        var actions = new HashSet<string>();
        if (await Can(user, "Export", branch, ct)) actions.Add("Export");
        return new(version.PeriodId, branch, version.BranchName, month, version.Status, number, "", false, version.SubmittedAt,
            rows.Select(r => new AttendanceClosingPerson(r.EmployeeId, r.EmployeeCode, r.EmployeeName, Read<AttendanceClosingSummary>(r.SummaryJson),
                Read<AttendanceClosingIssue[]>(r.IssuesJson))).ToArray(), actions) { ViewVersion = number };
    }
    public async Task<(AttendanceClosingVersion[] Versions, ApprovalInstance[] Workflow, AuditLog[] Logs)> HistoryAsync(
        string user, int branch, DateOnly month, CancellationToken ct)
    {
        await Require(user, "History", branch, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        var period = await db.AttendanceClosingPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.BranchId == branch && p.Month == month, ct)
            ?? throw new RequestRuleException("Kỳ công chưa tồn tại.");
        var versions = await db.AttendanceClosingVersions.AsNoTracking().Where(v => v.PeriodId == period.Id).OrderByDescending(v => v.Number).ToArrayAsync(ct);
        var ids = versions.Select(v => v.Id).ToArray();
        var instances = await db.ApprovalInstances.AsNoTracking().Where(i => i.AttendanceClosingVersionId.HasValue && ids.Contains(i.AttendanceClosingVersionId.Value))
            .Include(i => i.Steps).ThenInclude(s => s.Approvers).ThenInclude(a => a.Employee).Include(i => i.ActionLogs).AsSplitQuery().ToArrayAsync(ct);
        var logs = await db.AuditLogs.AsNoTracking().Where(l => l.EntityName == nameof(AttendanceClosingPeriod) && l.EntityID == period.Id.ToString()).OrderByDescending(l => l.CreatedAt).ToArrayAsync(ct);
        return (versions, instances, logs);
    }
}
