using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;

namespace NhatTanHRM.Tests.Workspace;

internal static class AttendanceIndexReadChecks
{
    public static async Task RunAsync()
    {
        await using var connection = new SqlConnection("Server=localhost;Database=HRM_DB;Integrated Security=True;TrustServerCertificate=True;Application Name=HRM ReadOnly Index Probe;ApplicationIntent=ReadOnly");
        await connection.OpenAsync();
        int employee;
        DateTimeOffset latest;
        await using (var discovery = connection.CreateCommand())
        {
            discovery.CommandText = "SELECT TOP (1) EmployeeId, MAX(OccurredAt) FROM dbo.AttendanceEvents WHERE EmployeeId IS NOT NULL AND OccurredAt IS NOT NULL AND Kind=1 GROUP BY EmployeeId ORDER BY COUNT_BIG(*) DESC,EmployeeId";
            await using var reader = await discovery.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) { Console.WriteLine("SKIP no mapped punches"); return; }
            employee = reader.GetInt32(0); latest = reader.GetDateTimeOffset(1);
        }
        var from = new DateTimeOffset(latest.Year, latest.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var until = from.AddMonths(1);
        long reads = 0;
        connection.InfoMessage += (_, e) => {
            foreach (Match match in Regex.Matches(e.Message, @"Table 'AttendanceEvents'.*?logical reads (\d+)"))
                reads += long.Parse(match.Groups[1].Value);
        };
        SqlCommand Query(bool oldIndex)
        {
            var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT_BIG(*) FROM dbo.AttendanceEvents " + (oldIndex ? "WITH (INDEX(IX_AttendanceEvents_EmployeeId)) " : "") +
                "WHERE EmployeeId=@employee AND Kind=1 AND Status IN (2,3) AND OccurredAt>=@from AND OccurredAt<@until OPTION(RECOMPILE)";
            command.Parameters.AddWithValue("@employee", employee);
            command.Parameters.AddWithValue("@from", from);
            command.Parameters.AddWithValue("@until", until);
            return command;
        }
        await using (var enable = connection.CreateCommand()) { enable.CommandText = "SET STATISTICS IO ON"; await enable.ExecuteNonQueryAsync(); }
        long? expected = null;
        foreach (var oldIndex in new[] { true, false })
        {
            var samples = new List<double>(); var logicalReads = new List<long>();
            for (var i = 0; i < 20; i++)
            {
                reads = 0;
                await using var command = Query(oldIndex);
                var timer = Stopwatch.StartNew(); long count;
                await using (var reader = await command.ExecuteReaderAsync()) {
                    if (!await reader.ReadAsync()) throw new Exception("Missing scalar result");
                    count = reader.GetInt64(0);
                    while (await reader.NextResultAsync()) { while (await reader.ReadAsync()) { } }
                }
                timer.Stop();
                expected ??= count;
                if (count != expected) throw new Exception("Index read parity failed");
                samples.Add(timer.Elapsed.TotalMilliseconds); logicalReads.Add(reads);
            }
            samples.Sort();
            Console.WriteLine($"{(oldIndex ? "old-index-forced" : "automatic-plan-after-index")}: n=20 rows={expected} medianMs={samples[10]:F2} p95Ms={samples[18]:F2} logicalReadsMin={logicalReads.Min()} logicalReadsMax={logicalReads.Max()}");
        }
        await using (var enable = connection.CreateCommand()) { enable.CommandText = "SET STATISTICS XML ON"; await enable.ExecuteNonQueryAsync(); }
        await using (var command = Query(false))
        await using (var reader = await command.ExecuteReaderAsync())
        {
            do {
                while (await reader.ReadAsync())
                    if (reader.GetValue(0) is string xml && xml.Contains("ShowPlanXML"))
                    {
                        var document = XDocument.Parse(xml);
                        var indexes = document.Descendants().Where(e => e.Name.LocalName == "Object").Select(e => (string?)e.Attribute("Index")).Where(i => i != null).Distinct();
                        Console.WriteLine("Automatic actual plan indexes: " + string.Join(", ", indexes));
                    }
            } while (await reader.NextResultAsync());
        }
        Console.WriteLine("Read-only microbenchmark; old index forced for comparison, discovery excluded; not HTTP/insert throughput or a cold-cache benchmark.");
    }
}
