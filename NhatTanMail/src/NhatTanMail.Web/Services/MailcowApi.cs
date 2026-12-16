using System.Net.Http.Json;
using System.Text.Json;

namespace NhatTanMail.Services;

public sealed class MailcowApi(HttpClient client, MailOptions options)
{
    public async Task<JsonElement> CallAsync(string path, object? body, CancellationToken ct)
    {
        if (options.Demo)
            throw new InvalidOperationException("Mailcow không khả dụng trong chế độ Demo.");
        if (!Uri.TryCreate(options.ApiBase.TrimEnd('/') + "/", UriKind.Absolute, out var root) ||
            root.Scheme != "https" || string.IsNullOrWhiteSpace(options.ApiKey))
            throw new InvalidOperationException("Chưa cấu hình HTTPS hoặc khóa API Mailcow.");
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, new Uri(root, "api/v1/" + path));
        request.Headers.Add("X-API-Key", options.ApiKey);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Mailcow API trả về HTTP {(int)response.StatusCode}.");
        var result = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        if (body is not null)
        {
            var messages = result.ValueKind switch
            {
                JsonValueKind.Array => result.EnumerateArray().ToArray(),
                JsonValueKind.Object => new[] { result },
                _ => []
            };
            var states = messages.Select(item => item.ValueKind == JsonValueKind.Object &&
                item.TryGetProperty("type", out var type) ? type.ToString() : "").ToArray();
            if (!states.Contains("success") || states.Any(state => state is not ("success" or "info" or "warning")))
                throw new InvalidOperationException("Mailcow từ chối thay đổi. Kiểm tra trạng thái trên máy chủ thư.");
            if (states.Contains("warning"))
                throw new InvalidOperationException("Mailcow báo tác vụ cần đối soát. Kiểm tra trạng thái trước khi lặp lại.");
        }
        return result;
    }
}
