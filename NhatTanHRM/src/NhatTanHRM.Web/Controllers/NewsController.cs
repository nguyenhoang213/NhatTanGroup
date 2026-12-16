using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Controllers;

[Authorize, AutoValidateAntiforgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NewsController(ApplicationDbContext db, PermissionService permissions, IWebHostEnvironment environment,
    AuthorizationEngineV2? authorization = null) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private Task<bool> Manage(CancellationToken ct) => Company("Edit", ct);
    private Task<bool> CanDelete(CancellationToken ct) => (authorization ?? new AuthorizationEngineV2(new EfAuthorizationStoreV2(db))).IsSuperAdminAsync(Actor, ct);
    private async Task<bool> Company(string action, CancellationToken ct) => (await permissions.GetScopeAsync(Actor, "InternalNews." + action, ct))?.Company == true;
    private async Task<IQueryable<NewsArticle>> Visible(CancellationToken ct)
    {
        if (await Manage(ct)) return db.NewsArticles.Where(a => a.Status != NewsArticleStatus.Archived);
        var employee = await db.Users.Where(u => u.Id == Actor && u.isActive && u.Employee != null && u.Employee.isActive)
            .Select(u => u.EmployeeID).SingleOrDefaultAsync(ct);
        return db.NewsArticles.Where(a => employee != null && a.Status == NewsArticleStatus.Published &&
            (a.AllEmployees || a.Recipients.Any(r => r.EmployeeId == employee)));
    }
    [HttpGet]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default)
    {
        page = Math.Clamp(page, 1, 10000);
        ViewBag.CanManage = await Manage(ct); ViewBag.CanDelete = await CanDelete(ct); ViewBag.Page = page;
        var rows = await (await Visible(ct)).AsNoTracking().Include(a => a.Attachments)
            .OrderByDescending(a => a.PublishedAt ?? a.CreatedAt).ThenByDescending(a => a.Id)
            .Skip((page - 1) * 12).Take(13).ToListAsync(ct);
        ViewBag.HasNext = rows.Count > 12;
        return View(rows.Take(12).ToArray());
    }
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var row = await (await Visible(ct)).AsNoTracking().Include(a => a.Attachments).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (row == null) return NotFound();
        var manage = await Manage(ct);
        ViewBag.CanManage = manage; ViewBag.CanPublish = manage && await Company("Publish", ct);
        ViewBag.CanDelete = await CanDelete(ct);
        return View(row);
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int? id, CancellationToken ct)
    {
        if (!await Manage(ct)) return Forbid();
        var row = id == null ? null : await db.NewsArticles.AsNoTracking().Include(a => a.Recipients).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (id != null && row == null) return NotFound();
        if (row != null && row.Status != NewsArticleStatus.Draft) return BadRequest("Chỉ chỉnh sửa bản tin nháp.");
        await People(ct);
        return View(row == null ? new NewsArticleForm() : new NewsArticleForm { Id = row.Id, RowVersion = Convert.ToBase64String(row.RowVersion),
            Title = row.Title, Summary = row.Summary, Body = row.Body, AllEmployees = row.AllEmployees, EmployeeIds = row.Recipients.Select(r => r.EmployeeId).ToArray() });
    }
    private async Task People(CancellationToken ct) => ViewBag.People = await db.Employees.AsNoTracking().Where(e => e.isActive)
        .OrderBy(e => e.EmployeeCode).Select(e => new { Id = e.EmployeeID, Name = e.EmployeeCode + " · " + e.LastName + " " + e.FirstName }).ToListAsync(ct);

    private static readonly IReadOnlyDictionary<string, string> FileTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf", [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", [".txt"] = "text/plain",
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg"
    };
    [HttpPost, RequestSizeLimit(55_000_000)]
    public async Task<IActionResult> Edit(NewsArticleForm form, CancellationToken ct)
    {
        if (!await Manage(ct)) return Forbid();
        form.EmployeeIds ??= []; form.Files ??= [];
        if (string.IsNullOrWhiteSpace(form.Body) && form.Files.Count == 0 &&
            (form.Id == 0 || !await db.NewsAttachments.AnyAsync(f => f.ArticleId == form.Id, ct)))
            ModelState.AddModelError(nameof(form.Body), "Nhập nội dung hoặc đính kèm ít nhất một tệp cho bản tin.");
        var ids = form.AllEmployees ? [] : form.EmployeeIds.Distinct().ToArray();
        if (!form.AllEmployees && ids.Length == 0) ModelState.AddModelError(nameof(form.EmployeeIds), "Chọn nhân viên nhận bản tin.");
        if (ids.Length > 10000 || await db.Employees.CountAsync(e => e.isActive && ids.Contains(e.EmployeeID), ct) != ids.Length)
            ModelState.AddModelError(nameof(form.EmployeeIds), "Có người nhận không còn hoạt động.");
        if (form.Files.Count > 10 || form.Files.Sum(f => f.Length) > 50_000_000 || form.Files.Any(f => f.Length <= 0 || f.Length > 10_000_000 ||
                !FileTypes.ContainsKey(Path.GetExtension(f.FileName)) || Path.GetFileName(f.FileName).Length > 255))
            ModelState.AddModelError(nameof(form.Files), "Tối đa 10 tệp, mỗi tệp 10 MB, tổng 50 MB. Hỗ trợ PDF, DOCX, XLSX, TXT, PNG, JPG.");
        if (!ModelState.IsValid) { await People(ct); return View(form); }
        var written = new List<string>();
        var committing = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var row = form.Id == 0 ? new NewsArticle { CreatedBy = Actor, CreatedAt = DateTimeOffset.UtcNow } :
                await db.NewsArticles.Include(a => a.Recipients).Include(a => a.Attachments).SingleOrDefaultAsync(a => a.Id == form.Id, ct);
            if (row == null) return NotFound();
            if (row.Status != NewsArticleStatus.Draft || row.Id != 0 && Convert.ToBase64String(row.RowVersion) != form.RowVersion)
                return Conflict("Bản tin vừa thay đổi hoặc đã công khai. Hãy tải lại.");
            if (row.Attachments.Count + form.Files.Count > 10 || row.Attachments.Sum(f => f.Length) + form.Files.Sum(f => f.Length) > 50_000_000)
            { ModelState.AddModelError(nameof(form.Files), "Mỗi bản tin có tối đa 10 tệp, tổng dung lượng 50 MB."); await People(ct); return View(form); }
            if (row.Id == 0) db.NewsArticles.Add(row);
            row.Title = form.Title.Trim(); row.Summary = form.Summary?.Trim(); row.Body = form.Body?.Trim() ?? ""; row.AllEmployees = form.AllEmployees; row.UpdatedAt = DateTimeOffset.UtcNow;
            foreach (var recipient in row.Recipients.Where(r => !ids.Contains(r.EmployeeId)).ToArray()) { row.Recipients.Remove(recipient); db.NewsRecipients.Remove(recipient); }
            foreach (var id in ids.Where(id => row.Recipients.All(r => r.EmployeeId != id))) row.Recipients.Add(new NewsRecipient { EmployeeId = id });
            var folder = Path.Combine(environment.ContentRootPath, "PrivateUploads", "News");
            if (form.Files.Count > 0) Directory.CreateDirectory(folder);
            foreach (var file in form.Files)
            {
                var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
                var name = Guid.NewGuid().ToString("N") + extension;
                var path = Path.Combine(folder, name); written.Add(path);
                await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) await file.CopyToAsync(output, ct);
                row.Attachments.Add(new() { FileName = Path.GetFileName(file.FileName), StorageName = name, ContentType = FileTypes[extension], Length = file.Length });
            }
            await db.SaveChangesAsync(ct);
            Audit(row, "SaveDraft"); await db.SaveChangesAsync(ct);
            committing = true;
            await tx.CommitAsync(ct);
            TempData["Success"] = "Đã lưu bản tin nháp. Nhấn công khai để gửi thông báo.";
            return RedirectToAction(nameof(Details), new { id = row.Id });
        }
        catch
        {
            // A failed commit acknowledgement can still mean SQL committed. Keep those files for reconciliation.
            if (!committing) foreach (var path in written) if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            throw;
        }
    }
    private void Audit(NewsArticle row, string action) => db.AuditLogs.Add(new AuditLog { EntityName = nameof(NewsArticle), EntityID = row.Id.ToString(), Action = action,
        UserID = Actor, UserName = User.Identity?.Name, CreatedAt = DateTime.UtcNow,
        NewValues = System.Text.Json.JsonSerializer.Serialize(new { row.Title, row.Status, row.AllEmployees, Recipients = row.Recipients.Select(r => r.EmployeeId) }) });
    [HttpPost]
    public async Task<IActionResult> Publish(int id, string rowVersion, CancellationToken ct)
    {
        if (!await Company("Publish", ct) || !await Manage(ct)) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var row = await db.NewsArticles.Include(a => a.Recipients).SingleOrDefaultAsync(a => a.Id == id, ct);
        if (row == null) return NotFound();
        if (row.Status != NewsArticleStatus.Draft || Convert.ToBase64String(row.RowVersion) != rowVersion) return Conflict("Bản tin đã thay đổi hoặc đã công khai. Hãy tải lại.");
        if (string.IsNullOrWhiteSpace(row.Body) && !await db.NewsAttachments.AnyAsync(f => f.ArticleId == row.Id, ct))
            return BadRequest("Bản tin cần có nội dung hoặc ít nhất một tệp đính kèm.");
        var ids = row.Recipients.Select(r => r.EmployeeId).ToArray();
        if (!row.AllEmployees && !await db.Employees.AnyAsync(e => e.isActive && ids.Contains(e.EmployeeID), ct))
            return BadRequest("Không có người nhận đang hoạt động.");
        var users = await db.Users.Where(u => u.isActive && u.Employee != null && u.Employee.isActive &&
            (row.AllEmployees || ids.Contains(u.Employee.EmployeeID))).Select(u => u.Id).ToArrayAsync(ct);
        row.Status = NewsArticleStatus.Published; row.PublishedAt = row.UpdatedAt = DateTimeOffset.UtcNow;
        var noticeTitle = row.Title;
        if (noticeTitle.Length > 180)
        {
            var length = char.IsHighSurrogate(noticeTitle[178]) ? 178 : 179;
            noticeTitle = noticeTitle[..length] + "…";
        }
        foreach (var user in users) db.Notifications.Add(new() { UserId = user, Category = NotificationCategory.News, Target = NotificationTarget.News,
            ReferenceId = row.Id, EventKey = "news:" + row.Id, Title = noticeTitle, Message = row.Summary ?? "Có bản tin nội bộ mới. Nhấn để đọc chi tiết.", SentAtUtc = DateTime.UtcNow, PushEligible = true });
        Audit(row, "Publish"); await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        TempData["Success"] = "Đã công khai bản tin và gửi thông báo.";
        return RedirectToAction(nameof(Details), new { id });
    }
    [HttpPost]
    public async Task<IActionResult> Delete(int id, string? rowVersion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await CanDelete(ct)) return Forbid();
        var row = await db.NewsArticles.SingleOrDefaultAsync(a => a.Id == id, ct);
        if (row is null) return NotFound();
        if (row.Status != NewsArticleStatus.Archived)
        {
            if (rowVersion is null || Convert.ToBase64String(row.RowVersion) != rowVersion)
                return Conflict("Bản tin vừa thay đổi. Hãy tải lại trước khi xóa.");
            var before = System.Text.Json.JsonSerializer.Serialize(new { row.Title, row.Status, row.AllEmployees });
            row.Status = NewsArticleStatus.Archived;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            db.AuditLogs.Add(new AuditLog { EntityName = nameof(NewsArticle), EntityID = row.Id.ToString(), Action = "Delete",
                UserID = Actor, UserName = User.Identity?.Name, CreatedAt = DateTime.UtcNow, OldValues = before,
                NewValues = System.Text.Json.JsonSerializer.Serialize(new { row.Title, row.Status, row.AllEmployees }) });
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        TempData["Success"] = "Đã xóa bản tin khỏi danh sách hiển thị.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Attachment(long id, CancellationToken ct)
    {
        var visible = await Visible(ct);
        var file = await db.NewsAttachments.AsNoTracking().Where(f => f.Id == id && visible.Any(a => a.Id == f.ArticleId)).SingleOrDefaultAsync(ct);
        if (file == null || Path.GetFileName(file.StorageName) != file.StorageName) return NotFound();
        var path = Path.Combine(environment.ContentRootPath, "PrivateUploads", "News", file.StorageName);
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        if (file.ContentType is "image/jpeg" or "image/png") return PhysicalFile(path, file.ContentType);
        return PhysicalFile(path, file.ContentType, file.FileName);
    }
}
