using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed class PersonalAttendanceReport(ApplicationDbContext db)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public async Task<PersonalAttendanceViewModel> BuildAsync(int employeeId, DateOnly start, CancellationToken ct)
    {
        var confirmations = await db.AttendanceClosingConfirmations.AsNoTracking().Where(c => c.EmployeeId == employeeId &&
            c.Period.Month == start && c.Kind == AttendanceClosingConfirmationKind.Holiday &&
            db.Employees.Any(employee => employee.EmployeeID == employeeId && employee.BranchID == c.Period.BranchId &&
                (!employee.StartDate.HasValue || c.Day >= DateOnly.FromDateTime(employee.StartDate.Value)))).ToListAsync(ct);
        return (await BuildManyAsync([employeeId], start, ct, confirmations)).Reports[employeeId];
    }

    public async Task<AttendanceSourceBatch> BuildManyAsync(int[] employeeIds, DateOnly start, CancellationToken ct,
        IReadOnlyList<AttendanceClosingConfirmation>? confirmations = null, bool calculate = true)
    {
        var end = start.AddMonths(1);
        var first = start.AddDays(-6);
        var endDate = end.AddDays(6);
        var from = new DateTimeOffset(first.ToDateTime(TimeOnly.MinValue), VietnamOffset).ToUniversalTime();
        var to = new DateTimeOffset(endDate.ToDateTime(TimeOnly.MinValue), VietnamOffset).ToUniversalTime();

        var schedules = await WorkScheduleRangeQuery.InRange(db, db.WorkSchedules.AsNoTracking(), first, endDate.AddDays(-1))
            .Where(row => employeeIds.Contains(row.EmployeeId) &&
                (row.WorkDate >= first || !row.IsDayOff && row.Configuration != null && row.Configuration.Contains(WorkScheduleRules.DispatchJson)) &&
                (row.Status == WorkScheduleStatus.Published || row.Status == WorkScheduleStatus.Locked))
            .OrderBy(row => row.WorkDate).ToListAsync(ct);
        var scheduleIds = schedules.Select(row => row.Id).ToArray();
        // The configured windows, rather than the six-day schedule-overlap buffer,
        // determine which raw punches can be candidates for the loaded shifts.
        foreach (var schedule in schedules.Where(s => !s.IsDayOff && s.Configuration != null))
        {
            var (earliest, latest) = PersonalAttendanceCalculator.ReceivingEnvelope(schedule);
            if (earliest < from) from = earliest;
            if (latest >= to) to = latest == DateTimeOffset.MaxValue ? latest : latest.AddTicks(1);
        }
        var explanationRows = await db.WorkRequests.AsNoTracking()
            .Where(row => row.Kind == WorkRequestKind.AttendanceExplanation &&
                employeeIds.Contains(row.EmployeeId) && row.AttendanceExplanation != null &&
                scheduleIds.Contains(row.AttendanceExplanation.WorkScheduleId))
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => new AttendancePeriodAdjustment(row.Id, row.Status,
                row.AttendanceExplanation!.WorkScheduleId, row.AttendanceExplanation.PeriodIndex,
                row.AttendanceExplanation.ExpectedStart, row.AttendanceExplanation.ExpectedEnd,
                row.AttendanceExplanation.OriginalCheckIn, row.AttendanceExplanation.OriginalCheckOut,
                row.AttendanceExplanation.ApprovedCheckIn, row.AttendanceExplanation.ApprovedCheckOut,
                row.AttendanceExplanation.ExcuseLateArrival,
                row.AttendanceExplanation.ExcuseEarlyDeparture,
                row.AttendanceExplanation.ScheduleFingerprint, row.Reason)).ToListAsync(ct);
        var punchEvidence = await db.AttendanceEvents.AsNoTracking()
            .Where(row => row.EmployeeId.HasValue && employeeIds.Contains(row.EmployeeId.Value) && row.Kind == AttendanceEventKind.Punch &&
                (row.Status == AttendanceEventStatus.Mapped || row.Status == AttendanceEventStatus.Recorded) &&
                row.OccurredAt >= from && (row.OccurredAt < to || to == DateTimeOffset.MaxValue && row.OccurredAt == to))
            .OrderBy(row => row.OccurredAt).ThenBy(row => row.Id)
            .Select(row => new AttendancePunchEvidence(row.Id, row.OccurredAt!.Value, row.DeviceId, row.BranchId, row.EmployeeId!.Value)).ToListAsync(ct);
        var requests = await db.WorkRequests.AsNoTracking()
            .Where(row => employeeIds.Contains(row.EmployeeId) && (row.Status == WorkRequestStatus.Approved || row.Status == WorkRequestStatus.Pending) &&
                (row.Kind == WorkRequestKind.Leave || row.Kind == WorkRequestKind.Overtime) &&
                row.StartsAt < endDate.ToDateTime(TimeOnly.MinValue) && row.EndsAt >= first.ToDateTime(TimeOnly.MinValue))
            .Select(row => new AttendanceRequestEvidence(row.Id, row.EmployeeId, row.BranchId, row.Kind, row.Status,
                row.StartsAt, row.EndsAt, row.LeaveTypeName, row.FullDay, row.PaidLeave, row.ApprovedMinutes,
                row.ActualMinutes, row.NightMinutes, row.Reason, row.OvertimePayrollSnapshot,
                row.ApprovedStart, row.ApprovedEnd, row.RequestedBreakStart, row.RequestedBreakMinutes,
                row.ActualStart, row.ActualEnd, row.ActualBreakStart, row.ActualBreakMinutes, row.PayrollMinutes)).ToListAsync(ct);

        var holidayRanges = await CompanyHolidayCalendar.ActiveInRange(db, first, endDate.AddDays(-1))
            .Select(row => new { row.StartsOn, row.EndsOn }).ToListAsync(ct);
        var holidayDates = new HashSet<DateOnly>();
        foreach (var range in holidayRanges)
            for (var day = range.StartsOn > first ? range.StartsOn : first; day <= range.EndsOn && day < endDate; day = day.AddDays(1))
                holidayDates.Add(day);

        var batchSchedules = schedules.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        var batchPunches = punchEvidence.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        var batchRequests = requests.GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        var bySchedule = explanationRows.GroupBy(row => row.WorkScheduleId).ToDictionary(group => group.Key, group => group.ToList());
        var batchConfirmations = (confirmations ?? []).GroupBy(row => row.EmployeeId).ToDictionary(group => group.Key, group => group.ToList());
        PersonalAttendanceViewModel Render(int employeeId)
        {
            var schedules = batchSchedules.GetValueOrDefault(employeeId) ?? [];
            var punchEvidence = batchPunches.GetValueOrDefault(employeeId) ?? [];
            var punches = punchEvidence.Select(row => row.OccurredAt).ToList();
            var requests = (batchRequests.GetValueOrDefault(employeeId) ?? []).Where(row => row.Status == WorkRequestStatus.Approved).ToList();
            var explanationRows = schedules.SelectMany(row => bySchedule.GetValueOrDefault(row.Id) ?? []).ToList();
            var eligibleHolidays = (batchConfirmations.GetValueOrDefault(employeeId) ?? []).Where(row => row.Kind == AttendanceClosingConfirmationKind.Holiday && row.Eligible).Select(row => row.Day).ToArray();
        var leaveDays = new Dictionary<DateOnly, List<string>>();
        var overtimeDays = new Dictionary<DateOnly, List<string>>();
        foreach (var request in requests)
        {
            if (request.Kind != WorkRequestKind.Leave &&
                request.Kind != WorkRequestKind.Overtime)
                continue;
            var last = request.EndsAt > request.StartsAt ? request.EndsAt.AddTicks(-1) : request.EndsAt;
            for (var day = DateOnly.FromDateTime(request.StartsAt); day <= DateOnly.FromDateTime(last) && day < endDate; day = day.AddDays(1))
            {
                if (day < first) continue;
                var target = request.Kind == WorkRequestKind.Leave ? leaveDays : overtimeDays;
                if (!target.TryGetValue(day, out var labels)) target[day] = labels = [];
                var crossesMidnight = request.StartsAt.Date != request.EndsAt.Date;
                var format = crossesMidnight ? "HH:mm(dd-MM)" : "HH:mm";
                var timeRange = $"{request.StartsAt.ToString(format)}–{request.EndsAt.ToString(format)}";
                if (request.Kind == WorkRequestKind.Leave)
                {
                    var leaveName = request.LeaveTypeName ?? "Nghỉ phép";
                    labels.Add(request.FullDay ? $"{leaveName} · Cả ngày" : $"{leaveName} · {timeRange}");
                }
                else
                {
                    var label = $"Tăng ca · {timeRange}";
                    if (request.ApprovedMinutes is { } approved) label += $" · Duyệt {approved} phút";
                    if (request.ActualMinutes is { } actual) label += $" · Thực tế {actual} phút";
                    labels.Add(label);
                }
            }
        }
        var shifts = PersonalAttendanceCalculator.Calculate(schedules, punches,
            requests.Where(row => row.Kind == WorkRequestKind.Leave).Select(row => (row.StartsAt, row.EndsAt)),
            explanationRows.Where(row => row.Status is WorkRequestStatus.Pending or WorkRequestStatus.Approved or WorkRequestStatus.Rejected)
                .GroupBy(row => (row.WorkScheduleId, row.PeriodIndex))
                .Select(group => group.First()),
            requests.Where(row => row.Kind == WorkRequestKind.Leave && row.PaidLeave)
                .Select(row => (row.StartsAt, row.EndsAt)), holidayCalendar: holidayDates, confirmedEligibleHolidayDays: eligibleHolidays);
        return new PersonalAttendanceViewModel(start,
            schedules.GroupBy(row => row.WorkDate).ToDictionary(group => group.Key, group => (IReadOnlyList<WorkSchedule>)group.ToList()),
            punches.GroupBy(value => DateOnly.FromDateTime(value.ToOffset(VietnamOffset).DateTime))
                .ToDictionary(group => group.Key, group => (IReadOnlyList<DateTimeOffset>)group.ToList()),
            leaveDays.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value),
            overtimeDays.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<string>)pair.Value),
            shifts.GroupBy(row => row.WorkDate).ToDictionary(group => group.Key,
                group => (IReadOnlyList<PersonalShiftResult>)group.ToList()))
            {
                PunchEvidence = punchEvidence, HolidayCalendarDates = holidayDates,
                OvertimeEvidence = requests.Where(r => r.Kind == WorkRequestKind.Overtime).ToArray(),
                UnscheduledHolidayCredits = (batchConfirmations.GetValueOrDefault(employeeId) ?? [])
                    .Where(c => c.Kind == AttendanceClosingConfirmationKind.Holiday && c.Eligible && c.Credit.HasValue &&
                        holidayDates.Contains(c.Day) && !schedules.Any(s => !s.IsDayOff && s.WorkDate == c.Day))
                    .ToDictionary(c => c.Day, c => c.Credit!.Value)
            };
        }
        return new AttendanceSourceBatch(calculate ? employeeIds.ToDictionary(id => id, Render) : new Dictionary<int, PersonalAttendanceViewModel>(), schedules, punchEvidence,
            requests, explanationRows, holidayDates);
    }
}

public sealed record AttendanceRequestEvidence(int Id, int EmployeeId, int BranchId, WorkRequestKind Kind,
    WorkRequestStatus Status, DateTime StartsAt, DateTime EndsAt, string? LeaveTypeName, bool FullDay,
    bool PaidLeave, int? ApprovedMinutes, int? ActualMinutes, int? NightMinutes, string Reason, string? OvertimePayrollSnapshot,
    DateTime? ApprovedStart = null, DateTime? ApprovedEnd = null, DateTime? RequestedBreakStart = null, int? RequestedBreakMinutes = null,
    DateTime? ActualStart = null, DateTime? ActualEnd = null, DateTime? ActualBreakStart = null, int? ActualBreakMinutes = null, int? PayrollMinutes = null);

public sealed record AttendanceSourceBatch(IReadOnlyDictionary<int, PersonalAttendanceViewModel> Reports,
    IReadOnlyList<WorkSchedule> Schedules, IReadOnlyList<AttendancePunchEvidence> Punches,
    IReadOnlyList<AttendanceRequestEvidence> Requests, IReadOnlyList<AttendancePeriodAdjustment> Explanations,
    IReadOnlySet<DateOnly> HolidayDates);
