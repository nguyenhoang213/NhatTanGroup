using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Security;
using System.Net.Sockets;

namespace NhatTanMail.Services;

public sealed class MailServerHealth(MailOptions options)
{
    public async Task<MailProtocolStatus> CheckAsync(CancellationToken ct)
    {
        if (options.Demo)
            return new MailProtocolStatus("simulated", "simulated");
        var imap = CheckAsync(() => new ImapClient(), options.ImapHost, options.ImapPort, SecureSocketOptions.SslOnConnect, ct);
        var smtp = CheckAsync(() => new SmtpClient(), options.SmtpHost, options.SmtpPort,
            options.SmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        return new MailProtocolStatus(await imap, await smtp);
    }

    private static async Task<string> CheckAsync(Func<IMailService> createClient, string host, int port,
        SecureSocketOptions security, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || Uri.CheckHostName(host) == UriHostNameType.Unknown || port is < 1 or > 65535)
            return "unconfigured";

        using var client = createClient();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(6));
        try
        {
            await client.ConnectAsync(host, port, security, budget.Token);
            return client.IsSecure ? "online" : "unavailable";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is
            (IOException or SocketException or OperationCanceledException or SslHandshakeException or ProtocolException
            or CommandException or NotSupportedException))
        {
            return "unavailable";
        }
    }
}

public sealed record MailProtocolStatus(string Imap, string Smtp);
