using System.Net;
using System.Net.Http.Json;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json;

namespace NhatTanMail.Services;

public sealed class DomainDiagnostics(HttpClient client, MailOptions options)
{
    public async Task<IReadOnlyList<DnsResult>> CheckAsync(string domain, string? selector, CancellationToken ct)
    {
        selector = string.IsNullOrEmpty(selector) ? "dkim" : selector.Trim();
        if (selector.Length > 63 || selector.Any(x => !(char.IsAsciiLetterOrDigit(x) || x is '-' or '_')))
            throw new InvalidOperationException("DKIM selector không hợp lệ.");
        if (options.Demo)
        {
            return
            [
                new("MX", true, $"10 mx.{domain}"), new("SPF", true, "v=spf1 mx -all"),
                new("DKIM", true, selector + "._domainkey · khóa mô phỏng"),
                new("DMARC", true, "v=DMARC1; p=none"), new("PTR", true, "mx." + domain),
                new("TLS", true, "Chứng chỉ mô phỏng")
            ];
        }
        var mx = LookupAsync("MX", domain, "MX", null, ct);
        var spf = LookupAsync("SPF", domain, "TXT", "v=spf1", ct);
        var dkim = LookupAsync("DKIM", selector + "._domainkey." + domain, "TXT", "p=", ct);
        var dmarc = LookupAsync("DMARC", "_dmarc." + domain, "TXT", "v=DMARC1", ct);
        return await Task.WhenAll(mx, spf, dkim, dmarc, PtrAsync(ct), TlsAsync(ct));
    }

    private async Task<DnsResult> LookupAsync(string label, string name, string kind, string? required, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"https://cloudflare-dns.com/dns-query?name={Uri.EscapeDataString(name)}&type={kind}");
            request.Headers.Accept.ParseAdd("application/dns-json");
            using var response = await client.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
            var results = json.TryGetProperty("Answer", out var answers)
                ? answers.EnumerateArray().Where(x => x.GetProperty("type").GetInt32() == (kind switch {
                    "MX" => 15, "PTR" => 12, _ => 16 })).Select(x => x.GetProperty("data").GetString() ?? "")
                    .Where(x => required is null || x.Contains(required, StringComparison.OrdinalIgnoreCase)).ToArray()
                : [];
            return new DnsResult(label, results.Length > 0, results.Length > 0 ? string.Join(" · ", results) : "Không tìm thấy bản ghi phù hợp");
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            return new DnsResult(label, false, "Không truy vấn được DNS");
        }
    }

    private async Task<DnsResult> PtrAsync(CancellationToken ct)
    {
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(options.ImapHost, ct);
            var checks = await Task.WhenAll(addresses.Select(async address =>
            {
                var reverse = address.AddressFamily == AddressFamily.InterNetwork
                    ? string.Join('.', address.GetAddressBytes().Reverse()) + ".in-addr.arpa"
                    : string.Join('.', Convert.ToHexString(address.GetAddressBytes()).ToLowerInvariant().Reverse()) + ".ip6.arpa";
                return await LookupAsync("PTR", reverse, "PTR", options.ImapHost, ct);
            }));
            return new DnsResult("PTR", checks.Length > 0 && checks.All(x => x.Ok), string.Join(" · ", checks.Select(x => x.Detail)));
        }
        catch (Exception ex) when (ex is SocketException or ArgumentException)
        {
            return new DnsResult("PTR", false, "Chưa phân giải được máy chủ IMAP");
        }
    }

    private async Task<DnsResult> TlsAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            using var tcp = new TcpClient();
            await tcp.ConnectAsync(options.ImapHost, options.ImapPort, timeout.Token);
            using var ssl = new SslStream(tcp.GetStream());
            await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = options.ImapHost }, timeout.Token);
            return new DnsResult("TLS", ssl.IsAuthenticated, options.ImapHost + " · " + ssl.SslProtocol);
        }
        catch (Exception ex) when ((ex is SocketException or System.Security.Authentication.AuthenticationException or
            IOException or ArgumentException or OperationCanceledException) && !ct.IsCancellationRequested)
        {
            return new DnsResult("TLS", false, "Không xác thực được TLS của IMAP");
        }
    }
}

public record DnsResult(string Record, bool Ok, string Detail);
