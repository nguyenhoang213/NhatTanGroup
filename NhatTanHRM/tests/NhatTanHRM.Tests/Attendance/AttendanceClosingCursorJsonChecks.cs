using System.Text.Json;
using System.Text.RegularExpressions;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Attendance;

internal static class AttendanceClosingCursorJsonChecks
{
    public static void Run(Action<bool, string> check)
    {
        var received = new DateTimeOffset(2026, 12, 16, 1, 0, 0, TimeSpan.Zero);
        var payload = AttendanceClosingProjection.Write(new[] { new { Id = "event:42", ReceivedAt = received, EventId = 42L } });
        using var json = JsonDocument.Parse(payload);
        var source = File.ReadAllText("src/NhatTanHRM.Web/Services/AttendanceClosingService.Background.cs");
        var paths = Regex.Matches(source, "'\\$\\.([A-Za-z]+)'").Select(m => m.Groups[1].Value).ToArray();
        check(paths.Length == 3 && paths.All(p => json.RootElement[0].TryGetProperty(p, out var value) && value.ValueKind != JsonValueKind.Null),
            "Closing cursor: every SQL JSON path resolves a non-null field from the real Web serializer");
        check(json.RootElement[0].GetProperty(paths[0]).GetString() == "event:42" &&
            json.RootElement[0].GetProperty(paths[1]).GetDateTimeOffset() == received &&
            json.RootElement[0].GetProperty(paths[2]).GetInt64() == 42,
            "Closing cursor: SQL field order preserves cursor ID, received time and source event ID");
    }
}
