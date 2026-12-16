using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using MimeKit;
using AngleSharp.Html.Parser;
using NhatTanMail.Data;
using System.Text;

namespace NhatTanMail.Services;

public sealed class ImapMailbox(MailOptions options, IDataProtectionProvider protection, MailContent content) : IMailbox
{
    private static readonly Dictionary<string, SpecialFolder> Special = new()
    {
        ["sent"] = SpecialFolder.Sent, ["spam"] = SpecialFolder.Junk,
        ["trash"] = SpecialFolder.Trash, ["archive"] = SpecialFolder.Archive
    };

    public async Task<ImapClient> ConnectAsync(MailUser user, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(options.ImapHost) || user.MailSecret is null)
            throw new MailboxNotConnectedException();
        var password = MailPassword.Read(user, protection);
        var client = new ImapClient { Timeout = 15000 };
        try
        {
            await client.ConnectAsync(options.ImapHost, options.ImapPort, SecureSocketOptions.SslOnConnect, ct);
            await client.AuthenticateAsync(user.Email!, password, ct);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private async Task<IReadOnlyList<IMailFolder>> GetFoldersAsync(ImapClient client, CancellationToken ct)
    {
        var folders = new Dictionary<string, IMailFolder>(StringComparer.Ordinal);
        foreach (var folderNamespace in client.PersonalNamespaces.Concat(client.SharedNamespaces).Concat(client.OtherNamespaces))
        {
            foreach (var folder in await client.GetFoldersAsync(folderNamespace, cancellationToken: ct))
                folders.TryAdd(folder.FullName, folder);
        }
        folders.TryAdd(client.Inbox.FullName, client.Inbox);
        return folders.Values.ToList();
    }

    private static IMailFolder? Find(ImapClient client, IEnumerable<IMailFolder> folders, string id)
    {
        if (id == "inbox")
            return client.Inbox;
        if (Special.TryGetValue(id, out var special))
            return client.GetFolder(special) ?? folders.FirstOrDefault(x => x.Name.Equals(id == "spam" ? "Junk" : id, StringComparison.OrdinalIgnoreCase));
        return folders.FirstOrDefault(x => FolderId(x.FullName) == id);
    }

    private static string FolderId(string name) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(name));

    public async Task<IReadOnlyList<MailFolder>> FoldersAsync(MailUser user, CancellationToken ct)
    {
        using var client = await ConnectAsync(user, ct);
        var folders = await GetFoldersAsync(client, ct);
        var result = new List<MailFolder> { new("inbox", "Hộp thư đến") };
        var reserved = new HashSet<string> { client.Inbox.FullName };
        foreach (var pair in Special)
        {
            if (Find(client, folders, pair.Key) is { } folder)
            {
                reserved.Add(folder.FullName);
                result.Add(new MailFolder(pair.Key, folder.FullName));
            }
        }
        result.AddRange(folders.Where(x => !reserved.Contains(x.FullName) && IsSelectable(x) &&
            !x.Attributes.HasFlag(FolderAttributes.Drafts)).Select(x => new MailFolder(FolderId(x.FullName), x.FullName)));
        return result;
    }

    public async Task AddFolderAsync(MailUser user, string name, CancellationToken ct)
    {
        using var client = await ConnectAsync(user, ct);
        await client.GetFolder(client.PersonalNamespaces[0]).CreateAsync(name, true, ct);
    }

    public async Task<MailPage> ListAsync(MailUser user, MailQuery query, CancellationToken ct)
    {
        using var client = await ConnectAsync(user, ct);
        var folders = await GetFoldersAsync(client, ct);
        var page = Math.Clamp(query.Page, 1, 200);
        var skip = (page - 1) * DemoMailbox.PageSize;
        var take = DemoMailbox.PageSize + 1;
        var across = query.Folder is "all" or "starred" or "important" || query.Folder.StartsWith("label-", StringComparison.Ordinal);
        var selected = across
            ? folders.Where(x => IsSelectable(x) && !x.Attributes.HasFlag(FolderAttributes.Drafts)
                && x.FullName != Find(client, folders, "trash")?.FullName && x.FullName != Find(client, folders, "spam")?.FullName)
            : new[] { Find(client, folders, query.Folder) }.OfType<IMailFolder>();
        var predicate = BuildSearch(query);
        var results = new List<MailRow>();
        foreach (var folder in selected)
        {
            await folder.OpenAsync(FolderAccess.ReadOnly, ct);
            var uids = await folder.SearchAsync(predicate, ct);
            var window = uids.OrderByDescending(x => x.Id).Skip(across || query.Attachment ? 0 : skip)
                .Take(query.Attachment ? uids.Count : across ? skip + take : take).ToList();
            if (window.Count == 0)
                continue;
            var matched = 0;
            foreach (var batch in window.Chunk(100))
            {
                var summaries = await folder.FetchAsync(batch,
                    MessageSummaryItems.Envelope | MessageSummaryItems.Flags | MessageSummaryItems.InternalDate |
                    MessageSummaryItems.References | MessageSummaryItems.BodyStructure, ct);
                foreach (var x in summaries.OrderByDescending(x => x.UniqueId.Id))
                {
                    if (query.Attachment && !x.Attachments.Any())
                        continue;
                    matched++;
                    if (query.Attachment && !across && matched <= skip)
                        continue;
                    var envelope = x.Envelope ?? new Envelope();
                    var from = envelope.From?.Mailboxes.FirstOrDefault();
                    var flags = x.Flags ?? MessageFlags.None;
                    results.Add(new MailRow(Key(folder, x.UniqueId), from?.Address ?? "", from?.Name ?? "",
                        envelope.To?.ToString() ?? "", envelope.Subject ?? "", "", x.InternalDate ?? envelope.Date ?? DateTimeOffset.UnixEpoch,
                        flags.HasFlag(MessageFlags.Seen), flags.HasFlag(MessageFlags.Flagged), x.Keywords?.Contains("Important") == true,
                        x.Attachments.Any(), x.References?.FirstOrDefault() ?? envelope.InReplyTo ?? envelope.MessageId ?? Key(folder, x.UniqueId)));
                }
                if (matched >= (across || query.Attachment ? skip + take : take))
                    break;
            }
        }
        var sorted = results.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).Skip(across ? skip : 0).Take(take).ToList();
        return new MailPage(sorted.Take(take - 1).ToList(), page, sorted.Count == take);
    }

    private static SearchQuery BuildSearch(MailQuery query)
    {
        var result = SearchQuery.NotDeleted;
        if (!string.IsNullOrWhiteSpace(query.Q))
            result = result.And(SearchQuery.MessageContains(query.Q));
        if (!string.IsNullOrWhiteSpace(query.From))
            result = result.And(SearchQuery.FromContains(query.From));
        if (!string.IsNullOrWhiteSpace(query.To))
            result = result.And(SearchQuery.ToContains(query.To));
        if (!string.IsNullOrWhiteSpace(query.Subject))
            result = result.And(SearchQuery.SubjectContains(query.Subject));
        if (query.Thread is { } thread)
        {
            var id = "<" + thread + ">";
            var matching = SearchQuery.HeaderContains("Message-ID", id).Or(SearchQuery.HeaderContains("References", id))
                .Or(SearchQuery.HeaderContains("In-Reply-To", id));
            result = result.And(matching);
        }
        if (query.After is { } after)
            result = result.And(SearchQuery.DeliveredAfter(after.DateTime.Date));
        if (query.Before is { } before)
            result = result.And(SearchQuery.DeliveredBefore(before.DateTime.Date));
        if (query.Folder == "starred")
            result = result.And(SearchQuery.Flagged);
        if (query.Folder == "important")
            result = result.And(SearchQuery.HasKeyword("Important"));
        if (query.Folder.StartsWith("label-", StringComparison.Ordinal))
            result = result.And(SearchQuery.HasKeyword(query.Folder));
        return result;
    }

    private static bool IsSelectable(IMailFolder folder) =>
        (folder.Attributes & (FolderAttributes.NoSelect | FolderAttributes.NonExistent)) == 0;

    private static string Key(IMailFolder folder, UniqueId uid) => $"{FolderId(folder.FullName)}.{folder.UidValidity}.{uid.Id}";

    private async Task<(IMailFolder Folder, UniqueId Uid)?> LocateAsync(ImapClient client, string id, FolderAccess access, CancellationToken ct)
    {
        var parts = id.Split('.');
        if (parts.Length != 3 || !uint.TryParse(parts[1], out var validity) || !uint.TryParse(parts[2], out var number) || number == 0)
            return null;
        var folder = (await GetFoldersAsync(client, ct)).FirstOrDefault(x => FolderId(x.FullName) == parts[0]);
        if (folder is null || !IsSelectable(folder))
            return null;
        await folder.OpenAsync(access, ct);
        return validity == folder.UidValidity ? (folder, new UniqueId(validity, number)) : null;
    }

    public async Task<MailDetail?> ReadAsync(MailUser user, string id, CancellationToken ct)
    {
        using var client = await ConnectAsync(user, ct);
        if (await LocateAsync(client, id, FolderAccess.ReadOnly, ct) is not { } item)
            return null;
        try
        {
            var summary = (await item.Folder.FetchAsync([item.Uid], MessageSummaryItems.Envelope |
                MessageSummaryItems.Flags | MessageSummaryItems.InternalDate | MessageSummaryItems.References |
                MessageSummaryItems.BodyStructure, ct)).FirstOrDefault();
            if (summary is null)
                return null;
            var envelope = summary.Envelope ?? new Envelope();
            var from = envelope.From?.Mailboxes.FirstOrDefault();
            var files = summary.Attachments.OfType<BodyPartBasic>().Select((x, i) =>
                new FileInfoDto(i.ToString(), x.FileName ?? "attachment", x.Octets)).ToArray();
            var row = new MailRow(id, from?.Address ?? "", from?.Name ?? "", envelope.To?.ToString() ?? "",
                envelope.Subject ?? "", "", summary.InternalDate ?? envelope.Date ?? DateTimeOffset.UnixEpoch,
                summary.Flags?.HasFlag(MessageFlags.Seen) == true,
                summary.Flags?.HasFlag(MessageFlags.Flagged) == true, summary.Keywords?.Contains("Important") == true,
                files.Length != 0, summary.References?.FirstOrDefault() ?? envelope.InReplyTo ?? envelope.MessageId ?? id);
            var text = summary.HtmlBody ?? summary.TextBody;
            var html = "";
            if (text is { Octets: <= 4194304 } && await item.Folder.GetBodyPartAsync(item.Uid, text, ct) is TextPart part)
                html = part.IsHtml ? await InlineHtmlAsync(part.Text, summary, item.Folder, item.Uid, ct) : MailContent.Plain(part.Text);
            else if (text is not null)
                html = "<p>Nội dung thư vượt quá giới hạn hiển thị.</p>";
            return new MailDetail(row, html, envelope.Cc?.ToString() ?? "", "", envelope.MessageId ?? "",
                string.Join(' ', summary.References ?? []), files, envelope.InReplyTo);
        }
        catch (MessageNotFoundException)
        {
            return null;
        }
    }

    private async Task<string> InlineHtmlAsync(string html, IMessageSummary summary, IMailFolder folder, UniqueId uid, CancellationToken ct)
    {
        var document = new HtmlParser().ParseDocument(html);
        foreach (var image in document.QuerySelectorAll("img[src^='cid:']").Take(8))
        {
            var id = image.GetAttribute("src")![4..].Trim('<', '>');
            var match = summary.BodyParts.FirstOrDefault(x => x.ContentId?.Trim('<', '>') == id && x.Octets is > 0 and <= 185000 &&
                x.ContentType.MimeType is "image/png" or "image/jpeg" or "image/gif" or "image/webp");
            if (match is null || await folder.GetBodyPartAsync(uid, match, ct) is not MimePart { Content: { } mime })
                continue;
            using var buffer = new MemoryStream();
            await mime.DecodeToAsync(buffer, ct);
            if (buffer.Length is > 0 and <= 140000)
                image.SetAttribute("src", $"data:{match.ContentType.MimeType};base64,{Convert.ToBase64String(buffer.ToArray())}");
        }
        return content.Clean(document.Body?.InnerHtml ?? html);
    }

    public async Task<MailFile?> DownloadAsync(MailUser user, string id, string file, CancellationToken ct)
    {
        if (!int.TryParse(file, out var index) || index < 0)
            return null;
        using var client = await ConnectAsync(user, ct);
        if (await LocateAsync(client, id, FolderAccess.ReadOnly, ct) is not { } item)
            return null;
        var summary = (await item.Folder.FetchAsync([item.Uid], MessageSummaryItems.BodyStructure, ct)).FirstOrDefault();
        if (summary?.Attachments.OfType<BodyPartBasic>().ElementAtOrDefault(index) is not { } body ||
            body.Octets > AttachmentService.Limit * 2L)
            return null;
        if (await item.Folder.GetBodyPartAsync(item.Uid, body, ct) is not MimePart part)
            return null;
        using var stream = new MemoryStream();
        if (part.Content is null)
            return null;
        await part.Content.DecodeToAsync(stream, ct);
        return stream.Length <= AttachmentService.Limit
            ? new MailFile { Name = Path.GetFileName((part.FileName ?? "attachment").Replace('\\', '/')), Bytes = stream.ToArray() }
            : null;
    }

    public async Task ChangeAsync(MailUser user, MailAction action, CancellationToken ct)
    {
        using var client = await ConnectAsync(user, ct);
        var folders = await GetFoldersAsync(client, ct);
        foreach (var id in action.Ids ?? [])
        {
            if (await LocateAsync(client, id, FolderAccess.ReadWrite, ct) is not { } item)
                continue;
            switch (action.Operation)
            {
                case "read": await item.Folder.AddFlagsAsync(item.Uid, MessageFlags.Seen, true, ct); break;
                case "unread": await item.Folder.RemoveFlagsAsync(item.Uid, MessageFlags.Seen, true, ct); break;
                case "star": await item.Folder.AddFlagsAsync(item.Uid, MessageFlags.Flagged, true, ct); break;
                case "unstar": await item.Folder.RemoveFlagsAsync(item.Uid, MessageFlags.Flagged, true, ct); break;
                case "important": await item.Folder.AddFlagsAsync(item.Uid, MessageFlags.None, new HashSet<string> { "Important" }, true, ct); break;
                case "unimportant": await item.Folder.RemoveFlagsAsync(item.Uid, MessageFlags.None, new HashSet<string> { "Important" }, true, ct); break;
                case "label":
                    await item.Folder.AddFlagsAsync(item.Uid, MessageFlags.None, new HashSet<string> { action.Target! }, true, ct);
                    break;
                case "unlabel":
                    await item.Folder.RemoveFlagsAsync(item.Uid, MessageFlags.None, new HashSet<string> { action.Target! }, true, ct);
                    break;
                case "archive":
                case "trash":
                case "restore":
                case "move":
                    var target = action.Operation == "restore" ? "inbox" : action.Target ?? action.Operation;
                    var folder = Find(client, folders, target) ?? throw new InvalidOperationException("Thư mục đích không tồn tại.");
                    if (folder.FullName != item.Folder.FullName)
                        await item.Folder.MoveToAsync(item.Uid, folder, ct);
                    break;
                default: throw new InvalidOperationException("Thao tác không hợp lệ.");
            }
        }
    }
}

public static class MailPassword
{
    private const string Purpose = "NhatTanMail.MailboxCredential.v1";
    public static string Read(MailUser user, IDataProtectionProvider provider) => user.MailSecret is { } secret
        ? provider.CreateProtector(Purpose).Unprotect(secret)
        : throw new InvalidOperationException("Chưa cấu hình thông tin xác thực hộp thư.");
    public static string Protect(string secret, IDataProtectionProvider provider) => provider.CreateProtector(Purpose).Protect(secret);
}
