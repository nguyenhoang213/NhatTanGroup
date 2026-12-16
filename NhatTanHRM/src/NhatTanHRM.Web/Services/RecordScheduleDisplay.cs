using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class RecordScheduleDisplay
{
    public static string Describe(ShiftConfiguration configuration)
    {
        string At(string time, int day) => time + (day == 0 ? "" : " (ngày +" + day + ")");
        var lines = new List<string> { configuration.Name, "Số công: " + (configuration.WorkCredit?.ToString("0.##") ?? "Chưa thiết lập"),
            $"Cho phép muộn {configuration.LateMinutes} phút, sớm {configuration.EarlyMinutes} phút",
            $"Chấm vào: trước {configuration.CheckInBefore} phút / sau {configuration.CheckInAfter} phút",
            $"Chấm ra: trước {configuration.CheckOutBefore} phút / sau {configuration.CheckOutAfter} phút" };
        foreach (var period in configuration.Periods)
        {
            lines.Add(At(period.Start, period.StartDay) + " – " + At(period.End, period.EndDay) +
                (period.CheckIn ? "; có chấm vào" : "; không yêu cầu chấm vào") + (period.CheckOut ? "; có chấm ra" : "; không yêu cầu chấm ra"));
            lines.AddRange(period.Breaks.Select(item => "Nghỉ giữa ca: " + At(item.Start, item.StartDay) + " – " + At(item.End, item.EndDay) + (item.Paid ? " (hưởng công)" : " (không hưởng công)")));
        }
        return string.Join("\n", lines);
    }
}
