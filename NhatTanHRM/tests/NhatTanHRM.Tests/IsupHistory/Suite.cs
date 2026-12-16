using NhatTanHRM.ISUP.Worker;
using System.Text.Json;
using System.Globalization;

namespace NhatTanHRM.Tests.IsupHistory;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {

if (true)
{
    Check(new IsupOptions().HistoryStartAt == new DateTimeOffset(2025, 12, 31, 17, 0, 0, TimeSpan.Zero),
        "New devices default to 01/01/2026 midnight Vietnam time.");
    var error = AcsHistoryResponse.Describe("{\"ResponseStatus\":{\"statusCode\":4,\"subStatusCode\":\"notSupport\",\"statusString\":\"PRIVATE\"},\"InfoList\":[{\"employeeNoString\":\"PRIVATE\"}]}");
    Check(error.Contains("statusCode=4") && error.Contains("subStatusCode=notSupport") && !error.Contains("PRIVATE"), "History diagnostics includes protocol error without personal data.");
    var empty = "{\"AcsEvent\":{\"responseStatusStrg\":\"NO MATCH\"}}";
    Check(AcsHistoryResponse.Describe(empty).Contains("totalMatches=missing"), "History diagnostics identifies missing count.");
    Check(AcsHistoryResponse.Parse(empty) is null, "Incomplete response cannot advance history checkpoint.");
    Check(AcsHistoryResponse.Parse("[]") is null, "Unexpected JSON root rejected safely.");
    Check(!AcsHistoryResponse.Describe("not-json PRIVATE").Contains("PRIVATE"), "Invalid JSON never exposes raw response.");
    var oldCulture = CultureInfo.CurrentCulture;
    var limits = AcsHistoryLimits.Parse("{\"AcsEvent\":{\"AcsEventCond\":{\"searchID\":{\"@max\":20},\"maxResults\":{\"@max\":10}}}}");
    Check(limits == new AcsHistoryLimits(10, 20), "Fingerprint capabilities limits parsed independently.");
    Check(AcsHistoryLimits.Parse("{\"AcsEvent\":{\"AcsEventCond\":{}}}") == AcsHistoryLimits.Conservative, "Missing limits use conservative defaults.");
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
        using var request = JsonDocument.Parse(AcsHistoryRequest.Create("scan-1", 30, 30,
            new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2020, 1, 2, 0, 0, 0, TimeSpan.Zero)));
        var condition = request.RootElement.GetProperty("AcsEventCond");
        Check(condition.GetProperty("maxResults").GetInt32() == 10, "Requested 30 rows capped at conservative 10.");
        var wire = AcsHistoryRequest.Create("scan-1", 0, 30, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));
        Check(wire.Contains("+07:00") && !wire.Contains("\\u002B"), "Timezone plus is literal for embedded firmware compatibility.");
        Check(condition.GetProperty("startTime").GetString() == "2020-01-01T07:00:00+07:00" &&
            condition.GetProperty("endTime").GetString() == "2020-01-02T07:00:00+07:00", "History range remains exact and culture independent.");
        Check(condition.GetProperty("searchID").GetString() == "scan-1" && condition.GetProperty("searchResultPosition").GetInt32() == 30,
            "History search ID and paging position preserved.");
        Check(!condition.TryGetProperty("timeReverseOrder", out _) && !condition.TryGetProperty("picEnable", out _),
            "Minimal history request omits optional firmware-specific fields.");
        Check(condition.GetProperty("major").GetInt32() == 0 && condition.GetProperty("minor").GetInt32() == 0,
            "Minimal request preserves all event categories.");
    }
    finally { CultureInfo.CurrentCulture = oldCulture; }
    var hint = AcsHistoryResponse.Describe("{\"statusCode\":6,\"subStatusCode\":\"badParameters\",\"errorMsg\":\"startTime invalid PRIVATE\"}");
    Check(hint.Contains("parameterHints=startTime") && !hint.Contains("PRIVATE"), "Parameter hints never expose arbitrary error details.");
    try { AcsHistoryRequest.Create(new string('a', 32), 0, 30, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1)); throw new Exception("Overlong searchID accepted"); }
    catch (ArgumentOutOfRangeException) { Check(true, "Overlong searchID rejected before sending."); }
    return;
}


static void Check(bool valid, string name) { if (!valid) throw new Exception(name); Console.WriteLine("PASS: " + name); }

    }
}

