using System.Text.RegularExpressions;
using System.Text;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed record BrowserPushContent(string Title, string Body, string Url, string UserId, long Id)
{
    private static string Summary(string text, int limit)
    {
        text = Regex.Replace(Regex.Replace(text, "<[^>]+>", " "), @"\s+", " ").Trim();
        var runes = text.EnumerateRunes().ToArray();
        return runes.Length <= limit ? text : string.Concat(runes.Take(limit).Select(r=>r.ToString())) + "…";
    }
    public static BrowserPushContent From(Notification notification, int count) => new(
        Summary(notification.Title, 80),
        Summary(notification.Message, 180) + (count > 1 ? $" · Còn {count-1} thông báo mới" : ""),
        "/Notifications", notification.UserId, notification.Id);
}
