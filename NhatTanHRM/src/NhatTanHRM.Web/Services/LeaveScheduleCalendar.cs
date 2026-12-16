using System.Text.Json;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class LeaveScheduleCalendar
{
    public sealed record Entry(int Id, int EmployeeId, DateTime Start, DateTime End, string? Name);
    public sealed record DayEntry(int Id, int EmployeeId, DateOnly Day, int StartMinute, int EndMinute, string? Name)
    {
        public bool AllDay => StartMinute == 0 && EndMinute == 1440;
    }

    public static IEnumerable<DayEntry> Days(Entry entry, DateOnly first, DateOnly last)
    {
        var rangeStart = first.ToDateTime(TimeOnly.MinValue);
        var rangeEnd = last.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var start = entry.Start > rangeStart ? entry.Start : rangeStart;
        var end = entry.End < rangeEnd ? entry.End : rangeEnd;
        for (var day = start.Date; day < end; day = day.AddDays(1))
        {
            var nextDay = day.AddDays(1);
            var lower = start > day ? start : day;
            var upper = end < nextDay ? end : nextDay;
            if (upper <= lower) yield break;
            yield return new(entry.Id, entry.EmployeeId, DateOnly.FromDateTime(day),
                (int)(lower - day).TotalMinutes, (int)Math.Ceiling((upper - day).TotalMinutes), entry.Name);
        }
    }

    public static string TimeText(int minute) => $"{minute / 60:D2}:{minute % 60:D2}";

    public static DateTime EndOfSchedule(WorkSchedule schedule)
    {
        var origin = schedule.WorkDate.ToDateTime(TimeOnly.MinValue);
        return schedule.IsDayOff ? origin.AddDays(1) : origin.AddMinutes(ShiftRules.Read(schedule.Configuration!)
            .Periods.Max(period => ShiftRules.Interval(period).End));
    }

    public static WorkSchedule? WithLeaveApplied(WorkSchedule schedule, IReadOnlyList<Entry> leaves)
    {
        if (leaves.Count == 0) return schedule;
        var origin = schedule.WorkDate.ToDateTime(TimeOnly.MinValue);
        if (schedule.IsDayOff)
            return leaves.Any(leave => leave.Start <= origin && leave.End >= origin.AddDays(1)) ? null : schedule;

        var shift = ShiftRules.Read(schedule.Configuration!);
        var endOfShift = origin.AddMinutes(shift.Periods.Max(period => ShiftRules.Interval(period).End));
        var masks = leaves.Where(leave => leave.Start < endOfShift && leave.End > origin)
            .Select(leave => (Start: (long)Math.Floor((leave.Start - origin).TotalMinutes),
                End: (long)Math.Ceiling((leave.End - origin).TotalMinutes)))
            .OrderBy(leave => leave.Start).ToArray();
        if (masks.Length == 0) return schedule;

        var remaining = new List<ShiftPeriod>();
        var changed = false;
        long workMinutes = 0;
        foreach (var period in shift.Periods)
        {
            var (start, end) = ShiftRules.Interval(period);
            var cursor = start;
            foreach (var (leaveStart, leaveEnd) in masks)
            {
                if (leaveEnd <= cursor) continue;
                if (leaveStart >= end) break;
                changed = true;
                if (leaveStart > cursor) AddPeriod(period, cursor, leaveStart);
                cursor = Math.Max(cursor, leaveEnd);
                if (cursor >= end) break;
            }
            if (cursor < end) AddPeriod(period, cursor, end);
        }
        if (!changed) return schedule;
        if (remaining.Count == 0) return null;

        return new()
        {
            Id = schedule.Id, EmployeeId = schedule.EmployeeId, BranchId = schedule.BranchId, Branch = schedule.Branch,
            WorkDate = schedule.WorkDate, WorkShiftId = schedule.WorkShiftId, SeriesId = schedule.SeriesId,
            Status = schedule.Status, IsCustomized = schedule.IsCustomized, Note = schedule.Note,
            WorkMinutes = (int)workMinutes,
            Configuration = JsonSerializer.Serialize(shift with { Periods = remaining.ToArray(), WorkCredit = null }, ShiftRules.Json)
        };

        void AddPeriod(ShiftPeriod period, long start, long end)
        {
            var pauses = new List<ShiftBreak>();
            workMinutes += end - start;
            foreach (var pause in period.Breaks)
            {
                var pauseStart = Math.Max(start, ShiftRules.Minute(pause.Start, pause.StartDay));
                var pauseEnd = Math.Min(end, ShiftRules.Minute(pause.End, pause.EndDay));
                if (pauseEnd <= pauseStart) continue;
                pauses.Add(new(TimeText((int)(pauseStart % 1440)), TimeText((int)(pauseEnd % 1440)),
                    (int)(pauseStart / 1440), (int)(pauseEnd / 1440), pause.Paid));
                if (!pause.Paid) workMinutes -= pauseEnd - pauseStart;
            }
            remaining.Add(new(TimeText((int)(start % 1440)), TimeText((int)(end % 1440)), (int)(start / 1440),
                (int)(end / 1440), period.CheckIn, period.CheckOut, pauses.ToArray()));
        }
    }
}
