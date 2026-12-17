using System.Net;
using System.Text.RegularExpressions;

// Opt-in, self-contained Razor snapshots. No persistent demo web server or business DB writes.
internal static class UiSnapshots
{
    public static async Task Save(HttpClient client, string name, string route)
    {
        if (Environment.GetEnvironmentVariable("NHATTANCARD_CAPTURE_UI") != "1") return;
        var response = await client.GetAsync(route);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        await SaveHtml(name, html);
    }

    public static async Task SaveHtml(string name, string html)
    {
        if (Environment.GetEnvironmentVariable("NHATTANCARD_CAPTURE_UI") != "1") return;
        var root = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
        string Read(string url) => File.ReadAllText(Path.Combine(root, WebUtility.HtmlDecode(url).Split('?')[0].TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
        html = Regex.Replace(html, "<link[^>]*href=\"(/css/[^\"]+)\"[^>]*>", match => "<style>" + Read(match.Groups[1].Value) + "</style>");
        html = Regex.Replace(html, "<script[^>]*src=\"(/js/[^\"]+)\"[^>]*></script>", match => "<script>" + Read(match.Groups[1].Value) + "</script>");
        html = Regex.Replace(html, "<link[^>]*(?:https?://|rel=\"icon\")[^>]*>", "");
        html = Regex.Replace(html, "src=\"(/assets/[^\"]+)\"", match => "src=\"data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(Path.Combine(root, match.Groups[1].Value.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)))) + "\"");
        // Snapshot files cannot contact the application or submit a business operation.
        const string guard = "<script>window.fetch=async()=>({ok:false,json:async()=>({message:'Bản chụp dữ liệu kiểm thử.'})});document.addEventListener('submit',e=>e.preventDefault(),true);</script>";
        html = html.Replace("<head>", "<head>" + guard);
        var directory = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "redesign-ui");
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, name + ".html"), html);
    }
}
