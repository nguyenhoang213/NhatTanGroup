using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace NhatTanHRM.ISUP.Worker;

public sealed record AttendanceAlarm(string? DeviceId, string EmployeeCode, DateTimeOffset OccurredAt,
    string? SourceEventId, string? Method, string RawPayload, string PayloadHash, string DeduplicationKey);

public static class AttendanceAlarmParser
{
    public const int MaxPayloadBytes = 64 * 1024;
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public static AttendanceAlarm? Parse(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload) || Encoding.UTF8.GetByteCount(payload) > MaxPayloadBytes)
            return null;

        Func<string[], string?> field;
        string? Field(params string[] names) => field(names);
        var trimmed = payload.TrimStart();
        if (trimmed.StartsWith('<'))
        {
            using var reader = XmlReader.Create(new StringReader(payload), new XmlReaderSettings
            { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxPayloadBytes });
            var document = XDocument.Load(reader);
            field = names => document.Descendants().FirstOrDefault(element =>
                names.Contains(element.Name.LocalName, StringComparer.OrdinalIgnoreCase))?.Value.Trim();
        }
        else if (trimmed.StartsWith('{'))
        {
            using var document = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 24 });
            if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ReadFields(document.RootElement, fields);
            field = names => names.Select(name => fields.GetValueOrDefault(name)).FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
            var code = Field("employeeNoString", "employeeNo");
            return Create(payload, Field("deviceID", "deviceId"), code,
                Field("dateTime", "eventTime", "time", "occurTime"),
                Field("eventId", "serialNo", "eventID"), Field("currentVerifyMode", "verifyMode"));
        }
        else return null;

        return Create(payload, Field("deviceID", "deviceId"), Field("employeeNoString", "employeeNo"),
            Field("dateTime", "eventTime", "time", "occurTime"),
            Field("eventId", "serialNo", "eventID"), Field("currentVerifyMode", "verifyMode"));
    }

    private static AttendanceAlarm? Create(string payload, string? deviceId, string? employeeCode,
        string? timeText, string? eventId, string? method)
    {
        if (string.IsNullOrWhiteSpace(employeeCode) || employeeCode.Length > 80 ||
            employeeCode.Any(char.IsControl) || string.IsNullOrWhiteSpace(timeText)) return null;
        if (!TryTime(timeText, out var occurred)) return null;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        var sourceId = eventId is { Length: > 0 and <= 120 } ? eventId : null;
        var dedup = sourceId is null ? hash : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            sourceId + "|" + occurred.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture))));
        return new(deviceId is { Length: > 0 and <= 256 } ? deviceId : null, employeeCode, occurred.ToUniversalTime(),
            sourceId, method is { Length: > 0 and <= 40 } ? method : null, payload, hash, dedup);
    }

    private static bool TryTime(string text, out DateTimeOffset result)
    {
        if (DateTimeOffset.TryParseExact(text, ["yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out result)) return true;
        if (DateTimeOffset.TryParseExact(text, ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"],
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out result)) return true;
        if (DateTime.TryParseExact(text, ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss",
                "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
        {
            result = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Vietnam);
            return true;
        }
        result = default;
        return false;
    }

    private static void ReadFields(JsonElement element, Dictionary<string, string> fields)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object) ReadFields(property.Value, fields);
            else if (property.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number &&
                !fields.ContainsKey(property.Name)) fields[property.Name] = property.Value.ToString();
        }
    }
}
