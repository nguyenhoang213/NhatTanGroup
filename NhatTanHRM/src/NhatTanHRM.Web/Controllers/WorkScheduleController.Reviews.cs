using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed class ScheduleReviewCommand
{
    public long Id { get; set; }
    public string RowVersion { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Note { get; set; }
}

public sealed partial class WorkScheduleController
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    private Task<List<ScheduleReviewItem>> DraftItemsAsync(CancellationToken ct) => db.ScheduleReviewItems.AsNoTracking()
        .Where(i => i.Review.Status == ScheduleReviewStatus.Draft || i.Review.Status == ScheduleReviewStatus.Submitted || i.Review.Status == ScheduleReviewStatus.Confirmed)
        .ToListAsync(ct);

    private static string? Serialize(WorkSchedule? row) => row == null ? null : JsonSerializer.Serialize(WorkSchedulePlanner.Clone(row), ShiftRules.Json);
    private static WorkSchedule? Deserialize(string? json) => json == null ? null : JsonSerializer.Deserialize<WorkSchedule>(json, ShiftRules.Json);

    private async Task StagePlanAsync(WorkSchedulePlanner.Plan plan, Guid group, CancellationToken ct)
    {
        var updated = new List<ScheduleReview>();
        foreach (var branch in plan.Changes.GroupBy(c => (c.After ?? c.Before!).BranchId))
        {
            if ((!await permissions.AllowsAsync(Actor, "Schedules.Save", new(BranchId: branch.Key), ct) ||
                !await permissions.AllowsAsync(Actor, "Schedules.Plan", new(BranchId: branch.Key), ct)) &&
                !await SchedulePastEditAccess.Allows(db, permissions, Actor, branch.Key, branch, ct))
                throw new ArgumentException("Bạn chưa có quyền xếp và lưu lịch tại chi nhánh này.");
            var review = await db.ScheduleReviews.Include(r => r.Items).SingleOrDefaultAsync(r => r.BranchId == branch.Key &&
                (r.Status == ScheduleReviewStatus.Draft || r.Status == ScheduleReviewStatus.Submitted || r.Status == ScheduleReviewStatus.Confirmed), ct);
            if (review != null && review.Status != ScheduleReviewStatus.Draft)
                throw new ArgumentException("Lịch đang chờ duyệt hoặc đã xác nhận. Cần trả về nháp trước khi chỉnh sửa.");
            if (review == null)
            {
                review = new() { BranchId = branch.Key, CreatedBy = Actor, CreatedAt = DateTimeOffset.UtcNow };
                db.ScheduleReviews.Add(review);
            }
            review.UpdatedAt = DateTimeOffset.UtcNow;
            foreach (var change in branch)
            {
                var before = change.Before;
                var after = change.After == null ? null : WorkSchedulePlanner.Clone(change.After);
                if (after?.SeriesId == Guid.Empty) after.SeriesId = group;
                var item = before == null ? null : before.Id < 0
                    ? review.Items.SingleOrDefault(i => i.Id == -before.Id)
                    : review.Items.SingleOrDefault(i => i.OriginalScheduleId == before.Id);
                if (before?.Id < 0 && item == null) throw new ArgumentException("Bản nháp vừa thay đổi; tải lại lịch.");
                if (item == null)
                {
                    item = new() { EmployeeId = (after ?? before!).EmployeeId,
                        OriginalScheduleId = before?.Id, BeforeJson = Serialize(before) };
                    review.Items.Add(item);
                }
                if (after == null && item.OriginalScheduleId == null)
                {
                    review.Items.Remove(item);
                    if (item.Id > 0) db.ScheduleReviewItems.Remove(item);
                }
                else item.AfterJson = Serialize(after);
            }
            if (review.Items.Count > 10000) throw new ArgumentException("Mỗi bản lịch gửi duyệt có tối đa 10.000 thay đổi.");
            var dates = review.Items.Select(i => Deserialize(i.AfterJson) ?? Deserialize(i.BeforeJson)!).Select(s => s.WorkDate).ToArray();
            if (dates.Length > 0 && dates.Max().DayNumber - dates.Min().DayNumber > 365)
                throw new ArgumentException("Mỗi bản lịch gửi duyệt áp dụng tối đa 366 ngày. Hoàn tất bản hiện tại trước khi xếp kỳ tiếp theo.");
            updated.Add(review);
        }
        await db.SaveChangesAsync(ct);
        foreach (var review in updated) ReviewAudit(review, "SaveDraft", null);
        await db.SaveChangesAsync(ct);
    }

    private void ReviewAudit(ScheduleReview review, string action, string? note) => db.AuditLogs.Add(new AuditLog
    {
        EntityName = nameof(ScheduleReview), EntityID = review.Id.ToString(), Action = action,
        UserID = Actor, UserName = User.Identity?.Name, CreatedAt = DateTime.UtcNow,
        Description = note, NewValues = JsonSerializer.Serialize(new { review.BranchId, review.Status, Count = review.Items.Count }, ShiftRules.Json)
    });

    [HttpGet]
    public async Task<IActionResult> Reviews(int? branchId, CancellationToken cancellationToken)
    {
        var rows = await db.ScheduleReviews.AsNoTracking()
            .Where(r => branchId == null || r.BranchId == branchId)
            .Where(r => r.Status != ScheduleReviewStatus.Rejected || !db.AuditLogs.Any(log =>
                log.EntityName == nameof(ScheduleReview) && log.EntityID == r.Id.ToString() &&
                (log.Action == "discard" || log.Action == "withdraw" || log.Action == "revise")))
            .OrderBy(r => r.Status == ScheduleReviewStatus.Draft || r.Status == ScheduleReviewStatus.Submitted || r.Status == ScheduleReviewStatus.Confirmed ? 0 : 1)
            .ThenByDescending(r => r.UpdatedAt).Take(50)
            .Select(r => new { r.Id, r.BranchId, r.Branch.BranchName, r.Status, r.CreatedBy, r.RowVersion, r.UpdatedAt, Count = r.Items.Count }).ToListAsync(cancellationToken);
        var reviewIds = rows.Select(r => r.Id).ToArray();
        var previews = await db.ScheduleReviews.AsNoTracking().Where(r => reviewIds.Contains(r.Id))
            .SelectMany(r => r.Items.OrderBy(i => i.Id).Take(25)).AsNoTracking().ToListAsync(cancellationToken);
        var employeeIds = previews.Select(i => i.EmployeeId).Distinct().ToArray();
        var names = await db.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.EmployeeID))
            .ToDictionaryAsync(e => e.EmployeeID, e => e.EmployeeCode + " · " + e.LastName + " " + e.FirstName, cancellationToken);
        var output = new List<object>();
        foreach (var row in rows)
        {
            var instance = await db.ApprovalInstances.AsNoTracking().Include(i => i.Steps).ThenInclude(s => s.Approvers)
                .SingleOrDefaultAsync(i => i.ScheduleReviewId == row.Id, cancellationToken);
            var actions = new List<string>();
            async Task<bool> Can(string permission) => await permissions.AllowsAsync(Actor, "Schedules." + permission, new(BranchId: row.BranchId), cancellationToken);
            if (row.Status == ScheduleReviewStatus.Draft && row.Count > 0)
            {
                if (await Can("Submit")) actions.Add("submit");
                if ((await permissions.GetScopeAsync(Actor, "Schedules.Approve", cancellationToken))?.Company == true)
                    actions.Add("confirmDirect");
            }
            if (row.Status == ScheduleReviewStatus.Submitted && instance != null && await Can("Approve") &&
                await workflows.IsAssignedAsync(instance.Id, Actor, cancellationToken)) actions.AddRange(["approve", "reject"]);
            if (row.Status == ScheduleReviewStatus.Confirmed && await Can("Publish")) actions.Add("publish");
            if (row.Status is ScheduleReviewStatus.Rejected or ScheduleReviewStatus.Confirmed && await Can("Save")) actions.Add("revise");
            if (row.Status == ScheduleReviewStatus.Submitted && instance != null && instance.RequesterEmployeeId ==
                await db.Users.Where(u => u.Id == Actor).Select(u => u.EmployeeID).SingleOrDefaultAsync(cancellationToken) && await Can("Submit")) actions.Add("withdraw");
            if (row.Status is ScheduleReviewStatus.Draft or ScheduleReviewStatus.Confirmed && await Can("Save")) actions.Add("discard");
            output.Add(new { row.Id, row.BranchId, row.BranchName, row.Status,
                RowVersion = Convert.ToBase64String(row.RowVersion), row.Count, row.UpdatedAt,
                Step = instance?.CurrentStep, Actions = actions,
                Changes = previews.Where(i => i.ReviewId == row.Id).Select(i => new { i.EmployeeId, EmployeeName = names.GetValueOrDefault(i.EmployeeId, "#" + i.EmployeeId), Before = Deserialize(i.BeforeJson), After = Deserialize(i.AfterJson) }) });
        }
        return Json(output);
    }

    [HttpGet]
    public async Task<IActionResult> ReviewChanges(long id, int page = 1, string? rowVersion = null, CancellationToken cancellationToken = default)
    {
        var version = await db.ScheduleReviews.AsNoTracking().Where(r => r.Id == id).Select(r => r.RowVersion).SingleOrDefaultAsync(cancellationToken);
        if (version == null) return NotFound();
        if (Convert.ToBase64String(version) != rowVersion) return Conflict(new { message = "Bản lịch vừa thay đổi. Tải lại trước khi đối chiếu tiếp." });
        page = Math.Clamp(page, 1, 400);
        var items = await db.ScheduleReviewItems.AsNoTracking().Where(i => i.ReviewId == id).OrderBy(i => i.Id)
            .Skip((page - 1) * 25).Take(25).ToListAsync(cancellationToken);
        var ids = items.Select(i => i.EmployeeId).Distinct().ToArray();
        var names = await db.Employees.AsNoTracking().Where(e => ids.Contains(e.EmployeeID))
            .ToDictionaryAsync(e => e.EmployeeID, e => e.EmployeeCode + " · " + e.LastName + " " + e.FirstName, cancellationToken);
        return Json(items.Select(i => new { i.EmployeeId, EmployeeName = names.GetValueOrDefault(i.EmployeeId, "#" + i.EmployeeId), Before = Deserialize(i.BeforeJson), After = Deserialize(i.AfterJson) }));
    }

    [HttpPost]
    public async Task<IActionResult> ReviewAction([FromBody] ScheduleReviewCommand command, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || command == null || command.Note?.Length > 500)
            return BadRequest(new { message = "Thông tin xác nhận lịch không hợp lệ." });
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var row = await db.ScheduleReviews.Include(r => r.Items).SingleOrDefaultAsync(r => r.Id == command.Id, cancellationToken);
            if (row == null) return NotFound();
            if (Convert.ToBase64String(row.RowVersion) != command.RowVersion)
                return Conflict(new { message = "Lịch vừa thay đổi. Hãy tải lại trước khi xử lý." });
            var permission = command.Action switch
            {
                "submit" or "withdraw" => "Submit", "approve" or "reject" or "confirmDirect" => "Approve", "publish" => "Publish", "discard" or "revise" => "Save", _ => null
            };
            if (permission == null || !await permissions.AllowsAsync(Actor, "Schedules." + permission, new(BranchId: row.BranchId), cancellationToken)) return Forbid();
            // The branch resource was checked above. Approvers may belong to HCNS in another branch.
            using var scope = db.SuspendAuthorizationScopeV2();
            var instance = await db.ApprovalInstances.Include(i => i.Steps).ThenInclude(s => s.Approvers)
                .SingleOrDefaultAsync(i => i.ScheduleReviewId == row.Id, cancellationToken);
            switch (command.Action)
            {
                case "submit":
                    RequireStatus(row, ScheduleReviewStatus.Draft);
                    if (row.Items.Count == 0) throw new ArgumentException("Chưa có thay đổi lịch để gửi.");
                    var employeeId = await db.Users.Where(u => u.Id == Actor && u.isActive && u.Employee != null && u.Employee.isActive)
                        .Select(u => u.EmployeeID).SingleOrDefaultAsync(cancellationToken) ?? throw new ArgumentException("Người gửi cần liên kết với nhân viên đang làm việc.");
                    instance = await workflows.CreateInstanceAsync(ApprovalRequestTypes.WorkSchedule, employeeId, row.BranchId, null, null, null, cancellationToken, scheduleReviewId: row.Id);
                    row.Status = ScheduleReviewStatus.Submitted; row.SubmittedAt = DateTimeOffset.UtcNow;
                    break;
                case "approve":
                case "reject":
                    RequireStatus(row, ScheduleReviewStatus.Submitted);
                    if (instance == null) throw new ArgumentException("Không tìm thấy quy trình duyệt lịch.");
                    await workflows.AdvanceAsync(instance, Actor, command.Action == "approve", command.Note,
                        () => { row.Status = ScheduleReviewStatus.Confirmed; row.ConfirmedAt = DateTimeOffset.UtcNow; return Task.CompletedTask; },
                        () => { row.Status = ScheduleReviewStatus.Rejected; return Task.CompletedTask; }, cancellationToken);
                    break;
                case "confirmDirect":
                    RequireStatus(row, ScheduleReviewStatus.Draft);
                    if ((await permissions.GetScopeAsync(Actor, "Schedules.Approve", cancellationToken))?.Company != true) return Forbid();
                    if (row.Items.Count == 0) throw new ArgumentException("Chưa có thay đổi lịch để xác nhận.");
                    row.Status = ScheduleReviewStatus.Confirmed; row.ConfirmedAt = DateTimeOffset.UtcNow;
                    break;
                case "publish":
                    RequireStatus(row, ScheduleReviewStatus.Confirmed);
                    var plan = await PublicationPlanAsync(row, cancellationToken);
                    await PersistPlanAsync(plan, Guid.NewGuid(), "publish", command.Note, cancellationToken);
                    row.Status = ScheduleReviewStatus.Published; row.PublishedAt = DateTimeOffset.UtcNow; row.PublishedBy = Actor;
                    break;
                case "discard":
                    if (row.Status is not (ScheduleReviewStatus.Draft or ScheduleReviewStatus.Confirmed)) throw new ArgumentException("Không thể trả lịch đang được duyệt về nháp.");
                    row.Status = ScheduleReviewStatus.Rejected;
                    break;
                case "withdraw":
                    RequireStatus(row, ScheduleReviewStatus.Submitted);
                    if (instance == null || string.IsNullOrWhiteSpace(command.Note)) throw new ArgumentException("Nhập lý do thu hồi lịch.");
                    await workflows.CancelAsync(instance, Actor, cancellationToken);
                    row.Status = ScheduleReviewStatus.Rejected;
                    break;
                case "revise":
                    if (row.Status is not (ScheduleReviewStatus.Rejected or ScheduleReviewStatus.Confirmed)) throw new ArgumentException("Chỉ sửa lại lịch đã được trả lại hoặc đã xác nhận.");
                    if (await db.ScheduleReviews.AnyAsync(r => r.BranchId == row.BranchId && r.Id != row.Id &&
                        (r.Status == ScheduleReviewStatus.Draft || r.Status == ScheduleReviewStatus.Submitted || r.Status == ScheduleReviewStatus.Confirmed), cancellationToken))
                        throw new ArgumentException("Chi nhánh đã có một bản lịch đang xử lý. Hoàn tất bản đó trước khi tạo lại nháp.");
                    row.Status = ScheduleReviewStatus.Rejected;
                    var revised = new ScheduleReview { BranchId = row.BranchId, CreatedBy = Actor, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
                        Items = row.Items.Select(i => new ScheduleReviewItem { EmployeeId = i.EmployeeId, OriginalScheduleId = i.OriginalScheduleId, BeforeJson = i.BeforeJson, AfterJson = i.AfterJson }).ToList() };
                    // Release the active-branch slot before inserting the new revision, in the same transaction.
                    await db.SaveChangesAsync(cancellationToken);
                    db.ScheduleReviews.Add(revised);
                    break;
            }
            row.UpdatedAt = DateTimeOffset.UtcNow;
            ReviewAudit(row, command.Action, command.Note);
            if (instance != null && command.Action is "submit" or "approve" or "reject")
            {
                var targets = instance.Status == ApprovalInstanceStatus.Pending
                    ? instance.Steps.Single(s => s.StepOrder == instance.CurrentStep).Approvers.Select(a => a.UserId).Distinct().ToArray()
                    : await db.Users.Where(u => u.EmployeeID == instance.RequesterEmployeeId && u.isActive).Select(u => u.Id).ToArrayAsync(cancellationToken);
                var eventKey = $"schedule-review:{row.Id}:{command.Action}:{instance.CurrentStep}";
                foreach (var userId in targets.Where(u => u != Actor)) db.Notifications.Add(new Notification
                {
                    UserId = userId, Category = NotificationCategory.Schedule, Target = NotificationTarget.ScheduleReview,
                    ReferenceId = checked((int)row.Id), EventKey = eventKey, SentAtUtc = DateTime.UtcNow, PushEligible = true,
                    Title = row.Status == ScheduleReviewStatus.Submitted ? "Có lịch chi nhánh chờ xác nhận" : row.Status == ScheduleReviewStatus.Confirmed ? "Lịch đã xác nhận, chờ công khai" : "Lịch được trả lại chỉnh sửa",
                    Message = $"Bản lịch #{row.Id}. Mở quản lý lịch để kiểm tra chi tiết."
                });
            }
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return Json(new { message = command.Action == "publish" ? "Đã công khai lịch và gửi thông báo cho nhân viên liên quan." : "Đã cập nhật trạng thái lịch." });
        }
        catch (Exception ex) when (ex is ArgumentException or RequestRuleException)
        { return BadRequest(new { message = ex.Message }); }
        catch (Exception ex) when (ex is DbUpdateException or System.Data.Common.DbException)
        { logger.LogWarning(ex, "Không thể xử lý lịch {Id}", command.Id); return Conflict(new { message = "Lịch vừa thay đổi; tải lại và thử lại." }); }
    }

    private static void RequireStatus(ScheduleReview row, ScheduleReviewStatus status)
    {
        if (row.Status != status) throw new ArgumentException("Trạng thái lịch đã thay đổi. Hãy tải lại.");
    }

    private async Task<WorkSchedulePlanner.Plan> PublicationPlanAsync(ScheduleReview review, CancellationToken ct)
    {
        var ids = review.Items.Select(i => i.OriginalScheduleId).OfType<long>().ToArray();
        var current = await db.WorkSchedules.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var changes = new List<WorkSchedulePlanner.Change>();
        foreach (var item in review.Items)
        {
            var before = Deserialize(item.BeforeJson);
            if (before != null && (!current.TryGetValue(before.Id, out var actual) || WorkSchedulePlanner.Version(actual) != WorkSchedulePlanner.Version(before)))
                throw new ArgumentException("Lịch công khai đã thay đổi từ khi tạo bản nháp. Hủy bản nháp này và xếp lại để tránh ghi đè lịch mới.");
            var after = Deserialize(item.AfterJson);
            if (after != null) { after.Id = item.OriginalScheduleId ?? 0; after.Status = WorkScheduleStatus.Published; }
            changes.Add(new(before, after));
        }
        var employeeIds = review.Items.Select(i => i.EmployeeId).Distinct().ToArray();
        var employees = await db.Employees.AsNoTracking().Where(e => employeeIds.Contains(e.EmployeeID) && e.isActive)
            .Select(e => new { e.EmployeeID, e.BranchID }).ToDictionaryAsync(e => e.EmployeeID, ct);
        if (employeeIds.Any(id => !employees.ContainsKey(id))) throw new ArgumentException("Có nhân viên đã ngừng làm việc; cần xếp lại lịch.");
        foreach (var change in changes)
            if ((change.After ?? change.Before!).BranchId != review.BranchId || (employees[(change.After ?? change.Before!).EmployeeId].BranchID != review.BranchId && !((change.After ?? change.Before!).Configuration?.Contains(WorkScheduleRules.DispatchJson) == true)))
                throw new ArgumentException("Nhân viên đã đổi chi nhánh; cần xếp lại lịch.");
        var dates = changes.Select(c => (c.After ?? c.Before!).WorkDate).ToArray();
        var first = dates.Min().AddDays(-6);
        var last = dates.Max().AddDays(6);
        var existing = await db.WorkSchedules.AsNoTracking().Where(s => employeeIds.Contains(s.EmployeeId) && s.WorkDate <= last &&
            (s.WorkDate >= first || !s.IsDayOff && s.Configuration != null && s.Configuration.Contains(WorkScheduleRules.DispatchJson))).ToListAsync(ct);
        existing.RemoveAll(s => s.WorkDate < first && !WorkScheduleRules.Intersects(s, first, last));
        var replaced = ids.ToHashSet();
        var final = existing.Where(s => !replaced.Contains(s.Id)).Concat(changes.Where(c => c.After != null).Select(c => c.After!));
        var byEmployee = final.ToLookup(s => s.EmployeeId);
        foreach (var proposal in changes.Select(c => c.After).OfType<WorkSchedule>())
        foreach (var other in byEmployee[proposal.EmployeeId])
            if (!ReferenceEquals(proposal, other) && WorkScheduleRules.ConflictDates(proposal, other) && WorkScheduleRules.Conflicts(proposal, other))
                throw new ArgumentException("Lịch dự kiến trùng với lịch mới phát sinh. Cần xếp lại trước khi công khai.");
        return new(changes, []);
    }
}
