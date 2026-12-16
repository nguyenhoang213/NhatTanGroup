using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace NhatTanHRM.Services;

public sealed class BrowserPushSender(BrowserPushStore store, IHttpClientFactory httpClientFactory, IConfiguration configuration,
    ILogger<BrowserPushSender>? logger = null)
{
    public const string HttpClientName = "BrowserPush";
    private readonly Dictionary<string, (AuthenticationHeaderValue Header, DateTimeOffset RefreshAt)> _authorization = new();

    public string GetPublicKey()
    {
        using var signer = CreateSigner();
        return EncodePublicKey(signer);
    }

    public static bool IsSupportedEndpoint(string? value)
    {
        if (value is null || value.Length > 4096 || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            uri.Fragment.Length != 0 || uri.AbsolutePath.Length < 2)
            return false;

        var host = uri.IdnHost;
        return (host == "fcm.googleapis.com" && uri.AbsolutePath.StartsWith("/fcm/send/", StringComparison.Ordinal)) ||
            (host == "updates.push.services.mozilla.com" && uri.AbsolutePath.StartsWith("/wpush/", StringComparison.Ordinal)) ||
            host.EndsWith(".push.apple.com", StringComparison.Ordinal) ||
            host.EndsWith(".notify.windows.com", StringComparison.Ordinal);
    }

    public Task<HttpStatusCode> SendAsync(string endpoint, CancellationToken cancellationToken) => SendCore(endpoint,null,cancellationToken);
    public Task<HttpStatusCode> SendAsync(BrowserPushSubscription subscription, BrowserPushContent content, CancellationToken cancellationToken)
    {
        byte[]? payload = BrowserPushEncryption.ValidKeys(subscription.P256dh,subscription.Auth)
            ? BrowserPushEncryption.Encrypt(subscription.P256dh!,subscription.Auth!,JsonSerializer.SerializeToUtf8Bytes(content,new JsonSerializerOptions(JsonSerializerDefaults.Web))) : null;
        return SendCore(subscription.Endpoint,payload,cancellationToken);
    }
    private async Task<HttpStatusCode> SendCore(string endpoint, byte[]? payload, CancellationToken cancellationToken)
    {
        var uri = new Uri(endpoint);
        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
            Content = new ByteArrayContent(payload ?? [])
        };
        if (payload != null)
        {
            request.Content.Headers.ContentEncoding.Add("aes128gcm");
            request.Content.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");
        }
        request.Headers.Authorization = GetAuthorization(uri.GetLeftPart(UriPartial.Authority));
        request.Headers.Add("TTL", "3600");
        request.Headers.Add("Topic", "quan-ly-nhan-su");
        request.Headers.Add("Urgency", "high");
        using var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode && response.Content.Headers.ContentLength is >= 0 and <= 4096 &&
            response.Content.Headers.ContentType?.MediaType == "application/json")
        {
            try
            {
                using var details = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
                var reason = details.RootElement.TryGetProperty("reason", out var field) ? field.GetString() : null;
                if (reason is "BadJwtToken" or "VapidPkHashMismatch" or "BadVapidPublicKey" or "BadAuthorizationHeader" or
                    "BadWebPushRequest" or "BadWebPushTopic" or "BadPath" or "TooManyRequests" or "Unregistered" or "ExpiredToken")
                    logger?.LogWarning("Web Push bị từ chối: HTTP {StatusCode}, {Reason}.", (int)response.StatusCode, reason);
            }
            catch (JsonException) { }
        }
        return response.StatusCode;
    }

    public static string? ConfiguredSubject(IConfiguration configuration)
    {
        var subject = configuration["WebPush:Subject"]?.Trim();
        if (string.IsNullOrWhiteSpace(subject) && configuration["AdminAccount:Email"]?.Trim() is { Length: > 0 } email)
            subject = "mailto:" + email;
        if (!Uri.TryCreate(subject, UriKind.Absolute, out var uri)) return null;
        if (uri.Scheme == "https" && uri.Host.Contains('.') && !uri.IsLoopback && string.IsNullOrEmpty(uri.UserInfo)) return subject;
        if (uri.Scheme == "mailto" && System.Net.Mail.MailAddress.TryCreate(subject![7..], out var address) &&
            address.Host.Contains('.') && !address.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) return subject;
        return null;
    }

    private AuthenticationHeaderValue GetAuthorization(string audience)
    {
        lock (_authorization)
        {
            var now = DateTimeOffset.UtcNow;
            if (_authorization.TryGetValue(audience, out var cached) && cached.RefreshAt > now)
                return cached.Header;

            var header = CreateAuthorization(audience, now.AddHours(2));
            _authorization[audience] = (header, now.AddHours(1));
            return header;
        }
    }

    private AuthenticationHeaderValue CreateAuthorization(string audience, DateTimeOffset expiresAt)
    {
        using var signer = CreateSigner();
        var header = WebEncoders.Base64UrlEncode("{\"typ\":\"JWT\",\"alg\":\"ES256\"}"u8.ToArray());
        var claims = new Dictionary<string, object>
        {
            ["aud"] = audience,
            ["exp"] = expiresAt.ToUnixTimeSeconds()
        };
        var subject = ConfiguredSubject(configuration) ??
            throw new InvalidOperationException("Cần WebPush:Subject là địa chỉ HTTPS công khai hoặc mailto hợp lệ; không dùng placeholder/localhost cho Apple Web Push.");
        claims["sub"] = subject;

        var signingInput = header + "." + WebEncoders.Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(claims));
        var signature = signer.SignData(Encoding.ASCII.GetBytes(signingInput), HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        var token = signingInput + "." + WebEncoders.Base64UrlEncode(signature);

        return new AuthenticationHeaderValue("vapid", $"t={token}, k={EncodePublicKey(signer)}");
    }

    private ECDsa CreateSigner()
    {
        var key = store.GetSigningKey();
        var signer = ECDsa.Create();
        try
        {
            signer.ImportPkcs8PrivateKey(key, out _);
            return signer;
        }
        catch
        {
            signer.Dispose();
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    private static string EncodePublicKey(ECDsa signer)
    {
        var point = signer.ExportParameters(false).Q;
        return WebEncoders.Base64UrlEncode([4, .. point.X!, .. point.Y!]);
    }
}
