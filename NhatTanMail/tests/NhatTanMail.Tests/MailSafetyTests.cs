using System.Net;
using System.Text.Json;
using NhatTanMail.Data;
using NhatTanMail.Services;
using Xunit;

namespace NhatTanMail.Tests;

public sealed class MailSafetyTests
{
    [Fact]
    public async Task HealthChecksDistinguishDemoFromUnconfiguredProduction()
    {
        var demo = new MailOptions { Mode = "Demo", ImapHost = "demo.example.invalid", SmtpHost = "demo.example.invalid" };
        Assert.Equal(new MailProtocolStatus("simulated", "simulated"),
            await new MailServerHealth(demo).CheckAsync(CancellationToken.None));

        var production = new MailOptions { Mode = "Production", ImapHost = "", SmtpHost = "" };
        Assert.Equal(new MailProtocolStatus("unconfigured", "unconfigured"),
            await new MailServerHealth(production).CheckAsync(CancellationToken.None));
    }

    [Fact]
    public void HtmlRemovesActiveContentAndRemoteImages()
    {
        var output = new MailContent().Clean("""
            <p>Hello <strong>Minh</strong></p><script>window.alert(1)</script>
            <img src="https://example.invalid/pixel" onerror="alert(1)">
            <img src="/api/settings/avatar">
            <img src="data:image/png;base64,YWJj">
            <a href="javascript:alert(1)">Bad</a>
            <a href="data:image/png;base64,YWJj">Data</a>
            <a href="https://example.invalid/">Link</a>
            """);
        Assert.Contains("<strong>Minh</strong>", output);
        Assert.Contains("data:image/png;base64,YWJj", output);
        Assert.Contains("href=\"https://example.invalid/\"", output);
        Assert.DoesNotContain("script", output);
        Assert.DoesNotContain("onerror", output);
        Assert.DoesNotContain("example.invalid/pixel", output);
        Assert.DoesNotContain("/api/settings/avatar", output);
        Assert.DoesNotContain("href=\"data:", output);
    }

    [Fact]
    public async Task DemoMailcowNeverCallsNetwork()
    {
        using var transport = new StubTransport(_ => throw new InvalidOperationException("Unexpected network request."));
        using var client = new HttpClient(transport);
        var service = new MailcowApi(client, new MailOptions { Mode = "Demo", ApiBase = "https://mx.example.invalid", ApiKey = "demo" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CallAsync("get/mailbox/all", null, CancellationToken.None));
        Assert.Equal(0, transport.Calls);
    }

    [Fact]
    public async Task MailcowPreservesWriteResultAndCredentialHeader()
    {
        using var transport = new StubTransport(request =>
        {
            Assert.Equal("https://mx.example.invalid/api/v1/add/alias", request.RequestUri?.AbsoluteUri);
            Assert.Equal("test-key", request.Headers.GetValues("X-API-Key").Single());
            return """[{"type":"success","msg":["alias_added"]}]""";
        });
        using var client = new HttpClient(transport);
        var service = new MailcowApi(client, Production());
        var result = await service.CallAsync("add/alias", new { address = "alias@example.invalid" }, CancellationToken.None);
        Assert.Equal("success", result[0].GetProperty("type").GetString());
    }

    [Fact]
    public async Task MailcowRejectsPartialWrites()
    {
        using var transport = new StubTransport(_ => """[{"type":"success"},{"type":"warning"}]""");
        using var client = new HttpClient(transport);
        var service = new MailcowApi(client, Production());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CallAsync("add/domain", new { }, CancellationToken.None));
    }

    [Fact]
    public async Task SharingCannotGrantAccessToAnExistingPersonalMailbox()
    {
        using var transport = new StubTransport(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            return """{"username":"private@example.invalid","attributes":{"shared":"0"}}""";
        });
        using var client = new HttpClient(transport);
        var sharing = new SharedMailboxProvisioner(new MailcowApi(client, Production()));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => sharing.ApplyAsync("private@example.invalid", "member@example.invalid", CancellationToken.None));
        Assert.Equal(1, transport.Calls);
    }

    [Fact]
    public async Task SieveVacationPreservesDotPrefixedLines()
    {
        using var transport = new StubTransport(request =>
        {
            if (request.Method == HttpMethod.Get)
                return "[]";
            using var payload = JsonDocument.Parse(request.Content!.ReadAsStringAsync().GetAwaiter().GetResult());
            var script = payload.RootElement.GetProperty("script_data").GetString();
            Assert.Contains("\r\n..\r\n", script);
            Assert.Contains("redirect :copy \"other@example.invalid\";", script);
            Assert.Contains("fileinto \"Archive\";", script);
            return """[{"type":"success"}]""";
        });
        using var client = new HttpClient(transport);
        var options = Production();
        var preferences = new MailPreferencesProvisioner(options, new MailcowApi(client, options));
        await preferences.ApplyAsync(
            new MailUser { Email = "minh@example.invalid", MailProvisioned = true }, "Xin chào\n.\nHẹn gặp lại",
            "other@example.invalid", [new MailRule { Subject = "Invoices", Target = "archive" }], CancellationToken.None);
        Assert.Equal(2, transport.Calls);
    }

    private static MailOptions Production() => new()
    {
        Mode = "Production", ApiBase = "https://mx.example.invalid", ApiKey = "test-key"
    };

    private sealed class StubTransport(Func<HttpRequestMessage, string> response) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(response(request), System.Text.Encoding.UTF8, "application/json")
            });
        }
    }
}
