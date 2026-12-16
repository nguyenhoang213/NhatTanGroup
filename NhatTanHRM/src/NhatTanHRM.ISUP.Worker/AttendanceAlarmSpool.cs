using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace NhatTanHRM.ISUP.Worker;

public sealed class AttendanceAlarmSpool(IHostEnvironment environment, IOptions<IsupOptions> options,
    ILogger<AttendanceAlarmSpool> logger)
{
    private string DirectoryPath => Path.IsPathRooted(options.Value.AlarmSpoolDirectory)
        ? options.Value.AlarmSpoolDirectory
        : Path.Combine(environment.ContentRootPath, options.Value.AlarmSpoolDirectory);

    public IReadOnlyList<(string Path, List<RawAttendanceAlarm> Items)> ReadPending()
    {
        if (!Directory.Exists(DirectoryPath)) return [];
        var result = new List<(string, List<RawAttendanceAlarm>)>();
        foreach (var path in Directory.EnumerateFiles(DirectoryPath, "*.jsonl").OrderBy(item => item))
        {
            var items = new List<RawAttendanceAlarm>();
            foreach (var line in File.ReadLines(path))
            {
                try { var item = JsonSerializer.Deserialize<RawAttendanceAlarm>(line); if (item is not null) items.Add(item); }
                catch (JsonException) { logger.LogError("Bỏ qua dòng spool Alarm hỏng trong {Path}", path); }
            }
            if (items.Count > 0) result.Add((path, items));
        }
        return result;
    }

    public void Append(IReadOnlyList<RawAttendanceAlarm> items)
    {
        if (items.Count == 0) return;
        Directory.CreateDirectory(DirectoryPath);
        if (Directory.EnumerateFiles(DirectoryPath, "*.jsonl").Count() >= Math.Clamp(options.Value.AlarmSpoolMaxFiles, 1, 100_000))
        { logger.LogCritical("Spool Alarm đầy, không thể lưu thêm {Count} sự kiện", items.Count); return; }
        var path = Path.Combine(DirectoryPath, $"{DateTimeOffset.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}.jsonl");
        File.WriteAllLines(path, items.Select(item => JsonSerializer.Serialize(item)));
        logger.LogWarning("Đã lưu {Count} sự kiện Alarm vào spool {Path}", items.Count, path);
    }

    public void Remove(string path) { if (File.Exists(path)) File.Delete(path); }
}
