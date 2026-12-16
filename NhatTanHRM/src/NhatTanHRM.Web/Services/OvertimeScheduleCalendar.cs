using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class OvertimeScheduleCalendar
{
    public sealed record Entry(int Id, int EmployeeId, DateTime Start, DateTime End, DateTime? BreakStart, int? BreakMinutes);

    public static IQueryable<Entry> Approved(IQueryable<WorkRequest> requests, DateOnly first, DateOnly last)
    {
        var from = first.ToDateTime(TimeOnly.MinValue);
        var to = last.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return requests.Where(row => row.Kind == WorkRequestKind.Overtime && row.Status == WorkRequestStatus.Approved &&
                row.ApprovedMinutes > 0 && row.ApprovedStart.HasValue && row.ApprovedEnd.HasValue &&
                row.ApprovedStart < to && row.ApprovedEnd > from && row.ApprovedEnd > row.ApprovedStart)
            .OrderBy(row => row.ApprovedStart).ThenBy(row => row.Id)
            .Select(row => new Entry(row.Id, row.EmployeeId, row.ApprovedStart!.Value, row.ApprovedEnd!.Value,
                row.RequestedBreakStart, row.RequestedBreakMinutes));
    }

    public static IEnumerable<LeaveScheduleCalendar.DayEntry> Days(Entry actual, DateOnly first, DateOnly last)
    {
        var entry = new LeaveScheduleCalendar.Entry(actual.Id, actual.EmployeeId, actual.Start, actual.End, "Tăng ca");
        if (actual.BreakStart is not { } pause || actual.BreakMinutes is not > 0 ||
            pause < actual.Start || pause >= actual.End || actual.BreakMinutes > (actual.End - pause).TotalMinutes)
            return LeaveScheduleCalendar.Days(entry, first, last);

        return LeaveScheduleCalendar.Days(entry with { End = pause }, first, last)
            .Concat(LeaveScheduleCalendar.Days(entry with { Start = pause.AddMinutes(actual.BreakMinutes.Value) }, first, last));
    }
}
