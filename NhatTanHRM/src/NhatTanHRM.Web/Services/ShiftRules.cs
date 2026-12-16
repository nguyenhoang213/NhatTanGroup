using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class ShiftRules
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static ShiftConfiguration Read(string json) =>
        JsonSerializer.Deserialize<ShiftConfiguration>(json, Json)!;

    public static string CopyName(string sourceName, IEnumerable<string> existingNames)
    {
        var existing = existingNames.Select(name => name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var original = sourceName.Trim();
        for (var number = 1; ; number++)
        {
            var suffix = number == 1 ? " (bản sao)" : $" (bản sao {number})";
            var length = Math.Min(original.Length, 100 - suffix.Length);
            if (length > 0 && char.IsHighSurrogate(original[length - 1])) length--;
            var candidate = original[..length].TrimEnd() + suffix;
            if (!existing.Contains(candidate)) return candidate;
        }
    }

    public static long Minute(string time, int day)
    {
        if (day < 0 || day > DateOnly.MaxValue.DayNumber ||
            !TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            throw new ArgumentException("Giờ phải theo định dạng HH:mm và độ lệch ngày phải hợp lệ.");

        return day * 1440L + parsed.Hour * 60 + parsed.Minute;
    }

    public static (long Start, long End) Interval(ShiftPeriod period) =>
        (Minute(period.Start, period.StartDay), Minute(period.End, period.EndDay));

    public static int Validate(ShiftConfiguration? configuration, bool allowLongDispatch = false)
    {
        if (configuration is null || string.IsNullOrWhiteSpace(configuration.Name) ||
            configuration.Name.Length > 100 || configuration.Description?.Length > 1000 ||
            !Regex.IsMatch(configuration.Color ?? "", "^#[0-9a-fA-F]{6}$") ||
            configuration.WorkCredit is < 0 or > 9999.99m ||
            configuration.Periods is not { Length: > 0 and <= 32 } ||
            configuration.Periods.Any(period => period is null))
            throw new ArgumentException("Kiểm tra tên ca, màu, số công và các khung giờ.");

        int[] attendance = [configuration.LateMinutes, configuration.EarlyMinutes,
            configuration.CheckInBefore, configuration.CheckInAfter,
            configuration.CheckOutBefore, configuration.CheckOutAfter];
        if (attendance.Any(minutes => minutes < 0))
            throw new ArgumentException("Số phút trong quy định chấm công phải từ 0 trở lên.");

        var periods = configuration.Periods.OrderBy(period => Interval(period).Start);
        long previousEnd = -1;
        long workMinutes = 0;
        foreach (var period in periods)
        {
            var (start, end) = Interval(period);
            if (!(allowLongDispatch && configuration.IsDispatch) && period.EndDay > 6)
                throw new ArgumentException("Ngày kết thúc của ca phải nằm trong vòng 6 ngày kể từ ngày gốc.");
            if (start >= end || start < previousEnd)
                throw new ArgumentException("Khung giờ phải có thời lượng dương và không được trùng nhau.");

            workMinutes += end - start;
            previousEnd = end;
            if (period.Breaks is null || period.Breaks.Length > 32 || period.Breaks.Any(pause => pause is null))
                throw new ArgumentException("Danh sách khoảng nghỉ không hợp lệ.");

            var previousBreakEnd = start;
            foreach (var pause in period.Breaks.OrderBy(pause => Minute(pause.Start, pause.StartDay)))
            {
                var pauseStart = Minute(pause.Start, pause.StartDay);
                var pauseEnd = Minute(pause.End, pause.EndDay);
                if (pauseStart < previousBreakEnd || pauseStart >= pauseEnd || pauseEnd > end)
                    throw new ArgumentException("Khoảng nghỉ phải nằm trong khung giờ và không được trùng nhau.");

                if (!pause.Paid)
                    workMinutes -= pauseEnd - pauseStart;

                previousBreakEnd = pauseEnd;
            }
        }

        if (workMinutes > int.MaxValue)
            throw new ArgumentException("Tổng số phút làm việc vượt phạm vi lưu trữ.");

        return (int)workMinutes;
    }
}
