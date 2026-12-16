using MailKit;
using MailKit.Net.Imap;
using Microsoft.EntityFrameworkCore;
using NhatTanMail.Data;

namespace NhatTanMail.Services;

public sealed class MailSynchronization(MailDb db, MailOptions options, ImapMailbox imap)
{
    public async Task<string> WaitForInboxAsync(MailUser user, string? cursor, CancellationToken ct)
    {
        if (options.Demo)
        {
            var first = await db.Mail.Where(x => x.OwnerId == user.Id && x.Folder == "inbox")
                .OrderByDescending(x => x.Date).Select(x => (Guid?)x.Id).FirstOrDefaultAsync(ct);
            return first?.ToString("N") ?? "";
        }
        using var client = await imap.ConnectAsync(user, ct);
        var inbox = client.Inbox;
        await inbox.OpenAsync(FolderAccess.ReadOnly, ct);
        var current = Cursor(inbox);
        if (cursor != current || !client.Capabilities.HasFlag(ImapCapabilities.Idle))
            return current;

        using var done = new CancellationTokenSource(TimeSpan.FromSeconds(22));
        void Changed(object? sender, EventArgs args) => done.Cancel();
        inbox.CountChanged += Changed;
        try
        {
            await client.IdleAsync(done.Token, ct);
            await inbox.CloseAsync(false, ct);
            await inbox.OpenAsync(FolderAccess.ReadOnly, ct);
            return Cursor(inbox);
        }
        finally
        {
            inbox.CountChanged -= Changed;
        }
    }

    private static string Cursor(IMailFolder inbox) => $"{inbox.UidValidity}:{inbox.UidNext?.Id ?? 0}:{inbox.Count}";
}
