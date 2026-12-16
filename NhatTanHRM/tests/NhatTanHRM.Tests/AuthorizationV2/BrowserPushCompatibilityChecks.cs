using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class BrowserPushCompatibilityChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        IConfiguration Config(string? subject, string? email = null) => new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["WebPush:Subject"] = subject, ["AdminAccount:Email"] = email }).Build();
        check("Apple Web Push rejects an undeclared placeholder contact", BrowserPushSender.ConfiguredSubject(Config("REPLACE_LOCALLY")) is null);
        check("Apple Web Push rejects localhost HTTPS contact", BrowserPushSender.ConfiguredSubject(Config("https://localhost")) is null);
        check("Apple Web Push rejects localhost email contact", BrowserPushSender.ConfiguredSubject(Config("mailto:user@localhost")) is null);
        check("Web Push accepts a public HTTPS contact", BrowserPushSender.ConfiguredSubject(Config("https://example.com/contact")) == "https://example.com/contact");
        check("Web Push accepts a configured contact email fallback", BrowserPushSender.ConfiguredSubject(Config(null, "admin@example.com")) == "mailto:admin@example.com");
        check("Apple push endpoint is accepted", BrowserPushSender.IsSupportedEndpoint("https://web.push.apple.com/test-token"));
        check("Lookalike Apple hosts cannot become push targets", !BrowserPushSender.IsSupportedEndpoint("https://web.push.apple.com.evil.example/test-token"));
        var directory = Path.GetFullPath(Path.Combine("artifacts/production-roles/push-ram", Guid.NewGuid().ToString("N")));
        var store = new BrowserPushStore(new Environment { ContentRootPath = directory }, new EphemeralDataProtectionProvider());
        const string device = "https://web.push.apple.com/shared-device";
        store.Subscribe(device, "Hoang2103", 10);
        var oldOwner = store.GetSubscriptions().Single();
        store.Subscribe(device, "admin", 20);
        var newOwner = store.GetSubscriptions().Single();
        check("Switching accounts rebinds the device to the current user", !store.IsSubscribed(device, "Hoang2103") && store.IsSubscribed(device, "admin"));
        check("A stale push snapshot cannot send for the previous account", !store.IsCurrent(oldOwner) && store.IsCurrent(newOwner));
        check("A previous owner's cursor cannot overwrite a new registration", !store.TrySetCursor(oldOwner, 30) && newOwner.LastNotificationId == 20);
        store.Unsubscribe(device, "Hoang2103");
        check("A stale logout cannot revoke the next user's registration", store.IsSubscribed(device, "admin"));
        store.Unsubscribe(device, "admin");
        check("Current user logout revokes the device registration", !store.IsCurrent(newOwner) && store.GetSubscriptions().Count == 0);
        const string clientKey="BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
        const string auth="BTBZMqHH6r4Tts7J_aSIgg";
        store.Subscribe(device,"admin",40);
        var legacy=store.GetSubscriptions().Single();
        store.Subscribe(device,"admin",99,clientKey,auth);
        var upgraded=store.GetSubscriptions().Single();
        check("Adding push keys upgrades a legacy subscription without replaying or skipping its cursor",upgraded.LastNotificationId==40&&upgraded.P256dh==clientKey&&upgraded.Auth==auth&&!store.IsCurrent(legacy));
        store.Subscribe(device,"admin",100,clientKey,auth);
        check("Refreshing the same account and keys preserves its subscription version",store.IsCurrent(upgraded));
        var transport = new Transport();
        var logger = new CaptureLog();
        var sender = new BrowserPushSender(store, new Factory(transport), Config("mailto:admin@example.com"), logger);
        check("Web Push propagates APNs failure without advancing a successful result", await sender.SendAsync("https://web.push.apple.com/test-token", default) == HttpStatusCode.Forbidden);
        check("Web Push logs the bounded Apple error code", logger.Messages.Any(m => m.Contains("BadJwtToken")));
        check("Web Push logs contain neither subscription endpoints nor VAPID tokens", logger.Messages.All(m => !m.Contains("test-token") && !m.Contains("vapid") && !m.Contains("t=")));
        check("Web Push asks the service for prompt delivery", transport.Urgency == "high");
        var jwt = transport.Authorization!.Split("t=", 2)[1].Split(',', 2)[0];
        using var claims = JsonDocument.Parse(WebEncoders.Base64UrlDecode(jwt.Split('.')[1]));
        check("Apple VAPID audience matches the push origin", claims.RootElement.GetProperty("aud").GetString() == "https://web.push.apple.com");
        check("Apple VAPID includes the valid configured contact", claims.RootElement.GetProperty("sub").GetString() == "mailto:admin@example.com");
    }
    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    { public HttpClient CreateClient(string name) => new(handler, false); }
    private sealed class Transport : HttpMessageHandler
    {
        public string? Authorization, Urgency;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Authorization = request.Headers.Authorization?.Parameter;
            Urgency = request.Headers.GetValues("Urgency").Single();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("{\"reason\":\"BadJwtToken\"}", System.Text.Encoding.UTF8, "application/json") });
        }
    }
    private sealed class CaptureLog : ILogger<BrowserPushSender>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, error));
    }
    private sealed class Environment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "RAM";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
