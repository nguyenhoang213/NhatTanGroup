using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed class RequestRuleException(string message) : Exception(message);

public static class WorkRequestRules
{
    public static string DefaultOvertimeLabel(OvertimeDayType type) => type switch
    {
        OvertimeDayType.Rest => "Ngày nghỉ",
        OvertimeDayType.Holiday => "Ngày lễ",
        _ => "Ngày thường"
    };

    public static async Task<Dictionary<OvertimeDayType, string>> OvertimeLabels(ApplicationDbContext db, CancellationToken ct)
    {
        var labels = await db.OvertimeTypeLabels.AsNoTracking().ToDictionaryAsync(row => row.DayType, row => row.Name, ct);
        return Enum.GetValues<OvertimeDayType>().ToDictionary(type => type,
            type => labels.GetValueOrDefault(type) ?? DefaultOvertimeLabel(type));
    }

    public static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public static (DateTime Start, DateTime End) Interval(WorkRequestForm form)
    {
        if (form.From is not { Year: >= 1900 and <= 9998 } first || form.To is not { Year: >= 1900 and <= 9998 } last ||
            last < first || last.DayNumber - first.DayNumber >= 366)
            throw new RequestRuleException("Chọn khoảng ngày hợp lệ, tối đa 366 ngày.");
        if (form.IsFullDayLeave)
            return (first.ToDateTime(TimeOnly.MinValue), last.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (form.StartTime is not { } start || form.EndTime is not { } end)
            throw new RequestRuleException("Nhập giờ bắt đầu và kết thúc.");
        var interval = (Start: first.ToDateTime(start), End: last.ToDateTime(end));
        if (interval.End <= interval.Start)
            throw new RequestRuleException("Thời điểm kết thúc phải sau thời điểm bắt đầu.");
        if (form.Kind == WorkRequestKind.Overtime && interval.End - interval.Start > TimeSpan.FromDays(1))
            throw new RequestRuleException("Mỗi đăng ký tăng ca nhập một khoảng tối đa 24 giờ.");
        return interval;
    }

    public static DateTimeOffset Utc(DateTime local) =>
        new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), VietnamOffset).ToUniversalTime();

    public static WorkRequestStatus Decision(WorkRequestStatus current, string action, bool reviewer)
    {
        if (current == WorkRequestStatus.Pending)
            return action switch
            {
                "approve" when reviewer => WorkRequestStatus.Approved,
                "reject" when reviewer => WorkRequestStatus.Rejected,
                "cancel" => WorkRequestStatus.Cancelled,
                _ => throw new RequestRuleException("Thao tác không hợp lệ.")
            };
        if (current == WorkRequestStatus.Approved && action == "cancel" && reviewer)
            return WorkRequestStatus.Cancelled;
        throw new RequestRuleException("Trạng thái hiện tại không cho phép thao tác này.");
    }

    public static decimal AdjustUsedLeave(decimal granted, decimal used, decimal change)
    {
        var result = used + change;
        if (result < 0 || result > granted)
            throw new RequestRuleException("Số dư phép của năm và đơn vị tương ứng không đủ hoặc không hợp lệ.");
        return result;
    }

    public static int ActualOvertimeMinutes(DateTime start, DateTime end, int pause)
    {
        var elapsed = end - start;
        if (elapsed <= TimeSpan.Zero || elapsed > TimeSpan.FromDays(1) || pause < 0 || (int)elapsed.TotalMinutes <= pause)
            throw new RequestRuleException("Hai lượt chấm công và số phút nghỉ phải tạo thành khoảng làm việc hợp lệ, tối đa 24 giờ.");
        return (int)elapsed.TotalMinutes - pause;
    }

    public static async Task<List<WorkSchedule>> Schedules(ApplicationDbContext db, int employee, DateTime start, DateTime end,
        CancellationToken ct)
    {
        var first = DateOnly.FromDateTime(start);
        var last = DateOnly.FromDateTime(end.AddTicks(-1));
        var lookback = first.AddDays(-6);
        var candidates = await db.WorkSchedules.AsNoTracking().Include(item => item.Branch)
            .Where(item => item.EmployeeId == employee && !item.IsDayOff && item.Status != WorkScheduleStatus.Draft &&
                item.WorkDate <= last && (item.WorkDate >= lookback || item.Configuration!.Contains(WorkScheduleRules.DispatchJson)))
            .OrderBy(item => item.WorkDate).ThenBy(item => item.Id).ToListAsync(ct);
        return candidates.Where(item => WorkScheduleRules.Intersects(item, first, last)).ToList();
    }

    public static (int Minutes, int Days, decimal? Credits) LeaveImpact(IEnumerable<WorkSchedule> schedules, DateTime start, DateTime end)
    {
        var total = 0;
        var dates = new HashSet<DateOnly>();
        decimal credits = 0;
        var creditsKnown = true;
        foreach (var schedule in schedules)
        {
            var shift = ShiftRules.Read(schedule.Configuration!);
            var origin = schedule.WorkDate.ToDateTime(TimeOnly.MinValue);
            var contributed = false;
            foreach (var period in shift.Periods)
            {
                var (from, to) = ShiftRules.Interval(period);
                var clippedStart = Max(start, origin.AddMinutes(from));
                var clippedEnd = Min(end, origin.AddMinutes(to));
                if (clippedEnd <= clippedStart) continue;
                for (var day = clippedStart.Date; day <= clippedEnd.AddTicks(-1).Date; day = day.AddDays(1))
                {
                    var dayStart = Max(clippedStart, day);
                    var dayEnd = Min(clippedEnd, day.AddDays(1));
                    var time = dayEnd - dayStart;
                    foreach (var pause in period.Breaks.Where(pause => !pause.Paid))
                    {
                        var pauseStart = Max(dayStart, origin.AddMinutes(ShiftRules.Minute(pause.Start, pause.StartDay)));
                        var pauseEnd = Min(dayEnd, origin.AddMinutes(ShiftRules.Minute(pause.End, pause.EndDay)));
                        if (pauseEnd > pauseStart) time -= pauseEnd - pauseStart;
                    }
                    var minutes = (int)time.TotalMinutes;
                    if (minutes <= 0) continue;
                    total = checked(total + minutes);
                    dates.Add(DateOnly.FromDateTime(day));
                    contributed = true;
                }
            }
            if (contributed && shift.WorkCredit is { } credit) credits += credit;
            else if (contributed) creditsKnown = false;
        }
        return (total, dates.Count, creditsKnown ? credits : null);
    }

    public static decimal LeaveQuantity(RequestUnit unit, bool fullDay, (int Minutes, int Days, decimal? Credits) impact,
        decimal? confirmed, DateTime start = default, DateTime end = default)
    {
        if (impact.Minutes <= 0)
        {
            if (end <= start) throw new RequestRuleException("Khoảng nghỉ không hợp lệ.");
            var maximumWithoutSchedule = unit switch
            {
                RequestUnit.Hour => (end - start).Ticks / (decimal)TimeSpan.TicksPerHour,
                RequestUnit.Day => (end.AddTicks(-1).Date - start.Date).Days + 1,
                _ => 99999999.9999m
            };
            return ConfirmedLeaveQuantity(confirmed, maximumWithoutSchedule);
        }
        if (unit == RequestUnit.Hour) return decimal.Round(impact.Minutes / 60m, 4, MidpointRounding.AwayFromZero);
        if (unit == RequestUnit.Day && fullDay) return impact.Days;
        if (unit == RequestUnit.WorkCredit && impact.Credits is null)
            throw new RequestRuleException("Ca liên quan chưa có số công quy đổi. Kiểm tra lịch trước khi duyệt.");
        var maximum = unit == RequestUnit.Day ? impact.Days : impact.Credits!.Value;
        return ConfirmedLeaveQuantity(confirmed, maximum);
    }

    private static decimal ConfirmedLeaveQuantity(decimal? confirmed, decimal maximum)
    {
        if (confirmed is not { } quantity || quantity <= 0 || quantity > maximum || decimal.Round(quantity, 4) != quantity)
            throw new RequestRuleException($"Nhập số lượng duyệt lớn hơn 0, tối đa {maximum:0.####} và tối đa 4 số lẻ.");
        return quantity;
    }

    public static IQueryable<WorkRequest> ApprovedLeave(ApplicationDbContext db, int employee, DateTime start, DateTime end) =>
        ApprovedLeaveInRange(db, start, end).Where(row => row.EmployeeId == employee);

    public static IQueryable<WorkRequest> ApprovedLeaveInRange(ApplicationDbContext db, DateTime start, DateTime end) =>
        db.WorkRequests.AsNoTracking().Where(row => row.Kind == WorkRequestKind.Leave &&
            row.Status == WorkRequestStatus.Approved && row.StartsAt < end && row.EndsAt > start);

    private static DateTime Max(DateTime left, DateTime right) => left > right ? left : right;
    private static DateTime Min(DateTime left, DateTime right) => left < right ? left : right;
}
