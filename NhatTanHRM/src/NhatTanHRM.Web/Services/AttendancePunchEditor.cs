using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public sealed class AttendancePunchEditor(ApplicationDbContext db, AuthorizationEngineV2 authorization)
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    public Task<bool> IsAdministratorAsync(string user, CancellationToken ct) => authorization.IsSuperAdminAsync(user, ct);

    private async Task<AttendanceEvent> LoadAsync(string user, long id, int employeeId, CancellationToken ct)
    {
        if (!await IsAdministratorAsync(user, ct)) throw new UnauthorizedAccessException();
        return await db.AttendanceEvents.SingleOrDefaultAsync(e => e.Id == id && e.EmployeeId == employeeId &&
            e.Kind == AttendanceEventKind.Punch && e.OccurredAt != null &&
            (e.Status == AttendanceEventStatus.Mapped || e.Status == AttendanceEventStatus.Recorded), ct)
            ?? throw new RequestRuleException("Không tìm thấy lượt chấm công đã nhận của nhân viên.");
    }

    public async Task<AttendancePunchEditModel> FormAsync(string user, long id, int employeeId, CancellationToken ct)
    {
        var punch = await LoadAsync(user, id, employeeId, ct);
        return new() { Id = id, EmployeeId = employeeId, OriginalTime = punch.OccurredAt,
            LocalTime = punch.OccurredAt!.Value.ToOffset(Vietnam).DateTime };
    }

    public static DateTimeOffset Validate(AttendanceEvent punch, AttendancePunchEditModel form)
    {
        if (punch.Id != form.Id || punch.EmployeeId != form.EmployeeId || punch.OccurredAt != form.OriginalTime)
            throw new DbUpdateConcurrencyException("Lượt chấm công đã thay đổi. Hãy mở lại ngày chấm công.");
        if (form.LocalTime is not { Year: >= 1901 and <= 9997 } local)
            throw new RequestRuleException("Thời điểm chấm công không hợp lệ.");
        return new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Vietnam).ToUniversalTime();
    }

    private async Task RequireOpenPeriodsAsync(int employeeId, DateTimeOffset oldTime, DateTimeOffset newTime, CancellationToken ct)
    {
        var oldDay = DateOnly.FromDateTime(oldTime.ToOffset(Vietnam).DateTime);
        var newDay = DateOnly.FromDateTime(newTime.ToOffset(Vietnam).DateTime);
        // Include overnight/multi-day shifts adjoining the raw punch's calendar day.
        var oldFrom = oldDay.AddDays(-6); var oldUntil = oldDay.AddDays(6);
        var newFrom = newDay.AddDays(-6); var newUntil = newDay.AddDays(6);
        var periods = db.AttendanceClosingPeriods.Where(p =>
            (p.Month <= oldUntil && p.Month.AddMonths(1) > oldFrom || p.Month <= newUntil && p.Month.AddMonths(1) > newFrom) &&
            (db.Employees.Any(e => e.EmployeeID == employeeId && e.BranchID == p.BranchId) ||
             db.WorkSchedules.Any(s => s.EmployeeId == employeeId && s.BranchId == p.BranchId && s.WorkDate >= p.Month && s.WorkDate < p.Month.AddMonths(1)) ||
             db.AttendanceClosingResults.Any(r => r.PeriodId == p.Id && r.EmployeeId == employeeId)));
        if (await periods.AnyAsync(p => p.Level1EditingLocked || p.Status == AttendanceClosingStatus.Closed ||
                p.Status == AttendanceClosingStatus.PendingLevel1 || p.Status == AttendanceClosingStatus.PendingLevel2, ct))
            throw new RequestRuleException("Không được sửa lượt chấm công liên quan kỳ đang duyệt, đã chốt hoặc đã khóa sửa.");
    }

    public async Task SaveAsync(string user, AttendancePunchEditModel form, CancellationToken ct)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var punch = await LoadAsync(user, form.Id, form.EmployeeId, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        var time = Validate(punch, form);
        if (time != punch.OccurredAt)
        {
            await RequireOpenPeriodsAsync(form.EmployeeId, punch.OccurredAt!.Value, time, ct);
            punch.OccurredAt = time;
            // Existing SaveChanges queues attendance recalculation for old/new dates.
            // This action adds no edit history and leaves the received payload/metadata intact.
            await db.SaveChangesAsync(ct);
        }
        if (transaction is not null) await transaction.CommitAsync(ct);
    }
}
