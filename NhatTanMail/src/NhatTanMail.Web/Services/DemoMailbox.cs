using Microsoft.EntityFrameworkCore;
using NhatTanMail.Data;
using System.Text.RegularExpressions;

namespace NhatTanMail.Services;

public sealed partial class DemoMailbox(MailDb db, MailContent content) : IMailbox, IMailDelivery
{
    public const int PageSize = 25;

    public async Task<MailPage> ListAsync(MailUser user, MailQuery query, CancellationToken ct)
    {
        var scope = user.Id;
        if (query.Folder.StartsWith("shared:", StringComparison.Ordinal))
        {
            if (!(await SharedFoldersAsync(user, ct)).Any(x => x.Id == query.Folder))
                return new MailPage([], 1, false);
            scope = query.Folder;
            query = query with { Folder = "inbox" };
        }
        var source = db.Mail.Where(x => x.OwnerId == scope);
        source = query.Folder switch
        {
            "all" => source.Where(x => x.Folder != "trash" && x.Folder != "spam" && x.Folder != "drafts" && x.Folder != "outbox"),
            "starred" => source.Where(x => x.Starred && x.Folder != "trash" && x.Folder != "spam"),
            "important" => source.Where(x => x.Important && x.Folder != "trash" && x.Folder != "spam"),
            _ when query.Folder.StartsWith("label-", StringComparison.Ordinal) => source.Where(x => x.Folder != "drafts" &&
                x.Folder != "outbox" && db.Settings.Any(label => label.OwnerId == user.Id && label.Kind == "label-member" &&
                    label.Key.StartsWith(query.Folder + ":") && label.Value == x.Id.ToString())),
            _ => source.Where(x => x.Folder == query.Folder)
        };
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var term = query.Q.Trim().ToLowerInvariant();
            source = source.Where(x => x.Subject.ToLower().Contains(term) || x.From.ToLower().Contains(term)
                || x.SenderName.ToLower().Contains(term) || x.Html.ToLower().Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(query.From))
            source = source.Where(x => x.From.ToLower().Contains(query.From.ToLower()));
        if (!string.IsNullOrWhiteSpace(query.To))
            source = source.Where(x => x.To.ToLower().Contains(query.To.ToLower()));
        if (!string.IsNullOrWhiteSpace(query.Subject))
            source = source.Where(x => x.Subject.ToLower().Contains(query.Subject.ToLower()));
        if (query.Thread is { } thread)
            source = source.Where(x => x.MessageId == thread || x.ReplyToId == thread || x.References == thread ||
                x.References.StartsWith(thread + " "));
        if (query.After is { } after)
            source = source.Where(x => x.Date >= after);
        if (query.Before is { } before)
            source = source.Where(x => x.Date < before);
        if (query.Attachment)
            source = source.Where(x => x.Files.Any());
        var page = Math.Clamp(query.Page, 1, 500);
        var items = await source.OrderByDescending(x => x.Date).ThenBy(x => x.Id)
            .Skip((page - 1) * PageSize).Take(PageSize + 1)
            .Select(x => new { Mail = x, HasFiles = x.Files.Any() }).ToListAsync(ct);
        return new MailPage(items.Take(PageSize).Select(x => Row(x.Mail, x.HasFiles)).ToList(), page, items.Count > PageSize);
    }

    public async Task<MailDetail?> ReadAsync(MailUser user, string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var key))
            return null;
        var scopes = await AccessibleScopesAsync(user, ct);
        var item = await db.Mail.Where(x => scopes.Contains(x.OwnerId) && x.Id == key)
            .Select(x => new { Mail = x, Files = x.Files.Select(f => new FileInfoDto(f.Id.ToString(), f.Name, f.Bytes.Length)).ToList() })
            .SingleOrDefaultAsync(ct);
        return item is null ? null : new MailDetail(Row(item.Mail, item.Files.Count != 0), content.Clean(item.Mail.Html),
            item.Mail.Cc, item.Mail.Folder is "sent" or "drafts" ? item.Mail.Bcc : "", item.Mail.MessageId, item.Mail.References, item.Files, item.Mail.ReplyToId);
    }

    public async Task<MailFile?> DownloadAsync(MailUser user, string id, string file, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var mailId) || !Guid.TryParse(file, out var fileId))
            return null;
        var scopes = await AccessibleScopesAsync(user, ct);
        return await db.Mail.Where(x => scopes.Contains(x.OwnerId) && x.Id == mailId)
            .SelectMany(x => x.Files).SingleOrDefaultAsync(x => x.Id == fileId, ct);
    }

    public async Task ChangeAsync(MailUser user, MailAction action, CancellationToken ct)
    {
        var ids = (action.Ids ?? []).Where(id => Guid.TryParse(id, out _)).Select(Guid.Parse).ToArray();
        var folders = await FoldersAsync(user, ct);
        var scopes = await AccessibleScopesAsync(user, ct);
        var items = await db.Mail.Where(x => scopes.Contains(x.OwnerId) && ids.Contains(x.Id) &&
            x.Folder != "drafts" && x.Folder != "outbox").ToListAsync(ct);
        if (items.Any(x => x.OwnerId != user.Id) && action.Operation is not ("read" or "unread" or "star" or "unstar" or "important" or "unimportant"))
            throw new InvalidOperationException("Hộp thư dùng chung chỉ hỗ trợ cập nhật trạng thái thư.");
        if (action.Operation is "label" or "unlabel")
        {
            var prefix = action.Target + ":";
            foreach (var item in items)
            {
                var member = await db.Settings.SingleOrDefaultAsync(x => x.OwnerId == user.Id && x.Kind == "label-member" &&
                    x.Key == prefix + item.Id, ct);
                if (action.Operation == "label" && member is null)
                    db.Settings.Add(new MailSetting { OwnerId = user.Id, Kind = "label-member", Key = prefix + item.Id, Value = item.Id.ToString() });
                if (action.Operation == "unlabel" && member is not null)
                    db.Settings.Remove(member);
            }
            await db.SaveChangesAsync(ct);
            return;
        }
        foreach (var item in items)
        {
            switch (action.Operation)
            {
                case "read": item.Read = true; break;
                case "unread": item.Read = false; break;
                case "star": item.Starred = true; break;
                case "unstar": item.Starred = false; break;
                case "important": item.Important = true; break;
                case "unimportant": item.Important = false; break;
                case "archive": item.Folder = "archive"; break;
                case "trash":
                    if (item.Folder != "trash")
                        item.PreviousFolder = item.Folder;
                    item.Folder = "trash";
                    break;
                case "restore": item.Folder = item.PreviousFolder ?? "inbox"; break;
                case "move" when action.Target is not ("drafts" or "sent") && folders.Any(x => x.Id == action.Target && x.Type == "folder"):
                    item.Folder = action.Target!;
                    break;
                default: throw new InvalidOperationException("Thao tác hoặc thư mục không hợp lệ.");
            }
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<MailFolder>> FoldersAsync(MailUser user, CancellationToken ct)
    {
        var custom = await db.Settings.Where(x => x.OwnerId == user.Id && x.Kind == "folder").OrderBy(x => x.Value)
            .Select(x => new MailFolder(x.Key, x.Value)).ToListAsync(ct);
        return custom.Prepend(new MailFolder("spam", "Thư rác"))
            .Prepend(new MailFolder("archive", "Lưu trữ")).Prepend(new MailFolder("inbox", "Hộp thư đến"))
            .Concat(await SharedFoldersAsync(user, ct)).ToArray();
    }

    private async Task<string[]> AccessibleScopesAsync(MailUser user, CancellationToken ct) =>
        (await SharedFoldersAsync(user, ct)).Select(x => x.Id).Append(user.Id).ToArray();

    private async Task<IReadOnlyList<MailFolder>> SharedFoldersAsync(MailUser user, CancellationToken ct)
    {
        var entries = await db.Settings.Where(x => x.OwnerId == "" && x.Kind == "address" && x.Value.StartsWith("shared|")).ToListAsync(ct);
        return entries.Where(x => x.Value["shared|".Length..].Split(',').Contains(user.Email, StringComparer.OrdinalIgnoreCase))
            .Select(x => new MailFolder("shared:" + x.Key, x.Key, "shared")).ToList();
    }

    public async Task AddFolderAsync(MailUser user, string name, CancellationToken ct)
    {
        if (await db.Settings.AnyAsync(x => x.OwnerId == user.Id && x.Kind == "folder" && x.Value == name, ct))
            throw new InvalidOperationException("Thư mục đã tồn tại.");
        db.Settings.Add(new MailSetting { OwnerId = user.Id, Kind = "folder", Key = Guid.NewGuid().ToString("N"), Value = name });
        await db.SaveChangesAsync(ct);
    }

    public async Task<string?> SendAsync(MailUser user, StoredMail mail, CancellationToken ct)
    {
        var addresses = MailContent.ParseAddresses(mail.To).Mailboxes
            .Concat(MailContent.ParseAddresses(mail.Cc).Mailboxes)
            .Concat(MailContent.ParseAddresses(mail.Bcc).Mailboxes)
            .Select(x => x.Address.ToUpperInvariant()).Distinct().ToList();
        var aliases = await db.Settings.Where(x => x.OwnerId == "" && x.Kind == "address").ToListAsync(ct);
        var originals = addresses.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var alias in aliases.Where(x => originals.Contains(x.Key)))
        {
            var parts = alias.Value.Split('|', 2);
            if (parts.Length == 2 && parts[0] is "alias" or "group" or "forward")
                addresses.AddRange(parts[1].Split(',').Select(x => x.ToUpperInvariant()));
            if (parts.Length == 2 && parts[0] == "shared")
                db.Mail.Add(CopyFor("shared:" + alias.Key, user, mail));
        }
        var recipients = await db.Users.Where(x => !x.Disabled && addresses.Contains(x.NormalizedEmail!)).ToListAsync(ct);
        var recipientIds = recipients.Select(x => x.Id).ToArray();
        var preferences = await db.Settings.Where(x => recipientIds.Contains(x.OwnerId) && x.Kind == "preference" && x.Value != "")
            .ToListAsync(ct);
        var delivered = recipientIds.ToHashSet();
        foreach (var recipient in recipients)
        {
            var received = await DeliverAsync(recipient, user, mail, ct);
            if (received.Folder == "spam")
                continue;
            var forward = preferences.FirstOrDefault(x => x.OwnerId == recipient.Id && x.Key == "forward")?.Value.ToUpperInvariant();
            if (forward is not null)
            {
                var target = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == forward && !x.Disabled, ct);
                if (target is not null && delivered.Add(target.Id))
                    await DeliverAsync(target, user, mail, ct);
            }
            var away = preferences.FirstOrDefault(x => x.OwnerId == recipient.Id && x.Key == "away")?.Value;
            if (away is not null && user.Id != recipient.Id)
            {
                var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
                if (!await db.Mail.AnyAsync(x => x.OwnerId == user.Id && x.From == recipient.Email &&
                    x.MessageId.StartsWith("away-") && x.Date >= today, ct))
                {
                    db.Mail.Add(new StoredMail { OwnerId = user.Id, From = recipient.Email!,
                        SenderName = recipient.DisplayName, To = user.Email!, Subject = "Trả lời tự động: " + mail.Subject,
                        Html = MailContent.Plain(away), ReplyToId = mail.MessageId,
                        MessageId = "away-" + Guid.NewGuid().ToString("N") + "@" + recipient.Email!.Split('@')[1] });
                }
            }
        }
        return null;
    }

    private async Task<StoredMail> DeliverAsync(MailUser recipient, MailUser user, StoredMail mail, CancellationToken ct)
    {
        var rules = await db.Rules.Where(x => x.OwnerId == recipient.Id).OrderByDescending(x => x.Target == "allow" || x.Target == "block").ThenBy(x => x.Id).ToListAsync(ct);
        var rule = rules.FirstOrDefault(x => (x.Sender.Length == 0 || x.Sender.Equals(user.Email, StringComparison.OrdinalIgnoreCase))
            && mail.Subject.Contains(x.Subject, StringComparison.OrdinalIgnoreCase));
        var received = CopyFor(recipient.Id, user, mail);
        received.Folder = rule?.Target switch { "block" or "spam" => "spam", "archive" => "archive", _ => "inbox" };
        received.Important = rule?.Target == "important";
        db.Mail.Add(received);
        return received;
    }

    private static StoredMail CopyFor(string owner, MailUser user, StoredMail mail) => new()
    {
        OwnerId = owner, From = user.Email!, SenderName = user.DisplayName,
        To = mail.To, Cc = mail.Cc, Subject = mail.Subject, Html = mail.Html, MessageId = mail.MessageId,
        ReplyToId = mail.ReplyToId, References = mail.References,
        Files = mail.Files.Select(x => new MailFile { Name = x.Name, MediaType = x.MediaType, Bytes = x.Bytes }).ToList()
    };

    public static MailRow Row(StoredMail mail, bool attachments)
    {
        var preview = System.Net.WebUtility.HtmlDecode(Tags().Replace(mail.Html, " ")).Trim();
        var thread = mail.References.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return new MailRow(mail.Id.ToString(), mail.From, mail.SenderName, mail.To, mail.Subject,
            preview[..Math.Min(preview.Length, 130)], mail.Date, mail.Read, mail.Starred, mail.Important,
            attachments, thread ?? mail.ReplyToId ?? mail.MessageId);
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();
}
