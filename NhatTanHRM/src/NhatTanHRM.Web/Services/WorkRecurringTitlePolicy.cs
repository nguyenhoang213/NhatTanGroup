using System.Globalization;
using System.Text.RegularExpressions;

namespace NhatTanHRM.Services;

public sealed record WorkRecurringTitleDate(string Unit, int Offset, string Format);

public static class WorkRecurringTitlePolicy
{
    private static readonly HashSet<string> Units = ["Day", "Week", "Month", "Quarter", "Year"];
    private static readonly HashSet<string> DateFormats = ["dd", "MM", "yyyy", "yy", "dd/MM", "dd/MM/yyyy", "MM/yyyy", "yyyy-MM-dd", "yyyy-MM", "dd-MM-yyyy"];
    private static readonly Regex Tokens = new(@"\{([^{}]+)\}", RegexOptions.CultureInvariant);
    public static WorkRecurringTitleDate? Settings(string unit, int offset, string format)
    {
        if (offset is < -120 or > 120) throw new RequestRuleException("Chỉ dịch chuyển từ -120 đến 120 kỳ.");
        if (unit == "None") return null;
        var settings = new WorkRecurringTitleDate(unit, offset, format);
        Validate(settings); return settings;
    }
    public static void Validate(WorkRecurringTitleDate settings)
    {
        if (!Units.Contains(settings.Unit) || settings.Offset is < -120 or > 120 ||
            string.IsNullOrWhiteSpace(settings.Format) || settings.Format.Length > 100 || settings.Format.IndexOfAny(['<', '>', '\r', '\n']) >= 0)
            throw new RequestRuleException("Kỳ hoặc định dạng ngày trong tên công việc không hợp lệ.");
        var pattern = Pattern(settings.Format);
        var matches = Tokens.Matches(pattern);
        if (matches.Count == 0 || Tokens.Replace(pattern, "").IndexOfAny(['{', '}']) >= 0 || matches.Any(m => !ValidToken(m.Groups[1].Value)))
            throw new RequestRuleException("Dùng các mã ngày hợp lệ như {dd}, {MM}, {yyyy}, {ww}, {weekYear}, {Q}, {start:dd/MM} hoặc {end:dd/MM/yyyy}.");
    }
    private static bool ValidToken(string token)
    {
        if (token is "ww" or "weekYear" or "Q") return true;
        var parts = token.Split(':');
        return parts.Length == 1 ? DateFormats.Contains(token) : parts.Length == 2 && parts[0] is "start" or "end" && DateFormats.Contains(parts[1]);
    }
    private static string Pattern(string format) => DateFormats.Contains(format) ? "{" + format + "}" : format;
    public static string Title(string name, DateTime scheduledAtUtc, string timeZoneId, WorkRecurringTitleDate? settings)
    {
        if (settings is null) return name;
        Validate(settings);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(scheduledAtUtc, WorkRecurrencePolicy.Zone(timeZoneId)));
        var start = settings.Unit switch
        {
            "Day" => date.AddDays(settings.Offset),
            "Week" => date.AddDays(-((int)date.DayOfWeek + 6) % 7).AddDays(settings.Offset * 7),
            "Month" => new DateOnly(date.Year, date.Month, 1).AddMonths(settings.Offset),
            "Quarter" => new DateOnly(date.Year, (date.Month - 1) / 3 * 3 + 1, 1).AddMonths(settings.Offset * 3),
            _ => new DateOnly(date.Year, 1, 1).AddYears(settings.Offset)
        };
        var end = settings.Unit switch
        {
            "Week" => start.AddDays(6), "Month" => start.AddMonths(1).AddDays(-1),
            "Quarter" => start.AddMonths(3).AddDays(-1), "Year" => start.AddYears(1).AddDays(-1), _ => start
        };
        var part = Tokens.Replace(Pattern(settings.Format), match => {
            var token = match.Groups[1].Value;
            if (token == "ww") return ISOWeek.GetWeekOfYear(start.ToDateTime(TimeOnly.MinValue)).ToString("00", CultureInfo.InvariantCulture);
            if (token == "weekYear") return ISOWeek.GetYear(start.ToDateTime(TimeOnly.MinValue)).ToString(CultureInfo.InvariantCulture);
            if (token == "Q") return ((start.Month - 1) / 3 + 1).ToString(CultureInfo.InvariantCulture);
            var parts = token.Split(':');
            return (parts.Length == 2 && parts[0] == "end" ? end : start).ToString(parts[^1], CultureInfo.InvariantCulture);
        });
        var title = name + " · " + part;
        if (title.Length > 250) throw new RequestRuleException("Tên công việc sau khi thêm ngày vượt quá 250 ký tự.");
        return title;
    }
}
