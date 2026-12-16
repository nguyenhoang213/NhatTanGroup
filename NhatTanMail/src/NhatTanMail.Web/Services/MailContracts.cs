using Ganss.Xss;
using MimeKit;
using NhatTanMail.Data;
using System.Net;

namespace NhatTanMail.Services;

public sealed class MailboxNotConnectedException() : InvalidOperationException("Tài khoản chưa được kết nối máy chủ thư.");

public sealed class MailOptions
{
    public string Mode { get; set; } = "Production";
    public bool Demo => Mode.Equals("Demo", StringComparison.OrdinalIgnoreCase);
    public string Domain { get; set; } = "nhattangroup.vn";
    public string ImapHost { get; set; } = "";
    public int ImapPort { get; set; } = 993;
    public string SmtpHost { get; set; } = "";
    public int SmtpPort { get; set; } = 587;
    public string ApiBase { get; set; } = "";
    public string ApiKey { get; set; } = "";
}

public record MailQuery(string Folder = "inbox", string? Q = null, string? From = null,
    string? To = null, string? Subject = null, DateTimeOffset? After = null,
    DateTimeOffset? Before = null, bool Attachment = false, int Page = 1, string? Thread = null);
public record MailRow(string Id, string From, string SenderName, string To, string Subject, string Preview,
    DateTimeOffset Date, bool Read, bool Starred, bool Important, bool Attachment, string Thread);
public record FileInfoDto(string Id, string Name, long Size);
public record MailDetail(MailRow Row, string Html, string Cc, string Bcc, string MessageId,
    string References, IReadOnlyList<FileInfoDto> Files, string? ReplyToId = null);
public record MailPage(IReadOnlyList<MailRow> Items, int Page, bool More);
public record DraftInput(Guid Id, string? To, string? Cc, string? Bcc, string? Subject, string? Html,
    string? ReplyToId, string? References);
public record MailAction(string[]? Ids, string Operation, string? Target);
public record SendInput(Guid Id, DateTimeOffset? Due);
public record MailFolder(string Id, string Name, string Type = "folder");

public interface IMailbox
{
    Task<MailPage> ListAsync(MailUser user, MailQuery query, CancellationToken ct);
    Task<MailDetail?> ReadAsync(MailUser user, string id, CancellationToken ct);
    Task<MailFile?> DownloadAsync(MailUser user, string id, string file, CancellationToken ct);
    Task ChangeAsync(MailUser user, MailAction action, CancellationToken ct);
    Task<IReadOnlyList<MailFolder>> FoldersAsync(MailUser user, CancellationToken ct);
    Task AddFolderAsync(MailUser user, string name, CancellationToken ct);
}

public interface IMailDelivery
{
    Task<string?> SendAsync(MailUser user, StoredMail mail, CancellationToken ct);
}

public sealed class MailContent
{
    public static string Plain(string? value) => WebUtility.HtmlEncode(value ?? "").Replace("\n", "<br>");

    public string Clean(string? html)
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Clear();
        sanitizer.AllowedTags.UnionWith(["p", "div", "span", "br", "b", "strong", "i", "em", "u", "s",
            "ul", "ol", "li", "blockquote", "pre", "code", "table", "tbody", "thead", "tr", "td", "th", "a", "img", "hr"]);
        sanitizer.AllowedAttributes.Clear();
        sanitizer.AllowedAttributes.UnionWith(["href", "src", "alt", "colspan", "rowspan"]);
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.UnionWith(["https", "http", "mailto", "data"]);
        sanitizer.FilterUrl += (sender, args) =>
        {
            var url = args.OriginalUrl;
            if (args.Tag.LocalName == "img")
            {
                if (url.Length > 190000 || !System.Text.RegularExpressions.Regex.IsMatch(url,
                    @"\Adata:image/(?:png|jpeg|gif|webp);base64,[A-Za-z0-9+/]+={0,2}\z"))
                    args.SanitizedUrl = null;
            }
            else if (!Uri.TryCreate(url, UriKind.Absolute, out var parsed) ||
                parsed.Scheme is not ("https" or "http" or "mailto"))
                args.SanitizedUrl = null;
        };
        return sanitizer.Sanitize(html ?? "");
    }

    public static bool TryInlineImage(string? source, out string mediaType, out byte[] bytes)
    {
        mediaType = "";
        bytes = [];
        if (source is null || source.Length > 190000 || !source.StartsWith("data:image/", StringComparison.Ordinal))
            return false;
        var split = source.IndexOf(";base64,", StringComparison.Ordinal);
        if (split < 0)
            return false;
        mediaType = source[5..split];
        if (mediaType is not ("image/png" or "image/jpeg" or "image/gif" or "image/webp"))
            return false;
        try
        {
            bytes = Convert.FromBase64String(source[(split + 8)..]);
            return bytes.Length is > 0 and <= 140000;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static InternetAddressList ParseAddresses(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return new InternetAddressList();
        if (value.Length > 4000 || !InternetAddressList.TryParse(value, out var addresses) ||
            addresses.Any(x => x is not MailboxAddress) ||
            addresses.Mailboxes.Any(x => !x.Address.Contains('@')))
            throw new InvalidOperationException("Địa chỉ email không hợp lệ.");
        return addresses;
    }
}

public sealed class AttachmentService
{
    public const int Limit = 10 * 1024 * 1024;
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".txt", ".csv", ".docx", ".xlsx", ".pptx", ".zip" };

    public async Task<MailFile> ReadAsync(IFormFile upload, CancellationToken ct)
    {
        var name = Path.GetFileName(upload.FileName.Replace('\\', '/'));
        var extension = Path.GetExtension(name);
        if (upload.Length is <= 0 or > Limit || name.Length > 160 || !Extensions.Contains(extension))
            throw new InvalidOperationException("Định dạng hoặc dung lượng tệp không được hỗ trợ.");
        using var buffer = new MemoryStream();
        await upload.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        if (bytes.AsSpan().StartsWith("MZ"u8) || bytes.AsSpan().StartsWith(new byte[] { 127, 69, 76, 70 }))
            throw new InvalidOperationException("Tệp thực thi bị chặn.");
        return new MailFile { Name = name, Bytes = bytes };
    }
}
