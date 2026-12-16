using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using NhatTanMail.Data;
using NhatTanMail.Services;

namespace NhatTanMail.Controllers;

[Authorize]
public sealed class WebmailController(UserManager<MailUser> users, MailDb db, IMailbox mailbox,
    DemoMailbox local, MailOptions options, MailContent content, AttachmentService attachments, MailSynchronization synchronization) : Controller
{
    private async Task<MailUser> CurrentAsync() => (await users.GetUserAsync(User))!;

    [HttpGet("/")]
    public async Task<IActionResult> Index()
    {
        ViewBag.Demo = options.Demo;
        ViewBag.Admin = User.IsInRole("SuperAdmin") || Permissions.All.Any(x => User.HasClaim("permission", x));
        return View(await CurrentAsync());
    }

    [HttpGet("/api/mail")]
    public async Task<IActionResult> List([FromQuery] MailQuery query, CancellationToken ct)
    {
        var user = await CurrentAsync();
        if (!ModelState.IsValid || query.Folder?.Length > 450 ||
            new[] { query.Q, query.From, query.To, query.Subject }.Any(x => x?.Length > 254) ||
            (query.Thread is not null && SafeId(query.Thread) is null))
            return BadRequest(new { error = "Điều kiện tìm kiếm không hợp lệ." });
        if (string.IsNullOrWhiteSpace(query.Folder))
            query = query with { Folder = "inbox" };
        if (query.Folder.StartsWith("label-", StringComparison.Ordinal) &&
            !await db.Settings.AnyAsync(x => x.OwnerId == user.Id && x.Kind == "label" && x.Key == query.Folder, ct))
            return NotFound();
        return Json(await (query.Folder is "drafts" or "outbox" ? local : mailbox).ListAsync(user, query, ct));
    }

    [HttpGet("/api/mail/{id}")]
    public async Task<IActionResult> Read(string id, CancellationToken ct)
    {
        var user = await CurrentAsync();
        var item = await (Guid.TryParse(id, out _) ? local : mailbox).ReadAsync(user, id, ct);
        return item is null ? NotFound() : Json(item);
    }

    [HttpGet("/api/mail/{id}/file/{file}")]
    public async Task<IActionResult> Download(string id, string file, CancellationToken ct)
    {
        var item = await (Guid.TryParse(id, out _) ? local : mailbox).DownloadAsync(await CurrentAsync(), id, file, ct);
        return item is null ? NotFound() : File(item.Bytes, "application/octet-stream", item.Name);
    }

    [HttpPost("/api/mail/action")]
    public async Task<IActionResult> Change([FromBody] MailAction action, CancellationToken ct)
    {
        if (action.Ids is not { Length: > 0 and <= 50 })
            return BadRequest();
        var user = await CurrentAsync();
        if (action.Operation is "label" or "unlabel" && !await db.Settings.AnyAsync(x =>
            x.OwnerId == user.Id && x.Kind == "label" && x.Key == action.Target, ct))
            return NotFound();
        return await Perform(() => mailbox.ChangeAsync(user, action, ct));
    }

    [HttpGet("/api/inbox/watch"), EnableRateLimiting("inbox-watch")]
    public async Task<IActionResult> Watch(string? cursor, CancellationToken ct)
    {
        var user = await CurrentAsync();
        if (!options.Demo && (user.MailSecret is null || string.IsNullOrWhiteSpace(options.ImapHost)))
            return Conflict(new { error = "Tài khoản chưa được kết nối máy chủ thư." });
        return Json(new { cursor = await synchronization.WaitForInboxAsync(user, cursor, ct) });
    }

    [HttpGet("/api/folders")]
    public async Task<IActionResult> Folders(CancellationToken ct)
    {
        var user = await CurrentAsync();
        var folders = await mailbox.FoldersAsync(user, ct);
        var labels = await db.Settings.Where(x => x.OwnerId == user.Id && x.Kind == "label")
            .OrderBy(x => x.Value).Select(x => new MailFolder(x.Key, x.Value, "label")).ToListAsync(ct);
        return Json(folders.Concat(labels));
    }

    [HttpPost("/api/folders")]
    public async Task<IActionResult> AddFolder([FromBody] NameInput input, CancellationToken ct)
    {
        var name = input.Name?.Trim();
        if (name is null || name.Length is < 1 or > 80 || name.Any(x => char.IsControl(x) || x is '/' or '\\'))
            return BadRequest(new { error = "Tên thư mục không hợp lệ." });
        var user = await CurrentAsync();
        if (input.Type != "label")
            return await Perform(() => mailbox.AddFolderAsync(user, name, ct));
        if (await db.Settings.AnyAsync(x => x.OwnerId == user.Id && x.Kind == "label" && x.Value == name, ct))
            return Conflict(new { error = "Nhãn đã tồn tại." });
        db.Settings.Add(new MailSetting { OwnerId = user.Id, Kind = "label", Key = "label-" + Guid.NewGuid().ToString("N"), Value = name });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("/api/draft")]
    public async Task<IActionResult> Save([FromBody] DraftInput draft, CancellationToken ct)
    {
        if (draft.Id == Guid.Empty || draft.Subject?.Length > 300 || draft.Html?.Length > 300000 ||
            new[] { draft.To, draft.Cc, draft.Bcc }.Any(x => x?.Length > 4000))
            return BadRequest(new { error = "Bản nháp vượt quá giới hạn." });
        var user = await CurrentAsync();
        var item = await db.Mail.SingleOrDefaultAsync(x => x.Id == draft.Id && x.OwnerId == user.Id, ct);
        if (item is null)
        {
            item = new StoredMail { Id = draft.Id, OwnerId = user.Id, From = user.Email!, SenderName = user.DisplayName,
                Folder = "drafts", MessageId = draft.Id.ToString("N") + "@" + options.Domain };
            db.Mail.Add(item);
        }
        else if (item.Folder != "drafts")
            return Conflict(new { error = "Bản nháp đã được đưa vào hàng đợi." });

        item.To = draft.To?.Trim() ?? "";
        item.Cc = draft.Cc?.Trim() ?? "";
        item.Bcc = draft.Bcc?.Trim() ?? "";
        item.Subject = draft.Subject?.Trim() ?? "";
        item.Html = content.Clean(draft.Html);
        item.ReplyToId = SafeId(draft.ReplyToId);
        item.References = string.Join(' ', (draft.References ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(30).Select(SafeId).OfType<string>());
        item.Date = DateTimeOffset.UtcNow;
        item.Revision = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Conflict(new { error = "Bản nháp vừa thay đổi. Vui lòng thử lại." }); }
        return Json(new { item.Id });
    }

    private static string? SafeId(string? value) =>
        value is { Length: > 2 and <= 254 } && value.Contains('@') &&
        value.All(x => x > 32 && x < 127 && x is not ('<' or '>' or '(' or ')')) ? value : null;

    [HttpPost("/api/draft/{id:guid}/file"), RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<IActionResult> Upload(Guid id, IFormFile file, CancellationToken ct)
    {
        var owner = users.GetUserId(User);
        var draft = await db.Mail.Include(x => x.Files)
            .SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == owner && x.Folder == "drafts", ct);
        if (draft is null)
            return NotFound();
        try
        {
            if (file is null || draft.Files.Count >= 10 || draft.Files.Sum(x => (long)x.Bytes.Length) + file.Length > AttachmentService.Limit)
                return BadRequest(new { error = "Tổng tệp đính kèm tối đa 10 MB và 10 tệp." });
            var attachment = await attachments.ReadAsync(file, ct);
            attachment.StoredMailId = draft.Id;
            db.Files.Add(attachment);
            draft.Revision = Guid.NewGuid();
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateConcurrencyException) { return Conflict(new { error = "Bản nháp vừa thay đổi. Vui lòng tải lại tệp." }); }
            return Json(new FileInfoDto(attachment.Id.ToString(), attachment.Name, attachment.Bytes.Length));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("/api/draft/{id:guid}/file/{file:guid}")]
    public async Task<IActionResult> RemoveFile(Guid id, Guid file, CancellationToken ct)
    {
        var owner = users.GetUserId(User);
        var draft = await db.Mail.Include(x => x.Files).SingleOrDefaultAsync(
            x => x.Id == id && x.OwnerId == owner && x.Folder == "drafts", ct);
        var item = draft?.Files.SingleOrDefault(x => x.Id == file);
        if (draft is null || item is null)
            return NotFound();
        draft.Revision = Guid.NewGuid();
        db.Files.Remove(item);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { error = "Bản nháp vừa thay đổi." }); }
        return NoContent();
    }

    [HttpDelete("/api/draft/{id:guid}")]
    public async Task<IActionResult> RemoveDraft(Guid id, CancellationToken ct)
    {
        var owner = users.GetUserId(User);
        var draft = await db.Mail.Include(x => x.Files).SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == owner && x.Folder == "drafts", ct);
        if (draft is null)
            return NotFound();
        db.Mail.Remove(draft);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("/api/send"), EnableRateLimiting("send")]
    public async Task<IActionResult> Send([FromBody] SendInput input, CancellationToken ct)
    {
        var user = await CurrentAsync();
        var existing = await db.Deliveries.SingleOrDefaultAsync(x => x.DraftId == input.Id && x.OwnerId == user.Id, ct);
        if (existing is not null && existing.Status != "Cancelled")
            return Accepted(new { existing.Id, existing.Status });
        var draft = await db.Mail.SingleOrDefaultAsync(x => x.Id == input.Id && x.OwnerId == user.Id && x.Folder == "drafts", ct);
        if (draft is null)
            return NotFound();
        if (!options.Demo && (user.MailSecret is null || string.IsNullOrWhiteSpace(options.SmtpHost)))
            return BadRequest(new { error = "Tài khoản chưa được kết nối máy chủ thư." });
        var now = DateTimeOffset.UtcNow;
        if (input.Due > now.AddYears(1) || input.Due < now.AddMinutes(-1))
            return BadRequest(new { error = "Thời điểm gửi nằm ngoài khoảng cho phép." });
        try
        {
            if (MailContent.ParseAddresses(draft.To).Count + MailContent.ParseAddresses(draft.Cc).Count
                + MailContent.ParseAddresses(draft.Bcc).Count is not (> 0 and <= 50))
                return BadRequest(new { error = "Cần từ 1 đến 50 người nhận." });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        draft.Folder = "outbox";
        draft.Revision = Guid.NewGuid();
        var job = existing ?? new Delivery { Id = draft.Id, DraftId = draft.Id, OwnerId = user.Id };
        job.Due = input.Due ?? now;
        job.Updated = now;
        job.Status = "Queued";
        if (existing is null)
            db.Deliveries.Add(job);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { error = "Bản nháp thay đổi trong lúc đưa vào hàng đợi." });
        }
        return Accepted(new { job.Id, job.Status });
    }

    [HttpPost("/api/jobs/{id:guid}/cancel")]
    public async Task<IActionResult> CancelJob(Guid id, CancellationToken ct)
    {
        var owner = users.GetUserId(User);
        var job = await db.Deliveries.SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == owner && x.Status == "Queued", ct);
        if (job is null)
            return Conflict(new { error = "Tác vụ đã bắt đầu xử lý hoặc đã được hủy." });
        var draft = await db.Mail.SingleOrDefaultAsync(x => x.Id == job.DraftId && x.OwnerId == owner && x.Folder == "outbox", ct);
        if (draft is null)
            return NotFound();
        job.Status = "Cancelled";
        job.Updated = DateTimeOffset.UtcNow;
        draft.Folder = "drafts";
        draft.Revision = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { error = "Tác vụ đã bắt đầu xử lý." }); }
        return NoContent();
    }

    [HttpGet("/api/jobs")]
    public async Task<IActionResult> Jobs(CancellationToken ct)
    {
        var owner = users.GetUserId(User);
        return Json(await db.Deliveries.Where(x => x.OwnerId == owner).OrderByDescending(x => x.Updated)
            .Take(100).Select(x => new { x.Id, x.Due, x.Status, x.Note }).ToListAsync(ct));
    }

    [HttpGet("/api/contacts")]
    public async Task<IActionResult> Contacts(string? q, CancellationToken ct)
    {
        var owner = users.GetUserId(User);
        var search = (q ?? "").Trim().ToLowerInvariant();
        var personal = await db.Contacts.Where(x => x.OwnerId == owner &&
            (x.Email.ToLower().Contains(search) || x.Name.ToLower().Contains(search) || x.Group.ToLower().Contains(search)))
            .OrderBy(x => x.Name).Take(60).Select(x => new { x.Id, x.Name, x.Email, x.Group, Branch = "", Department = "" }).ToListAsync(ct);
        var directory = await db.Users.Where(x => !x.Disabled && x.Email != null &&
            (x.Email.ToLower().Contains(search) || x.DisplayName.ToLower().Contains(search) ||
            x.Department.ToLower().Contains(search) || x.Branch.ToLower().Contains(search)))
            .OrderBy(x => x.DisplayName).Take(60).Select(x => new { Id = 0, Name = x.DisplayName, Email = x.Email!,
                Group = "Công ty", x.Branch, x.Department }).ToListAsync(ct);
        return Json(personal.Concat(directory));
    }

    [HttpPost("/api/contacts")]
    public async Task<IActionResult> AddContact([FromBody] ContactInput input, CancellationToken ct)
    {
        if (!MailboxAddress.TryParse(input.Email ?? "", out var email) || email.Address.Length > 254 || !email.Address.Contains('@') ||
            string.IsNullOrWhiteSpace(input.Name) || input.Name.Length > 120 || input.Group?.Length > 100)
            return BadRequest(new { error = "Thông tin liên hệ không hợp lệ." });
        var owner = users.GetUserId(User)!;
        var address = email.Address.ToLowerInvariant();
        if (await db.Contacts.AnyAsync(x => x.OwnerId == owner && x.Email == address, ct))
            return Conflict(new { error = "Địa chỉ đã có trong danh bạ cá nhân." });
        db.Contacts.Add(new Contact { OwnerId = owner, Name = input.Name.Trim(), Email = address, Group = input.Group?.Trim() ?? "" });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("/api/contacts/{id:int}")]
    public async Task<IActionResult> RemoveContact(int id, CancellationToken ct)
    {
        var owner = users.GetUserId(User);
        var item = await db.Contacts.SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == owner, ct);
        if (item is null)
            return NotFound();
        db.Contacts.Remove(item);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private async Task<IActionResult> Perform(Func<Task> action)
    {
        try
        {
            await action();
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}

public record NameInput(string? Name, string? Type);
public record ContactInput(string? Name, string? Email, string? Group);
