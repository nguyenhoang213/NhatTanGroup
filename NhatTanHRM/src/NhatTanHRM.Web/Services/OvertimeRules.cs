using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class OvertimeRules
{
    public sealed record Segment(DateTime Start, DateTime End, OvertimeBand? Band, decimal? Percent,
        int? RateVersion, bool ConfirmedRate)
    {
        public decimal Minutes => (End - Start).Ticks / (decimal)TimeSpan.TicksPerMinute;
    }
    public sealed record Analysis(IReadOnlyList<Segment> Segments, bool OverlapsShift, bool MissingDay)
    {
        public decimal Minutes => Segments.Sum(row => row.Minutes);
    }
    public sealed record PayLine(DateTime Start, DateTime End, OvertimeBand Band, decimal Hours, decimal Percent,
        int RateVersion, decimal HourlyWage, decimal Amount);

    public static decimal CalculatePay(decimal hourlyWage, decimal minutes, decimal percent) =>
        hourlyWage * percent / 100m * minutes / 60m;

    public static PayLine PayrollLine(Segment segment, decimal hourlyWage)
    {
        if (!segment.ConfirmedRate || segment.Percent is not { } rate || segment.RateVersion is not { } version ||
            segment.Band is not { } band || hourlyWage < 0 || segment.End <= segment.Start)
            throw new RequestRuleException("Khoảng tăng ca chưa có đủ căn cứ để tính lương.");
        return new(segment.Start, segment.End, band, segment.Minutes / 60m, rate, version, hourlyWage,
            CalculatePay(hourlyWage, segment.Minutes, rate));
    }

    public static bool TryParsePercent(string? input, out decimal rate)
    {
        var value = input?.Trim().Replace(',', '.');
        rate = 0;
        if (string.IsNullOrEmpty(value) || value.Length > 40 || !decimal.TryParse(value, NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out rate) || rate < 0) return false;
        var parts = value.Split('.');
        return parts[0].TrimStart('0').Length <= 20 && (parts.Length == 1 || parts[1].TrimEnd('0').Length <= 8);
    }

    public static string Label(OvertimeBand band) => band switch
    {
        OvertimeBand.RegularDay => "Ngày thường – ban ngày",
        OvertimeBand.RestDay => "Ngày nghỉ hằng tuần – ban ngày",
        OvertimeBand.HolidayDay => "Ngày lễ, Tết – ban ngày",
        OvertimeBand.RegularNight => "Ngày thường – ban đêm, không tăng ca ban ngày trước đó",
        OvertimeBand.RegularNightAfterDay => "Ngày thường – ban đêm, có tăng ca ban ngày trước đó",
        OvertimeBand.RestNight => "Ngày nghỉ hằng tuần – ban đêm",
        OvertimeBand.HolidayNight => "Ngày lễ, Tết – ban đêm",
        _ => "Cần kiểm tra"
    };

    public static (DateTime Start, DateTime End)? Break(DateTime start, DateTime end, DateTime? begins, int? minutes)
    {
        if (minutes is null or 0 && begins is null) return null;
        if (minutes is null or <= 0 or >= 1440 || begins is null || begins < start || begins >= end ||
            (end - begins.Value).TotalMinutes < minutes)
            throw new RequestRuleException("Nhập giờ bắt đầu và số phút nghỉ nằm trong khoảng tăng ca.");
        var pauseEnd = begins.Value.AddMinutes(minutes.Value);
        if (begins == start && pauseEnd == end) throw new RequestRuleException("Khoảng nghỉ không thể chiếm toàn bộ thời gian.");
        return (begins.Value, pauseEnd);
    }

    public static Analysis Split(DateTime start, DateTime end, (DateTime Start, DateTime End)? pause,
        IReadOnlyDictionary<DateOnly, OvertimeDayType> days, IReadOnlyList<OvertimeRateVersion> versions,
        IReadOnlyList<Segment> priorConfirmed, IReadOnlyList<(DateTime Start, DateTime End)> scheduled)
    {
        var segments = new List<Segment>();
        var overlapsShift = false;
        var missingDay = false;
        var orderedVersions = versions.OrderByDescending(row => row.EffectiveFrom).ThenByDescending(row => row.Id).ToArray();
        var part = start;
        while (part < end)
        {
            if (pause is { } skipped && part >= skipped.Start && part < skipped.End)
            {
                part = skipped.End;
                continue;
            }
            var date = DateOnly.FromDateTime(part);
            var day = part.Date;
            var dawn = day.AddHours(6);
            var dusk = day.AddHours(22);
            var isNight = part < dawn || part >= dusk;
            var boundary = part < dawn ? dawn : part < dusk ? dusk : day.AddDays(1);
            var next = end < boundary ? end : boundary;
            if (pause is { } future && future.Start > part && future.Start < next) next = future.Start;
            overlapsShift |= scheduled.Any(row => row.Start < next && row.End > part);
            OvertimeBand? band = null;
            if (days.TryGetValue(date, out var type))
            {
                var nightAnchor = part < dawn ? day.AddDays(-1) : day;
                band = (type, isNight) switch
                {
                    (OvertimeDayType.Regular, false) => OvertimeBand.RegularDay,
                    (OvertimeDayType.Rest, false) => OvertimeBand.RestDay,
                    (OvertimeDayType.Holiday, false) => OvertimeBand.HolidayDay,
                    (OvertimeDayType.Rest, true) => OvertimeBand.RestNight,
                    (OvertimeDayType.Holiday, true) => OvertimeBand.HolidayNight,
                    _ => priorConfirmed.Concat(segments).Any(row => row.Band is
                        (OvertimeBand.RegularDay or OvertimeBand.RestDay or OvertimeBand.HolidayDay) &&
                        row.Start.Date == nightAnchor && row.End <= part) ? OvertimeBand.RegularNightAfterDay : OvertimeBand.RegularNight
                };
            }
            else missingDay = true;
            var version = orderedVersions.FirstOrDefault(row => row.EffectiveFrom <= date);
            segments.Add(new(part, next, band, band.HasValue ? version?.Rate(band.Value) : null, version?.Id,
                version?.ConfirmedForPayroll == true));
            part = next;
        }
        return new(segments, overlapsShift, missingDay);
    }

    public static async Task<Analysis> Analyze(ApplicationDbContext db, int employee, int requestId, DateTime start, DateTime end,
        (DateTime Start, DateTime End)? pause, CancellationToken ct)
    {
        var first = DateOnly.FromDateTime(start);
        var last = DateOnly.FromDateTime(end.AddTicks(-1));
        var schedules = await WorkRequestRules.Schedules(db, employee, start.Date, last.AddDays(1).ToDateTime(TimeOnly.MinValue), ct);
        var offDays = await db.WorkSchedules.AsNoTracking().Where(row => row.EmployeeId == employee && row.IsDayOff &&
            row.Status != WorkScheduleStatus.Draft && row.WorkDate >= first && row.WorkDate <= last).Select(row => row.WorkDate).ToListAsync(ct);
        var holidays = await CompanyHolidayCalendar.ActiveInRange(db, first, last)
            .Select(row => new { row.StartsOn, row.EndsOn }).ToListAsync(ct);
        var days = new Dictionary<DateOnly, OvertimeDayType>();
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            if (holidays.Any(row => row.StartsOn <= date && row.EndsOn >= date)) days[date] = OvertimeDayType.Holiday;
            else
            {
                var working = schedules.Any(row => WorkScheduleRules.OccursOn(row, date));
                var rest = offDays.Contains(date);
                if (working != rest) days[date] = working ? OvertimeDayType.Regular : OvertimeDayType.Rest;
            }
        }
        var baseline = await db.OvertimeRateVersions.AsNoTracking().Where(row => row.EffectiveFrom <= first)
            .OrderByDescending(row => row.EffectiveFrom).ThenByDescending(row => row.Id).FirstOrDefaultAsync(ct);
        var versions = first == last ? [] : await db.OvertimeRateVersions.AsNoTracking()
            .Where(row => row.EffectiveFrom > first && row.EffectiveFrom <= last)
            .OrderByDescending(row => row.EffectiveFrom).ThenByDescending(row => row.Id).ToListAsync(ct);
        if (baseline is not null) versions.Add(baseline);
        var edge = start.Date.AddDays(-1);
        var snapshots = await db.WorkRequests.AsNoTracking().Where(row => row.Id != requestId && row.EmployeeId == employee &&
                row.OvertimePayrollSnapshot != null && row.Status == WorkRequestStatus.Approved &&
                row.StartsAt < end && row.EndsAt > edge)
            .Select(row => row.OvertimePayrollSnapshot!).ToListAsync(ct);
        var prior = snapshots.SelectMany(row => System.Text.Json.JsonSerializer.Deserialize<Segment[]>(row) ?? []).ToArray();
        var intervals = schedules.SelectMany(row =>
        {
            var origin = row.WorkDate.ToDateTime(TimeOnly.MinValue);
            return ShiftRules.Read(row.Configuration!).Periods.Select(period =>
            {
                var (from, to) = ShiftRules.Interval(period);
                return (origin.AddMinutes(from), origin.AddMinutes(to));
            });
        }).ToArray();
        return Split(start, end, pause, days, versions, prior, intervals);
    }
}
