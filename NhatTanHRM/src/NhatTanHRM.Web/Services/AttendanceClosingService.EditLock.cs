using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed partial class AttendanceClosingService
{
    private async Task<bool> IsLevel2Async(string user, AttendanceClosingPeriod period, CancellationToken ct)
    {
        if (!await Can(user, "View", period.BranchId, ct) || !await Can(user, "Approve", period.BranchId, ct)) return false;
        var actor = await ActorEmployee(user, ct);
        if (actor == null) return false;
        var latest = await db.ApprovalInstances.AsNoTracking()
            .Where(i => i.AttendanceClosingVersion != null && i.AttendanceClosingVersion.PeriodId == period.Id)
            .OrderByDescending(i => i.Id).Select(i => new { i.Id, i.Status }).FirstOrDefaultAsync(ct);
        if (latest?.Status == ApprovalInstanceStatus.Pending)
            return await db.ApprovalInstances.AnyAsync(i => i.Id == latest.Id && i.Steps.Any(s => s.StepOrder == 2 &&
                s.Approvers.Any(a => a.EmployeeId == actor && a.UserId == user)), ct);
        var config = await workflow.ResolveAsync(period.BranchId, actor.Value, ApprovalRequestTypes.AttendanceClosing, ct);
        return config?.Steps.Any(s => s.StepOrder == 2 && s.Approvers.Any(a => a.EmployeeId == actor)) == true;
    }

    private async Task<bool> MayEditLockedAsync(string user, AttendanceClosingPeriod period, CancellationToken ct) =>
        !period.Level1EditingLocked || await IsLevel2Async(user, period, ct);

    private async Task CheckEditLockAsync(string user, AttendanceClosingPeriod period, CancellationToken ct)
    {
        if (!await MayEditLockedAsync(user, period, ct))
            throw new RequestRuleException("Người duyệt cấp 2 đã khóa sửa công. Cấp 1 không thể sửa hoặc thu hồi bảng công; cần cấp 2 mở khóa.");
    }

    public async Task CheckSourceEditAsync(string user, int branch, DateOnly day, CancellationToken ct)
    {
        using var metadata = db.SuspendAuthorizationScopeV2();
        var month = new DateOnly(day.Year, day.Month, 1);
        var period = await db.AttendanceClosingPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.BranchId == branch && p.Month == month, ct);
        if (period != null) await CheckEditLockAsync(user, period, ct);
    }

    public async Task SetEditLockAsync(string user, AttendanceClosingCommand command, bool locked, CancellationToken ct)
    {
        await Require(user, "Approve", command.BranchId, ct);
        var reason = Reason(command.Reason);
        using var metadata = db.SuspendAuthorizationScopeV2();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var period = await Period(command.BranchId, Month(command.Year, command.Month), command.RowVersion, false, ct);
        if (!await IsLevel2Async(user, period, ct)) throw new UnauthorizedAccessException("Chỉ người được phân công duyệt cấp 2 được khóa hoặc mở khóa sửa công.");
        var before = new { period.Level1EditingLocked, period.EditLockedAt, period.EditLockedBy };
        period.Level1EditingLocked = locked;
        period.EditLockedAt = locked ? Now : null;
        period.EditLockedBy = locked ? user : null;
        Audit(period, user, locked ? "LockLevel1Editing" : "UnlockLevel1Editing", reason, before,
            new { period.Level1EditingLocked, period.EditLockedAt, period.EditLockedBy });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
