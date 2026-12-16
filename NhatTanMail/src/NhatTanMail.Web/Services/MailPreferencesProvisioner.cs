using NhatTanMail.Data;
using System.Text;
using System.Text.Json;

namespace NhatTanMail.Services;

public sealed class MailPreferencesProvisioner(MailOptions options, MailcowApi server)
{
    private const string Description = "NhatTanMail user preferences";

    public async Task ApplyAsync(MailUser user, string away, string forward, IReadOnlyList<MailRule> rules, CancellationToken ct)
    {
        if (options.Demo)
            return;
        if (!user.MailProvisioned || string.IsNullOrEmpty(user.Email))
            throw new InvalidOperationException("Hộp thư chưa được provision trên Mailcow.");
        var filters = await server.CallAsync("get/filters/" + Uri.EscapeDataString(user.Email), null, ct);
        if (filters.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object) ||
            (filters.ValueKind == JsonValueKind.Object && filters.EnumerateObject().Any()))
            throw new InvalidOperationException("Không thể xác định bộ lọc hiện tại trên Mailcow.");
        var postfilters = filters.ValueKind == JsonValueKind.Array
            ? filters.EnumerateArray().Where(x => Field(x, "filter_type") == "postfilter").ToArray()
            : [];
        var own = postfilters.FirstOrDefault(x => Field(x, "script_desc") == Description && Field(x, "username") == user.Email);
        var active = away.Length > 0 || forward.Length > 0 || rules.Count > 0;
        if (active && postfilters.Any(x => Field(x, "script_desc") != Description && Field(x, "active") == "1"))
            throw new InvalidOperationException("Hộp thư đã có postfilter đang hoạt động trên Mailcow.");
        var script = Script(away, forward, rules);
        if (int.TryParse(Field(own, "id"), out var id))
            await server.CallAsync("edit/filter", new { items = new[] { id },
                attr = new { script_data = script, active = active ? 1 : 0 } }, ct);
        else if (active)
            await server.CallAsync("add/filter", new { username = user.Email,
                script_data = script, script_desc = Description, filter_type = "postfilter", active = 1 }, ct);
    }

    private static string Script(string away, string forward, IEnumerable<MailRule> rules)
    {
        var script = new StringBuilder("require [\"fileinto\", \"vacation\", \"copy\", \"imap4flags\"];\r\n");
        if (away.Length > 0)
        {
            script.Append("vacation :days 1 text:\r\n");
            foreach (var line in away.Replace("\r", "").Split('\n'))
            {
                if (line.StartsWith('.'))
                    script.Append('.');
                script.Append(line).Append("\r\n");
            }
            script.Append(".\r\n;\r\n");
        }
        if (forward.Length > 0)
            script.Append("redirect :copy ").Append(Quote(forward)).Append(";\r\n");
        foreach (var rule in rules)
        {
            var tests = new List<string>();
            if (rule.Sender.Length > 0)
                tests.Add("address :is \"From\" " + Quote(rule.Sender));
            if (rule.Subject.Length > 0)
                tests.Add("header :contains \"Subject\" " + Quote(rule.Subject));
            if (tests.Count == 0)
                continue;
            var condition = tests.Count == 1 ? tests[0] : "allof (" + string.Join(", ", tests) + ")";
            var action = rule.Target switch
            {
                "spam" => "fileinto \"Junk\";",
                "archive" => "fileinto \"Archive\";",
                "important" => "addflag \"Important\";",
                _ => null
            };
            if (action is not null)
                script.Append("if ").Append(condition).Append(" { ").Append(action).Append(" stop; }\r\n");
        }
        return script.ToString();
    }

    private static string Quote(string text) => "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"")
        .Replace("\r", "").Replace("\n", "").Replace("\0", "") + "\"";

    private static string? Field(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var property) ? property.ToString() : null;
}
