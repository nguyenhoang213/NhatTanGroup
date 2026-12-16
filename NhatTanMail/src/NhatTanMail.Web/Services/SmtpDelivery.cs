using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using MimeKit;
using MimeKit.Utils;
using AngleSharp.Html.Parser;
using NhatTanMail.Data;

namespace NhatTanMail.Services;

public sealed class SmtpDelivery(MailOptions options, IDataProtectionProvider protection,
    ImapMailbox imap, ILogger<SmtpDelivery> logger) : IMailDelivery
{
    public async Task<string?> SendAsync(MailUser user, StoredMail mail, CancellationToken ct)
    {
        if (options.Demo)
            throw new InvalidOperationException("SMTP không khả dụng trong chế độ Demo.");
        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(user.DisplayName, user.Email!));
        message.To.AddRange(MailContent.ParseAddresses(mail.To));
        message.Cc.AddRange(MailContent.ParseAddresses(mail.Cc));
        message.Bcc.AddRange(MailContent.ParseAddresses(mail.Bcc));
        message.Subject = mail.Subject;
        message.MessageId = mail.MessageId;
        message.InReplyTo = mail.ReplyToId;
        foreach (var reference in mail.References.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            message.References.Add(reference);
        var body = new BodyBuilder();
        var document = new HtmlParser().ParseDocument(mail.Html);
        foreach (var image in document.QuerySelectorAll("img[src]"))
        {
            var source = image.GetAttribute("src");
            if (!MailContent.TryInlineImage(source, out var imageType, out var bytes))
                continue;
            var subtype = imageType[(imageType.IndexOf('/') + 1)..];
            var resource = body.LinkedResources.Add("image." + subtype, bytes, ContentType.Parse(imageType));
            resource.ContentId = MimeUtils.GenerateMessageId();
            image.SetAttribute("src", "cid:" + resource.ContentId);
        }
        body.HtmlBody = document.Body?.InnerHtml ?? mail.Html;
        foreach (var file in mail.Files)
            body.Attachments.Add(file.Name, file.Bytes, ContentType.Parse(file.MediaType));
        message.Body = body.ToMessageBody();

        using var smtp = new SmtpClient { Timeout = 30000 };
        await smtp.ConnectAsync(options.SmtpHost, options.SmtpPort,
            options.SmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        await smtp.AuthenticateAsync(user.Email!, MailPassword.Read(user, protection), ct);
        await smtp.SendAsync(message, ct);

        try
        {
            using var client = await imap.ConnectAsync(user, ct);
            var folder = client.GetFolder(SpecialFolder.Sent) ?? throw new InvalidOperationException("Thiếu thư mục Sent.");
            await folder.AppendAsync(message, MessageFlags.Seen, ct);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMTP đã chấp nhận thư {MessageId}, IMAP chưa xác nhận bản sao Sent.", mail.MessageId);
            return "SMTP đã chấp nhận thư. Chưa xác nhận bản sao trong Thư đã gửi.";
        }
    }
}
