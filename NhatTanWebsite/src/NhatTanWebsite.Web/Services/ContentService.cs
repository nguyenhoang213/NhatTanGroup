using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Ganss.Xss;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Services;

public sealed partial class ContentService(WebsiteDbContext db, PublicContentCache cache)
{
    public static string Slug(string text)
    {
        var chars = text.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray();
        return SlugChars().Replace(new string(chars), "-").Trim('-');
    }
    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex SlugChars();
    public static bool SafeUrl(string value) => string.IsNullOrEmpty(value) ||
        (value.StartsWith('/') && !value.StartsWith("//") && !value.Contains('\\') && !value.Any(char.IsControl)) ||
        (Uri.TryCreate(value, UriKind.Absolute, out var url) && url.Scheme is "https" or "http" && string.IsNullOrEmpty(url.UserInfo));
    public static ContentDocument Clean(ContentDocument doc)
    {
        if (doc.VisualPage != null) doc.VisualPage = VisualPageSecurity.Clean(doc.VisualPage);
        if (doc.GlobalDesign != null) doc.GlobalDesign = VisualPageSecurity.CleanGlobal(doc.GlobalDesign);
        if (string.IsNullOrWhiteSpace(doc.Title) || doc.Title.Length > 180) throw new ArgumentException("Tiêu đề bắt buộc, tối đa 180 ký tự.");
        if(doc.Sections==null||doc.Gallery==null||doc.Links==null)throw new ArgumentException("Danh sách nội dung không hợp lệ.");
        if (doc.Sections.Count > 60 || doc.Gallery.Count > 100) throw new ArgumentException("Tối đa 60 section và 100 ảnh.");
        if(doc.AnalyticsId.Length>0&&!Regex.IsMatch(doc.AnalyticsId,"^G-[A-Z0-9]{4,20}$"))throw new ArgumentException("Mã Google Analytics không hợp lệ.");
        if(doc.SearchConsoleCode.Length>200||doc.SearchConsoleCode.Any(c=>!char.IsLetterOrDigit(c)&&c is not '-' and not '_'))throw new ArgumentException("Mã Search Console không hợp lệ.");
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Clear();
        foreach (var tag in new[] { "p", "br", "strong", "em", "ul", "ol", "li", "h2", "h3", "h4", "blockquote", "a" }) sanitizer.AllowedTags.Add(tag);
        sanitizer.AllowedAttributes.Clear(); sanitizer.AllowedAttributes.Add("href");
        sanitizer.AllowedSchemes.Clear(); sanitizer.AllowedSchemes.Add("https"); sanitizer.AllowedSchemes.Add("http");
        doc.Body = sanitizer.Sanitize(doc.Body);
        foreach (var url in new[] { doc.Website, doc.BookingUrl }) if (!SafeUrl(url)) throw new ArgumentException("Liên kết không hợp lệ.");
        foreach (var s in doc.Sections)
        {
            if(s==null||s.Id==Guid.Empty||s.Type==null||s.Images==null||s.Entries==null)throw new ArgumentException("Section không hợp lệ.");
            if (!Catalog.SectionTypes.ContainsKey(s.Type) || !new[] { "cream", "white", "dark", "red" }.Contains(s.Background) ||
                !new[] { "left", "center", "right" }.Contains(s.Align) || !new[] { "compact", "normal", "large" }.Contains(s.Spacing) ||
                !new[] { "standard", "reverse", "wide" }.Contains(s.Layout)) throw new ArgumentException("Cấu hình section không hợp lệ.");
            if (!SafeUrl(s.ButtonUrl) || !SafeUrl(s.VideoUrl)) throw new ArgumentException("Liên kết section không hợp lệ.");
            s.Body = sanitizer.Sanitize(s.Body);
            if(s.Images.Count>100||s.Entries.Count>100)throw new ArgumentException("Mỗi section tối đa 100 ảnh / mục.");
            if(s.Entries.Any(x=>x==null))throw new ArgumentException("Mục nội dung section không hợp lệ.");
        }
        if(doc.Sections.Select(x=>x.Id).Distinct().Count()!=doc.Sections.Count)throw new ArgumentException("ID section bị trùng.");
        void CleanLinks(List<NavigationItem> links, int depth)
        {
            if (depth > 3 || links.Count > 30) throw new ArgumentException("Menu tối đa 3 cấp và 30 mục mỗi cấp.");
            foreach (var link in links)
            {
                if (link==null || link.Children==null) throw new ArgumentException("Mục menu không hợp lệ.");
                if (!SafeUrl(link.Url)) throw new ArgumentException("Liên kết menu không hợp lệ.");
                CleanLinks(link.Children, depth + 1);
            }
        }
        CleanLinks(doc.Links, 0);
        return doc;
    }
    public async Task Save(ContentItem item, ContentDocument doc, long expectedVersion, string actor)
    {
        if (item.Version != expectedVersion) throw new DbUpdateConcurrencyException("Nội dung đã được sửa ở phiên khác. Vui lòng tải lại.");
        item.DraftJson = Clean(doc).ToJson(); item.Version++; item.UpdatedAt = DateTimeOffset.UtcNow;
        db.Revisions.Add(new() { ContentItemId = item.Id, Json = item.DraftJson, Slug=item.DraftSlug.Length>0?item.DraftSlug:item.Slug, Actor = actor });
        Log(actor, "Lưu bản nháp", item.Id.ToString());
        await db.SaveChangesAsync();
    }
    public async Task Publish(ContentItem item, long version, DateTimeOffset? at, string actor)
    {
        if (item.Version != version) throw new DbUpdateConcurrencyException("Nội dung đã thay đổi. Vui lòng tải lại.");
        Clean(ContentDocument.Parse(item.DraftJson));
        if(ContentDocument.Parse(item.DraftJson).VisualPage is {} visual && string.IsNullOrWhiteSpace(visual.Html))
            throw new ArgumentException("Thiết kế chưa có thành phần. Hãy thêm nội dung trước khi xuất bản.");
        if(ContentDocument.Parse(item.DraftJson).VisualPage is {} designed)MapEmbed.Validate(designed.Html);
        // Preserve the active version even when it differs from every saved draft revision.
        var activeJson = Catalog.PublicJson(item, DateTimeOffset.UtcNow);
        var activeSlug = item.ScheduledJson != null && item.PublishAt <= DateTimeOffset.UtcNow ? item.ScheduledSlug ?? item.Slug : item.Slug;
        if (activeJson != null && !await db.Revisions.AnyAsync(x => x.ContentItemId == item.Id && x.Json == activeJson && x.Slug == activeSlug))
            db.Revisions.Add(new() { ContentItemId = item.Id, Json = activeJson, Slug = activeSlug, Actor = actor });
        if(!await db.Revisions.AnyAsync(x=>x.ContentItemId==item.Id&&x.Json==item.DraftJson))
            db.Revisions.Add(new(){ContentItemId=item.Id,Json=item.DraftJson,Slug=item.DraftSlug.Length>0?item.DraftSlug:item.Slug,Actor=actor});
        if(item.ScheduledJson!=null&&item.PublishAt<=DateTimeOffset.UtcNow)
        {item.PublishedJson=item.ScheduledJson;item.Slug=item.ScheduledSlug??item.Slug;item.PublishedAt=item.PublishAt;}
        if (at > DateTimeOffset.UtcNow) { item.ScheduledJson = item.DraftJson; item.ScheduledSlug=item.DraftSlug.Length>0?item.DraftSlug:item.Slug; item.PublishAt = at; }
        else { item.PublishedJson = item.DraftJson; item.Slug=item.DraftSlug.Length>0?item.DraftSlug:item.Slug; item.ScheduledJson = null; item.ScheduledSlug=null; item.PublishAt = null; item.PublishedAt=DateTimeOffset.UtcNow; }
        item.Version++; item.UpdatedAt = DateTimeOffset.UtcNow;
        Log(actor, at > DateTimeOffset.UtcNow ? "Hẹn xuất bản" : "Xuất bản", item.Id.ToString());
        await db.SaveChangesAsync();
    }
    public void Log(string actor, string action, string target) => db.Activity.Add(new() { Actor = actor, Action = action, Target = target });
    public async Task<List<PublicContent>> Public(string module, string language)
    {
        if(cache.TryGet(module,language,out var cached)) return cached;
        var generation=cache.Generation;
        var now = DateTimeOffset.UtcNow;
        var rows = await db.Contents.AsNoTracking().Where(x => x.Module == module && x.Language == language &&
            (x.PublishedJson != null || (x.ScheduledJson != null && x.PublishAt <= now))).OrderByDescending(x => x.UpdatedAt).ToListAsync();
        foreach(var item in rows)
        {
            if(item.PublishAt<=now && item.ScheduledJson!=null){item.Slug=item.ScheduledSlug??item.Slug;item.UpdatedAt=item.PublishAt!.Value;}
            else item.UpdatedAt=item.PublishedAt??item.UpdatedAt;
        }
        var result=rows.Select(x => new PublicContent(x, ContentDocument.Parse(Catalog.PublicJson(x, now)!))).ToList();
        var next=await db.Contents.Where(x=>x.Module==module&&x.Language==language&&x.ScheduledJson!=null&&x.PublishAt>now).Select(x=>x.PublishAt).OrderBy(x=>x).FirstOrDefaultAsync();
        result=result.OrderByDescending(x=>x.Item.UpdatedAt).ToList();cache.Set(module,language,result,next,generation);return result;
    }
}
public sealed record PublicContent(ContentItem Item, ContentDocument Document);
