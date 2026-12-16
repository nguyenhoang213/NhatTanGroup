using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Attendance;

internal static class AttendanceClosingRosterChecks
{
    public static void Run(Action<bool, string> check)
    {
        var month = new DateOnly(2026, 11, 1);
        var empty = new PersonalAttendanceViewModel(month,
            new Dictionary<DateOnly, IReadOnlyList<WorkSchedule>>(), new Dictionary<DateOnly, IReadOnlyList<DateTimeOffset>>(),
            new Dictionary<DateOnly, IReadOnlyList<string>>(), new Dictionary<DateOnly, IReadOnlyList<string>>(),
            new Dictionary<DateOnly, IReadOnlyList<PersonalShiftResult>>());
        var source = new AttendanceSourceBatch(new Dictionary<int, PersonalAttendanceViewModel> { [1] = empty }, [], [], [], [], new HashSet<DateOnly>());
        var defaults = AttendanceClosingProjection.Build(1, month, empty, source, []);
        check(defaults.Summary.Days.Count == 30 && defaults.Issues.All(i => i.Code is not ("Employment" or "EmploymentChanged")),
            "Closing roster: month is available without employment confirmation");
        var joined = AttendanceClosingProjection.Build(1, month, empty, source, [], month.AddDays(14));
        check(joined.Summary.Days.Count == 16 && joined.Summary.Days.First().Day.Day == 15,
            "Closing roster: exclude days before recorded start date");
        check(AttendanceClosingProjection.Build(1, month, empty, source, [], month.AddMonths(1)).Summary.Days.Count == 0,
            "Closing roster: future start cannot create days in an earlier month");
        var legacy = new AttendanceClosingConfirmation { EmployeeId = 1, Day = month, Kind = AttendanceClosingConfirmationKind.Employment, Eligible = false };
        check(AttendanceClosingProjection.Build(1, month, empty, source, [legacy]).Summary.Days.Count == 30,
            "Closing roster: retired confirmation does not gate current-branch days");
        var holidaySource = source with { HolidayDates = new HashSet<DateOnly> { month.AddDays(2) } };
        check(AttendanceClosingProjection.Build(1, month, empty, holidaySource, []).Issues.Any(i => i.Code == "Holiday" && i.Blocking),
            "Closing roster: holiday entitlement still requires confirmation");
        var holiday = new AttendanceClosingConfirmation { EmployeeId = 1, Day = month.AddDays(2), Kind = AttendanceClosingConfirmationKind.Holiday, Eligible = true, Credit = .75m };
        var entitled = AttendanceClosingProjection.Build(1, month, empty, holidaySource, [holiday]);
        check(entitled.Summary.Days.Single(d => d.Day == holiday.Day).Total == .75m && entitled.Issues.All(i => i.Code != "Holiday"),
            "Closing roster: explicit holiday credit works without employment verification");
        var configuration = new ShiftConfiguration("Roster", null, "#dc2626", 1m, 0, 0, 0, 0, 0, 0,
            [new ShiftPeriod("08:00", "17:00", 0, 0, true, true, [])]);
        var schedule = new WorkSchedule { Id = 1, WorkDate = month, WorkMinutes = 540,
            Configuration = System.Text.Json.JsonSerializer.Serialize(configuration, ShiftRules.Json) };
        var missing = PersonalAttendanceCalculator.Calculate([schedule], [], []);
        var report = empty with { Shifts = new Dictionary<DateOnly, IReadOnlyList<PersonalShiftResult>> { [month] = missing },
            Schedules = new Dictionary<DateOnly, IReadOnlyList<WorkSchedule>> { [month] = [schedule] } };
        var projected = AttendanceClosingProjection.Build(1, month, report, source with { Schedules = [schedule] }, []);
        check(projected.Summary.Days.First().Actual is null && projected.Issues.Any(i => i.Code == "MissingPunch" && i.Blocking),
            "Closing roster: removing employment verification never fills missing punches");
        var full = PersonalAttendanceCalculator.Calculate([schedule],
            [new DateTimeOffset(2026, 11, 1, 8, 0, 0, TimeSpan.FromHours(7)), new DateTimeOffset(2026, 11, 1, 17, 0, 0, TimeSpan.FromHours(7))], []).Single();
        var completeReport = report with { Shifts = new Dictionary<DateOnly, IReadOnlyList<PersonalShiftResult>> { [month] = [full] } };
        var fullSource = source with { Schedules = [schedule] };
        var normal = AttendanceClosingProjection.Build(1, month, completeReport, fullSource, []).Summary.Days.First();
        check(!normal.HasCorrection, "Closing correction: normal complete day is not marked corrected");
        check(AttendanceClosingProjection.Tooltip(normal) == "Số công: 1\nGiờ vào: 08:00\nGiờ ra: 17:00",
            "Closing tooltip: credit and effective Vietnam times appear on separate lines");
        var explainedDay = normal with { CheckOutExplained = true, CheckOutExplanationReason = "Quên chấm công" };
        check(AttendanceClosingProjection.Tooltip(explainedDay).EndsWith("Giờ ra: 17:00 (Quên chấm công)"),
            "Closing tooltip: show actual explanation reason on the changed marker");
        check(!AttendanceClosingProjection.Tooltip(explainedDay with { CheckOutExplained = false }).Contains("Quên chấm công"),
            "Closing tooltip: do not label an unchanged marker with an explanation reason");
        var correction = new AttendanceClosingConfirmation { EmployeeId = 1, Day = month, Kind = AttendanceClosingConfirmationKind.Adjustment,
            Credit = normal.Total, BasisJson = AttendanceClosingProjection.Write(new { actual = normal.Actual, paidLeave = normal.PaidLeave,
                holiday = normal.Holiday, total = normal.Total, shifts = new[] { full } }) };
        var corrected = AttendanceClosingProjection.Build(1, month, completeReport, fullSource, [correction]).Summary.Days.First();
        check(corrected.HasCorrection && corrected.Adjustment == 0m && corrected.Total == corrected.Planned,
            "Closing correction: valid adjustment remains visible even with zero credit delta");
        correction.BasisJson = "outdated";
        var stale = AttendanceClosingProjection.Build(1, month, completeReport, fullSource, [correction]);
        check(!stale.Summary.Days.First().HasCorrection && stale.Issues.Any(i => i.Code == "AdjustmentChanged" && i.Blocking),
            "Closing correction: stale adjustment requires review instead of marking resolved");
        foreach (var status in new[] { WorkRequestStatus.Approved, WorkRequestStatus.Pending, WorkRequestStatus.Rejected })
        {
            var explained = full with { Periods = full.Periods.Select(p => p with { ExplanationStatus = status, ExplanationConflict = false }).ToArray() };
            var explainedReport = completeReport with { Shifts = new Dictionary<DateOnly, IReadOnlyList<PersonalShiftResult>> { [month] = [explained] } };
            check(AttendanceClosingProjection.Build(1, month, explainedReport, fullSource, []).Summary.Days.First().HasCorrection == (status == WorkRequestStatus.Approved),
                "Closing correction: explanation status " + status);
        }
    }
}
