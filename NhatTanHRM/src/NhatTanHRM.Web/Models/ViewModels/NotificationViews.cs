namespace NhatTanHRM.Models.ViewModels;

public sealed record NotificationHeader(IReadOnlyList<Notification> Items, int UnreadCount);

public sealed class NotificationFilter
{
    public string? Keyword { get; set; }
    public NotificationCategory? Category { get; set; }
    public bool? Unread { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int PageNumber { get; set; } = 1;
}

public sealed record NotificationCenter(NotificationFilter Filter, IReadOnlyList<Notification> Items,
    IReadOnlyDictionary<NotificationCategory, int> UnreadByCategory, int NumberOfPages, int Total);

public sealed record NotificationDisplayGroup(IReadOnlyList<Notification> Items)
{
    public Notification Latest => Items[0];
    public int UnreadCount => Items.Count(item => item.ReadAtUtc is null);
}

public static class NotificationDisplay
{
    public static IReadOnlyList<NotificationDisplayGroup> GroupSimilar(IEnumerable<Notification> notifications) =>
        notifications.GroupBy(item => (item.Category, item.Target, item.Title, item.IsPinned, Date: item.LocalTime().Date))
            .Select(group => new NotificationDisplayGroup(group.ToList())).ToList();

    public static string Label(this NotificationCategory category) => category switch
    {
        NotificationCategory.Profile => "Hồ sơ nhân viên",
        NotificationCategory.Contract => "Hợp đồng lao động",
        NotificationCategory.Attendance => "Chấm công",
        NotificationCategory.Leave => "Nghỉ phép",
        NotificationCategory.Overtime => "Tăng ca",
        NotificationCategory.Payroll => "Tiền lương",
        NotificationCategory.Schedule => "Lịch làm việc",
        NotificationCategory.Work => "Công việc",
        NotificationCategory.News => "Bản tin nội bộ",
        _ => "Hệ thống"
    };

    public static string Icon(this NotificationCategory category) => category switch
    {
        NotificationCategory.Profile => "bi-person-vcard",
        NotificationCategory.Contract => "bi-file-earmark-text",
        NotificationCategory.Attendance => "bi-clock-history",
        NotificationCategory.Leave => "bi-calendar-minus",
        NotificationCategory.Overtime => "bi-calendar-plus",
        NotificationCategory.Payroll => "bi-cash-stack",
        NotificationCategory.Schedule => "bi-calendar-week",
        NotificationCategory.Work => "bi-check2-square",
        NotificationCategory.News => "bi-newspaper",
        _ => "bi-info-circle"
    };

    public static DateTime LocalTime(this Notification notification) =>
        DateTime.SpecifyKind(notification.SentAtUtc, DateTimeKind.Utc).ToLocalTime();

    public static string RelativeTime(this Notification notification)
    {
        var age = DateTime.UtcNow - notification.SentAtUtc;
        if (age.TotalMinutes < 1) return "Vừa xong";
        if (age.TotalHours < 1) return $"{(int)age.TotalMinutes} phút trước";
        if (age.TotalDays < 1) return $"{(int)age.TotalHours} giờ trước";
        if (age.TotalDays < 7) return $"{(int)age.TotalDays} ngày trước";
        return notification.LocalTime().ToString("dd/MM/yyyy");
    }

    public static string DayGroup(this Notification notification)
    {
        var date = notification.LocalTime().Date;
        var today = DateTime.Today;
        return date >= today ? "Hôm nay" : date == today.AddDays(-1) ? "Hôm qua" : "Trước đó";
    }
}
