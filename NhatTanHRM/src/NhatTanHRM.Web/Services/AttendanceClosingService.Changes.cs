using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using static NhatTanHRM.Services.AttendanceClosingProjection;

namespace NhatTanHRM.Services;

public sealed partial class AttendanceClosingService
{
    private async Task<bool> RecordDifferencesAsync(AttendanceClosingPeriod period, long versionId, int[]? employees, CancellationToken ct)
    {
        var saved = await db.AttendanceClosingResults.AsNoTracking().Where(r => r.VersionId == versionId &&
            (employees == null || employees.Contains(r.EmployeeId))).ToArrayAsync(ct);
        var people = await Candidates(period, ct);
        if (employees is not null) people = people.Where(p => employees.Contains(p.Id)).ToArray();
        var ids = saved.Select(r => r.EmployeeId).Union(people.Select(p => p.Id)).ToArray();
        var confirmations = await db.AttendanceClosingConfirmations.AsNoTracking().Where(c => c.PeriodId == period.Id && ids.Contains(c.EmployeeId)).ToListAsync(ct);
        var current = await report.BuildManyAsync(ids, period.Month, ct, confirmations);
        var prior = await ReadDifferences(period, ct);
        var changes = prior.Version == period.LatestVersion ? prior.Changes.ToList() : [];
        foreach (var row in saved)
        {
            changes.RemoveAll(c => c.EmployeeId == row.EmployeeId);
            var person = people.SingleOrDefault(p => p.Id == row.EmployeeId);
            if (person is not null && row.SourceJson == Source(person, current, confirmations)) continue;
            var before = Read<AttendanceClosingSummary>(row.SummaryJson).Days.ToDictionary(d => d.Day);
            var after = person is null ? new Dictionary<DateOnly, AttendanceClosingDay>() :
                Build(row.EmployeeId, period.Month, current.Reports[row.EmployeeId], current, confirmations, StartsOn(person)).Summary.Days.ToDictionary(d => d.Day);
            foreach (var day in before.Keys.Union(after.Keys).Order())
            {
                var oldDay = before.GetValueOrDefault(day); var newDay = after.GetValueOrDefault(day);
                if (Write(oldDay) != Write(newDay)) changes.Add(new(row.EmployeeId, row.EmployeeName, day, oldDay?.Total, newDay?.Total,
                    "Thay đổi kết quả từ lịch, lượt chấm, đơn từ hoặc căn cứ đã xác nhận."));
            }
            if (!changes.Any(c => c.EmployeeId == row.EmployeeId)) changes.Add(new(row.EmployeeId, row.EmployeeName, null, null, null,
                "Căn cứ lịch, lượt chấm, đơn từ hoặc chi nhánh nhân viên thay đổi; tổng công có thể chưa thay đổi."));
        }
        foreach (var person in people.Where(p => saved.All(r => r.EmployeeId != p.Id)))
        {
            changes.RemoveAll(c => c.EmployeeId == person.Id);
            changes.Add(new(person.Id, person.Name, null, null, null, "Có nhân viên mới thuộc chi nhánh, chưa nằm trong phiên bản đã gửi duyệt."));
        }
        db.AuditLogs.Add(new AuditLog { EntityName = nameof(AttendanceClosingPeriod), EntityID = period.Id.ToString(),
            Action = "SourceChanged", Description = "Đối chiếu nguồn với phiên bản đang duyệt/đã chốt; giữ nguyên snapshot.",
            NewValues = Write(new AttendanceClosingChangeSet(period.LatestVersion, changes)) });
        return changes.Count > 0;
    }
    private async Task<AttendanceClosingChangeSet> ReadDifferences(AttendanceClosingPeriod period, CancellationToken ct)
    {
        var json = await db.AuditLogs.AsNoTracking().Where(a => a.EntityName == nameof(AttendanceClosingPeriod) && a.EntityID == period.Id.ToString() && a.Action == "SourceChanged")
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.AuditLogID).Select(a => a.NewValues).FirstOrDefaultAsync(ct);
        return json is null ? new(period.LatestVersion, []) : Read<AttendanceClosingChangeSet>(json);
    }
    public async Task<AttendanceClosingChangeSet> ChangesAsync(string user, int branch, DateOnly month, CancellationToken ct)
    {
        await Require(user, "View", branch, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        var period = await db.AttendanceClosingPeriods.AsNoTracking().SingleOrDefaultAsync(p => p.BranchId == branch && p.Month == month, ct)
            ?? throw new RequestRuleException("Kỳ công không tồn tại.");
        var changes = await ReadDifferences(period, ct);
        return changes.Version == period.LatestVersion ? changes : new(period.LatestVersion, []);
    }
}
