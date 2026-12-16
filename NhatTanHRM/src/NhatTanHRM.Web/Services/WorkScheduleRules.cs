using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkScheduleRules
{
    // ShiftRules.Json writes this property only for dispatches.
    public const string DispatchJson = "\"isDispatch\":true";
    public static int CycleDay(DateOnly date, DateOnly start, int length, int offset) =>
        (date.DayNumber - start.DayNumber + offset) % length;

    public static bool OccursOn(WorkSchedule schedule, DateOnly date)
    {
        if (schedule.WorkDate == date)
            return true;
        if (schedule.IsDayOff)
            return false;
        return Intersects(schedule, date, date);
    }

    public static bool Intersects(WorkSchedule schedule, DateOnly start, DateOnly end)
    {
        var firstMinute = start.DayNumber * 1440L;
        var endMinute = (end.DayNumber + 1L) * 1440;
        return schedule.IsDayOff ? schedule.WorkDate >= start && schedule.WorkDate <= end :
            Intervals(schedule).Any(interval => interval.Start < endMinute && firstMinute < interval.End);
    }

    public static DateOnly[] Dates(ScheduleCommand command)
    {
        var start = command.Start;
        var end = command.End ?? start;
        if (start < new DateOnly(1900, 1, 8) || end > new DateOnly(9998, 12, 24) ||
            end < start || end.DayNumber - start.DayNumber > 365)
            throw new ArgumentException("Chọn khoảng ngày hợp lệ, tối đa 366 ngày mỗi lần.");

        if (command.Repeat == "none")
            return [start];

        if (command.End is null || command.Interval is < 1 or > 366 ||
            command.Days is null || command.Days.Any(day => day is < 0 or > 6))
            throw new ArgumentException("Chọn ngày kết thúc, khoảng lặp và các thứ hợp lệ.");

        var startWeekOffset = ((int)start.DayOfWeek + 6) % 7;
        return Enumerable.Range(0, end.DayNumber - start.DayNumber + 1)
            .Select(start.AddDays)
            .Where(date =>
            {
                var offset = date.DayNumber - start.DayNumber;
                return command.Repeat switch
                {
                    "range" => true,
                    "daily" => offset % command.Interval == 0,
                    "weekly" => date.DayOfWeek == start.DayOfWeek && offset / 7 % command.Interval == 0,
                    "days" => command.Days.Contains((int)date.DayOfWeek) &&
                        (offset + startWeekOffset) / 7 % command.Interval == 0,
                    _ => throw new ArgumentException("Quy tắc lặp lại không hợp lệ.")
                };
            }).ToArray();
    }

    public static bool Conflicts(WorkSchedule left, WorkSchedule right)
    {
        if (left.EmployeeId != right.EmployeeId)
            return false;

        if (left.IsDayOff || right.IsDayOff)
        {
            if (left.IsDayOff && right.IsDayOff)
                return left.WorkDate == right.WorkDate;

            var dayOff = left.IsDayOff ? left : right;
            var work = left.IsDayOff ? right : left;
            if (dayOff.WorkDate == work.WorkDate)
                return true;

            return OccursOn(work, dayOff.WorkDate);
        }

        return Intervals(left).Any(a => Intervals(right).Any(b => a.Start < b.End && b.Start < a.End));
    }

    public static bool ConflictDates(WorkSchedule left, WorkSchedule right)
    {
        var earlier = left.WorkDate <= right.WorkDate ? left : right;
        var later = ReferenceEquals(earlier, left) ? right : left;
        return later.WorkDate.DayNumber - earlier.WorkDate.DayNumber <= 6 ||
            earlier.Configuration?.Contains(DispatchJson, StringComparison.Ordinal) == true;
    }

    public static void ValidateEndDate(WorkSchedule schedule)
    {
        if (!schedule.IsDayOff && ShiftRules.Read(schedule.Configuration!).Periods
            .Any(period => period.EndDay > DateOnly.MaxValue.DayNumber - schedule.WorkDate.DayNumber))
            throw new ArgumentException("Ngày kết thúc ca vượt phạm vi ngày hợp lệ.");
    }

    private static IEnumerable<(long Start, long End)> Intervals(WorkSchedule schedule)
    {
        var dayStart = schedule.WorkDate.DayNumber * 1440L;
        return ShiftRules.Read(schedule.Configuration!).Periods.Select(period =>
        {
            var (start, end) = ShiftRules.Interval(period);
            return (dayStart + start, dayStart + end);
        });
    }
}
