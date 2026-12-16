using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NhatTanHRM.Data;

namespace NhatTanHRM.ISUP.Worker;

public sealed class IsupHistoryWorker(IOptions<IsupOptions> options, DeviceSessionManager sessions,
    CmsWorker cms, AttendancePersistenceService persistence, IServiceScopeFactory scopes,
    ILogger<IsupHistoryWorker> logger) : BackgroundService
{
    private const string SearchPath = "/ISAPI/AccessControl/AcsEvent?format=json";

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Delay(TimeSpan.FromSeconds(20), ct);
        while (!ct.IsCancellationRequested)
        {
            var devices = sessions.OnlineDeviceIds();
            using var limiter = new SemaphoreSlim(Math.Clamp(options.Value.MaxConcurrentHistoryDevices, 1, 8));
            var tasks = devices.Select(async deviceId =>
            {
                await limiter.WaitAsync(ct);
                try { await SyncDevice(deviceId, ct); }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                { logger.LogWarning(ex, "Không đồng bộ được lịch sử chấm công của {DeviceId}", deviceId); }
                finally { limiter.Release(); }
            }).ToArray();
            await Task.WhenAll(tasks);
            await Task.Delay(TimeSpan.FromMinutes(Math.Clamp(options.Value.HistoryPollMinutes, 1, 1440)), ct);
        }
    }

    private async Task SyncDevice(string deviceId, CancellationToken ct)
    {
        var started = DateTimeOffset.UtcNow;
        logger.LogInformation("History {Status} {DeviceId}", "Starting", deviceId);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var device = await db.AttendanceDevices.AsNoTracking().SingleOrDefaultAsync(item =>
            item.IsupDeviceId == deviceId && item.IsActive && item.IsRegistered, ct);
        if (device is null || device.BranchId is null)
        {
            logger.LogInformation("History {Status} {DeviceId}", "WaitingForDevice", deviceId);
            return;
        }
        var limits = AcsHistoryLimits.Conservative;
        try
        {
            var capabilities = cms.Request(deviceId, "GET", "/ISAPI/AccessControl/AcsEvent/capabilities?format=json", null);
            limits = AcsHistoryLimits.Parse(capabilities);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException)
        {
            logger.LogWarning("History {DeviceId}: không đọc được capabilities; dùng searchID 16 ký tự, tối đa 10 bản ghi/trang", deviceId);
        }
        logger.LogInformation("History {DeviceId}: giới hạn searchID {SearchIdLength} ký tự, tối đa {MaxResults} bản ghi/trang",
            deviceId, limits.SearchIdLength, limits.MaxResults);
        var checkpoint = device.HistorySyncedUntil;
        var start = checkpoint is null ? options.Value.HistoryStartAt.ToUniversalTime() :
            checkpoint.Value.AddMinutes(-Math.Clamp(options.Value.HistoryOverlapMinutes, 0, 1440));
        if (start < options.Value.HistoryStartAt.ToUniversalTime()) start = options.Value.HistoryStartAt.ToUniversalTime();
        var limit = DateTimeOffset.UtcNow.AddMinutes(-1);
        logger.LogInformation("History {DeviceId}: checkpoint {Checkpoint}, quét từ {From} đến {Limit}",
            deviceId, checkpoint, start, limit);
        if (start >= limit)
        {
            logger.LogInformation("History {Status} {DeviceId} checkpoint {Checkpoint}", "Idle", deviceId, device.HistorySyncedUntil);
            return;
        }
        while (start < limit && sessions.TryGetOnline(deviceId, out _))
        {
            ct.ThrowIfCancellationRequested();
            var end = start.AddDays(Math.Clamp(options.Value.HistoryWindowDays, 1, 90));
            if (end > limit) end = limit;
            logger.LogInformation("History {DeviceId}: đang yêu cầu khoảng {From} đến {To}", deviceId, start, end);
            var count = await SearchWindow(deviceId, start, end, limits, ct);
            await db.AttendanceDevices.Where(item => item.Id == device.Id)
                .Where(item => item.HistorySyncedUntil == null || item.HistorySyncedUntil < end)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.HistorySyncedUntil, end), ct);
            logger.LogInformation("Lịch sử {DeviceId} đến {Until}: {Count} bản ghi hợp lệ", deviceId, end, count);
            start = end;
        }
        logger.LogInformation("History {Status} {DeviceId} elapsedMs {ElapsedMs} checkpoint {Checkpoint}",
            "Completed", deviceId, (DateTimeOffset.UtcNow - started).TotalMilliseconds, start);
    }

    private async Task<int> SearchWindow(string deviceId, DateTimeOffset start, DateTimeOffset end, AcsHistoryLimits limits, CancellationToken ct)
    {
        var searchId = Guid.NewGuid().ToString("N")[..limits.SearchIdLength];
        var pageSize = Math.Clamp(options.Value.HistoryPageSize, 1, limits.MaxResults);
        var position = 0;
        var imported = 0;
        var previousPageFingerprint = "";
        for (var page = 0; page < 10000; page++)
        {
            ct.ThrowIfCancellationRequested();
            if (!sessions.TryGetOnline(deviceId, out _)) throw new InvalidOperationException("MCC đã offline khi đồng bộ lịch sử.");
            var body = AcsHistoryRequest.Create(searchId, position, pageSize, start, end, limits);
            string response;
            try
            {
                response = cms.Request(deviceId, "POST", SearchPath, body);
            }
            catch (InvalidOperationException error) when (error.Message == "SDK error 10.")
            {
                logger.LogWarning("ISUP History {DeviceId} hết thời gian chờ phản hồi; thử lại trang {Page} sau 2 giây", deviceId, page + 1);
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
                response = cms.Request(deviceId, "POST", SearchPath, body);
            }
            var result = AcsHistoryResponse.Parse(response);
            if (result is null) throw new InvalidOperationException(
                "MCC trả về lịch sử không đúng cấu trúc AcsEvent. " + AcsHistoryResponse.Describe(response));
            logger.LogInformation("History {DeviceId}: trang {Page}, vị trí {Position}, máy trả {Returned}/{Total} bản ghi",
                deviceId, page + 1, position, result.Entries.Count, result.TotalMatches);
            if (result.Entries.Count == 0)
            {
                if (result.More) throw new InvalidOperationException("MCC báo còn dữ liệu nhưng trang lịch sử rỗng.");
                return imported;
            }
            var entries = new List<RawAttendanceAlarm>(result.Entries.Count);
            foreach (var entry in result.Entries)
            {
                using var payload = new MemoryStream();
                using (var json = new Utf8JsonWriter(payload))
                {
                    json.WriteStartObject();
                    json.WriteString("deviceID", deviceId);
                    json.WritePropertyName("event");
                    entry.WriteTo(json);
                    json.WriteEndObject();
                }
                entries.Add(new RawAttendanceAlarm(100, "", System.Text.Encoding.UTF8.GetString(payload.ToArray()), DateTimeOffset.UtcNow));
            }
            var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(string.Join("\n", entries.Select(item => item.Payload)))));
            if (fingerprint == previousPageFingerprint) throw new InvalidOperationException("MCC trả lặp lại cùng một trang lịch sử.");
            previousPageFingerprint = fingerprint;
            var saved = await persistence.SaveBatchAsync(entries, ct);
            logger.LogInformation("History {DeviceId}: trang {Page}, mới {Inserted}, trùng {Duplicate}, bỏ qua {Ignored}, lỗi {Failed}",
                deviceId, page + 1,
                saved.Count(item => item.Status == AttendancePersistenceStatus.Inserted),
                saved.Count(item => item.Status == AttendancePersistenceStatus.Duplicate),
                saved.Count(item => item.Status == AttendancePersistenceStatus.Ignored),
                saved.Count(item => item.Status is AttendancePersistenceStatus.RetryableFailure or
                    AttendancePersistenceStatus.PermanentFailure or AttendancePersistenceStatus.Invalid));
            if (saved.Any(item => item.Status is AttendancePersistenceStatus.RetryableFailure or AttendancePersistenceStatus.PermanentFailure or AttendancePersistenceStatus.Invalid))
                throw new InvalidOperationException("Có sự kiện lịch sử chưa được lưu an toàn; giữ nguyên checkpoint.");
            imported += saved.Count(item => item.Status is AttendancePersistenceStatus.Inserted or AttendancePersistenceStatus.Duplicate or AttendancePersistenceStatus.Ignored);
            position += result.Entries.Count;
            if (position >= result.TotalMatches) return imported;
            if (!result.More && result.Entries.Count < pageSize)
                throw new InvalidOperationException("MCC trả thiếu trang lịch sử so với totalMatches.");
        }
        throw new InvalidOperationException("Lịch sử MCC vượt giới hạn 10.000 trang trong một khoảng đồng bộ.");
    }
}

public static class AcsHistoryRequest
{
    public static string Create(string searchId, int position, int pageSize, DateTimeOffset start, DateTimeOffset end,
        AcsHistoryLimits? limits = null)
    {
        limits ??= AcsHistoryLimits.Conservative;
        if (searchId.Length < 1 || searchId.Length > limits.SearchIdLength) throw new ArgumentOutOfRangeException(nameof(searchId));
        // Older fingerprint firmware can reject optional filters supported by newer terminals.
        // Keep the event/time range unchanged and page with the same search ID.
        return JsonSerializer.Serialize(new { AcsEventCond = new
        {
            searchID = searchId, searchResultPosition = position,
            maxResults = Math.Clamp(pageSize, 1, limits.MaxResults), major = 0, minor = 0,
            startTime = start.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture),
            endTime = end.ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture)
        } }, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }
}

public sealed record AcsHistoryLimits(int MaxResults, int SearchIdLength)
{
    public static AcsHistoryLimits Conservative { get; } = new(10, 16);
    public static AcsHistoryLimits Parse(string text)
    {
        using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("AcsEvent", out var events) || events.ValueKind != JsonValueKind.Object ||
            !events.TryGetProperty("AcsEventCond", out var condition) || condition.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Máy không trả capabilities AcsEventCond.");
        int Maximum(string field, int fallback, int upperBound)
        {
            if (!condition.TryGetProperty(field, out var property) || property.ValueKind != JsonValueKind.Object ||
                !property.TryGetProperty("@max", out var maximum)) return fallback;
            var value = maximum.ValueKind == JsonValueKind.String ? maximum.GetString() :
                maximum.ValueKind == JsonValueKind.Number ? maximum.GetRawText() : null;
            if (!int.TryParse(value, out var parsed) || parsed < 1)
                throw new InvalidOperationException("Giới hạn History không hợp lệ.");
            return Math.Min(parsed, upperBound);
        }
        return new(Maximum("maxResults", 10, 100), Maximum("searchID", 16, 32));
    }
}

public sealed record AcsHistoryResponse(IReadOnlyList<JsonElement> Entries, int TotalMatches, bool More)
{
    // Only protocol status fields and structural metadata; never log InfoList or raw payloads.
    public static string Describe(string text)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(text) > 256 * 1024) return "Phản hồi vượt 256 KB.";
        try
        {
            using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return "JSON root=" + root.ValueKind;
            var eventPresent = root.TryGetProperty("AcsEvent", out var events) && events.ValueKind == JsonValueKind.Object;
            var status = root.TryGetProperty("ResponseStatus", out var nested) && nested.ValueKind == JsonValueKind.Object ? nested : root;
            string Field(JsonElement source, string name)
            {
                if (!source.TryGetProperty(name, out var value)) return "missing";
                var scalar = value.ValueKind == JsonValueKind.String ? value.GetString() :
                    value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null;
                return scalar is not null && System.Text.RegularExpressions.Regex.IsMatch(scalar, @"\A[A-Za-z0-9 _.-]{1,64}\z")
                    ? scalar : "unsupported";
            }
            // Report only recognized parameter names from errorMsg, not its arbitrary contents.
            var badFields = status.TryGetProperty("errorMsg", out var message) && message.ValueKind == JsonValueKind.String
                ? new[] { "searchID", "searchResultPosition", "maxResults", "major", "minor", "startTime", "endTime", "timeReverseOrder", "picEnable" }
                    .Where(name => System.Text.RegularExpressions.Regex.IsMatch(message.GetString() ?? "", @"\b" + name + @"\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray()
                : [];
            return $"AcsEvent={eventPresent}; statusCode={Field(status, "statusCode")}; subStatusCode={Field(status, "subStatusCode")}; errorCode={Field(status, "errorCode")}; parameterHints={string.Join(",", badFields)}" +
                (eventPresent ? $"; responseStatusStrg={Field(events, "responseStatusStrg")}; totalMatches={Field(events, "totalMatches")}" : "");
        }
        catch (JsonException) { return "Phản hồi không phải JSON hợp lệ."; }
    }

    public static AcsHistoryResponse? Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || System.Text.Encoding.UTF8.GetByteCount(text) > 256 * 1024) return null;
        using var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
        if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty("AcsEvent", out var eventRoot) ||
            eventRoot.ValueKind != JsonValueKind.Object) return null;
        var status = eventRoot.TryGetProperty("responseStatusStrg", out var state) ? state.GetString() : null;
        if (status is not ("OK" or "MORE" or "NO MATCH")) return null;
        if (!eventRoot.TryGetProperty("totalMatches", out var totalElement) || !totalElement.TryGetInt32(out var total)) return null;
        var entries = eventRoot.TryGetProperty("InfoList", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object).Select(item => item.Clone()).ToArray()
            : [];
        return new(entries, total, status == "MORE");
    }
}
