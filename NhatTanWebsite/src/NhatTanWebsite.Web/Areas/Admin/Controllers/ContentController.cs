using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;
using NhatTanWebsite.Services;
namespace NhatTanWebsite.Areas.Admin.Controllers;

[Area("Admin"), Authorize, Route("admin/content")]
public sealed class ContentController(WebsiteDbContext db, ContentService content, IAuthorizationService authorization) : Controller
{
    private async Task<bool> Can(string module, string op) => Catalog.Modules.ContainsKey(module) && (await authorization.AuthorizeAsync(User, $"{module}.{op}")).Succeeded;
    private string Actor => User.Identity?.Name ?? "";
    [HttpGet("")]
    public async Task<IActionResult> Index(string module="pages", string language="vi", string q="", string status="", int page=1)
    {
        if (!await Can(module,"view")) return Forbid();
        var query=db.Contents.AsNoTracking().Where(x => x.Module==module && x.Language==language);
        if (!string.IsNullOrWhiteSpace(q)) query=query.Where(x => x.Slug.Contains(q) || x.DraftJson.Contains(q));
        if (status=="draft") query=query.Where(x => x.PublishedJson==null && x.ScheduledJson==null);
        if (status=="published") query=query.Where(x => x.PublishedJson!=null);
        if (status=="scheduled") query=query.Where(x => x.ScheduledJson!=null);
        ViewBag.Module=module; ViewBag.Language=language; ViewBag.Q=q; ViewBag.Status=status; ViewBag.Page=Math.Max(1,page);
        ViewBag.TotalPages=(int)Math.Ceiling(await query.CountAsync()/20d);
        return View(await query.OrderByDescending(x => x.UpdatedAt).Skip((Math.Max(1,page)-1)*20).Take(20).ToListAsync());
    }
    [HttpGet("edit/{id:guid?}")]
    public async Task<IActionResult> Edit(Guid? id, string module="pages", string language="vi", Guid? translationKey=null)
    {
        if(!id.HasValue&&translationKey.HasValue)
        {
            var translated=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.TranslationKey==translationKey&&x.Language==language);
            if(translated!=null)return RedirectToAction(nameof(Edit),new{id=translated.Id});
        }
        var item=id.HasValue ? await db.Contents.FindAsync(id) : null;
        if (id.HasValue && item==null) return NotFound();
        module=item?.Module ?? module;
        if (!await Can(module,item==null?"create":"edit") || !Catalog.Language(item?.Language ?? language)) return Forbid();
        var doc=item==null ? new ContentDocument() : ContentDocument.Parse(item.DraftJson);
        var model=new EditContentModel { Id=item?.Id ?? Guid.Empty, Module=module, Language=item?.Language ?? language, TranslationKey=item?.TranslationKey ?? translationKey ?? Guid.NewGuid(), Slug=item?.DraftSlug is {Length:>0}?item.DraftSlug:item?.Slug ?? "", Version=item?.Version ?? 0, Document=doc, SectionsJson=JsonSerializer.Serialize(doc.Sections), LinksJson=JsonSerializer.Serialize(doc.Links), GalleryIds=string.Join(',',doc.Gallery) };
        await Fill(model); return View(model);
    }
    private async Task Fill(EditContentModel model)
    {
        model.Media=await db.Media.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(300).ToListAsync();
        model.Revisions=await db.Revisions.AsNoTracking().Where(x => x.ContentItemId==model.Id).OrderByDescending(x => x.Id).Take(30).ToListAsync();
        model.RelatedContents=await db.Contents.AsNoTracking().Where(x=>x.Language==model.Language&&(x.Module=="sectors"||x.Module=="brands")).ToListAsync();
        model.HasTranslation=await db.Contents.AsNoTracking().AnyAsync(x=>x.TranslationKey==model.TranslationKey&&x.Language!=model.Language);
    }
    [HttpPost("edit/{id:guid?}")]
    [RequestSizeLimit(2*1024*1024)]
    public async Task<IActionResult> Edit(EditContentModel model)
    {
        var item=model.Id==Guid.Empty ? null : await db.Contents.FindAsync(model.Id);
        if (model.Id!=Guid.Empty && item==null) return NotFound();
        var module=item?.Module ?? model.Module;
        if (!await Can(module,item==null?"create":"edit")) return Forbid();
        model.Module=module;
        if(item!=null){model.Language=item.Language;model.TranslationKey=item.TranslationKey;}
        if(item!=null)
        {
            // Metadata forms must never erase an existing visual design or global style settings.
            var existingDocument=ContentDocument.Parse(item.DraftJson);
            model.Document.VisualPage=existingDocument.VisualPage;
            model.Document.GlobalDesign=existingDocument.GlobalDesign;
        }
        try
        {
            if (!Catalog.Language(model.Language)) throw new ArgumentException("Ngôn ngữ không hợp lệ.");
            if(await db.Contents.AnyAsync(x=>x.TranslationKey==model.TranslationKey&&x.Module!=module))throw new ArgumentException("Nhóm bản dịch không khớp module.");
            var slug=ContentService.Slug(string.IsNullOrWhiteSpace(model.Slug)?model.Document.Title:model.Slug);
            if (slug.Length is 0 or >180) throw new ArgumentException("Slug bắt buộc, tối đa 180 ký tự.");
            if(module=="home"&&slug!="home")throw new ArgumentException("Trang chủ dùng slug home cho mỗi ngôn ngữ.");
            if(module=="settings"&&slug!="group")throw new ArgumentException("Cài đặt website dùng slug group cho mỗi ngôn ngữ.");
            if(module=="menus"&&slug is not ("header" or "footer" or "footer-social"))throw new ArgumentException("Menu dùng slug header, footer hoặc footer-social.");
            if (await db.Contents.AnyAsync(x => x.Id!=model.Id && x.Module==module && x.Language==model.Language && (x.Slug==slug || x.DraftSlug==slug || x.ScheduledSlug==slug))) throw new ArgumentException("Slug đã được sử dụng.");
            if (item==null && await db.Contents.AnyAsync(x => x.TranslationKey==model.TranslationKey && x.Language==model.Language)) throw new ArgumentException("Bản dịch ngôn ngữ này đã tồn tại.");
            model.Document.Sections=JsonSerializer.Deserialize<List<Section>>(model.SectionsJson) ?? [];
            model.Document.Links=JsonSerializer.Deserialize<List<NavigationItem>>(model.LinksJson) ?? [];
            model.Document.Gallery=model.GalleryIds.Split(',',StringSplitOptions.RemoveEmptyEntries).Select(Guid.Parse).ToList();
            // Validate nested JSON before reading section properties or checking media references.
            model.Document=ContentService.Clean(model.Document);
            var closing=Request.Form["Document.ClosingAt"].ToString();
            if(closing.Length>0)
            {
                if(!DateTimeOffset.TryParse(closing,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out var closingAt))throw new ArgumentException("Hạn nhận hồ sơ không hợp lệ.");
                model.Document.ClosingAt=closingAt;
            }
            var ids=model.Document.Gallery.Concat(model.Document.ImageId.HasValue?[model.Document.ImageId.Value]:[])
                .Concat(model.Document.Sections.SelectMany(x=>x.Images.Concat(x.ImageId.HasValue?[x.ImageId.Value]:[]))).Distinct().ToList();
            if(await db.Media.CountAsync(x=>ids.Contains(x.Id))!=ids.Count)throw new ArgumentException("Có hình ảnh không còn tồn tại trong thư viện.");
            if(model.Document.SectorId.HasValue&&!await db.Contents.AnyAsync(x=>x.Id==model.Document.SectorId&&x.Module=="sectors"&&x.Language==model.Language))throw new ArgumentException("Lĩnh vực không hợp lệ cho ngôn ngữ này.");
            if(model.Document.BrandId.HasValue&&!await db.Contents.AnyAsync(x=>x.Id==model.Document.BrandId&&x.Module=="brands"&&x.Language==model.Language))throw new ArgumentException("Thương hiệu không hợp lệ cho ngôn ngữ này.");
            if (!ModelState.IsValid) { await Fill(model); return View(model); }
            if (item==null) { item=new() { Module=module, Language=model.Language, TranslationKey=model.TranslationKey,Slug=slug }; db.Contents.Add(item); }
            item.DraftSlug=slug;
            await content.Save(item,model.Document,model.Version,Actor);
            TempData["Success"]="Đã lưu bản nháp. Website công khai giữ nguyên đến khi xuất bản.";
            return RedirectToAction(nameof(Edit),new { id=item.Id });
        }
        catch (Exception e) when (e is ArgumentException or JsonException or FormatException or DbUpdateException)
        { ModelState.AddModelError("", e is DbUpdateException ? "Nội dung đã thay đổi hoặc slug bị trùng. Vui lòng tải lại." : e.Message); }
        await Fill(model); return View(model);
    }
    [HttpPost("publish/{id:guid}")]
    public async Task<IActionResult> Publish(Guid id, long version, string? at)
    {
        var item=await db.Contents.FindAsync(id); if (item==null) return NotFound();
        if (!await Can(item.Module,"publish")) return Forbid();
        DateTimeOffset? scheduled=null;
        if(!string.IsNullOrWhiteSpace(at))
        {
            if(!DateTimeOffset.TryParse(at,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out var parsed)||parsed<=DateTimeOffset.UtcNow)
            {TempData["Error"]="Thời điểm hẹn xuất bản phải hợp lệ, theo UTC và trong tương lai.";return RedirectToAction(nameof(Edit),new{id});}
            scheduled=parsed;
        }
        try { await content.Publish(item,version,scheduled,Actor); TempData["Success"]="Đã cập nhật lịch xuất bản."; }
        catch (Exception e) when (e is ArgumentException or DbUpdateException) { TempData["Error"]=e is DbUpdateException?"Không thể xuất bản: nội dung đã thay đổi hoặc slug đã được sử dụng.":e.Message; }
        return RedirectToAction(nameof(Edit),new { id });
    }
    [HttpPost("hide/{id:guid}")]
    public async Task<IActionResult> Hide(Guid id,long version)
    {
        var item=await db.Contents.FindAsync(id); if (item==null) return NotFound();
        if (!await Can(item.Module,"publish")) return Forbid();
        if (item.Version!=version) return Conflict("Nội dung đã thay đổi.");
        item.PublishedJson=null; item.ScheduledJson=null; item.ScheduledSlug=null; item.PublishAt=null; item.Version++;
        content.Log(Actor,"Ẩn nội dung",id.ToString()); await db.SaveChangesAsync();
        return RedirectToAction(nameof(Edit),new { id });
    }
    [HttpPost("restore/{id:guid}/{revision:long}")]
    public async Task<IActionResult> Restore(Guid id,long revision,long version)
    {
        var item=await db.Contents.FindAsync(id); if (item==null) return NotFound();
        if (!await Can(item.Module,"edit")) return Forbid();
        var prior=await db.Revisions.FirstOrDefaultAsync(x => x.Id==revision && x.ContentItemId==id); if (prior==null) return NotFound();
        if(prior.Slug.Length>0)
        {
            if(await db.Contents.AnyAsync(x=>x.Id!=id&&x.Module==item.Module&&x.Language==item.Language&&(x.Slug==prior.Slug||x.DraftSlug==prior.Slug||x.ScheduledSlug==prior.Slug)))
            {TempData["Error"]="Slug của phiên bản cũ đã được nội dung khác sử dụng.";return RedirectToAction(nameof(Edit),new{id});}
            item.DraftSlug=prior.Slug;
        }
        try { await content.Save(item,ContentDocument.Parse(prior.Json),version,Actor); TempData["Success"]="Đã khôi phục vào bản nháp."; }
        catch (DbUpdateConcurrencyException) { return Conflict("Nội dung đã thay đổi."); }
        return RedirectToAction(nameof(Edit),new { id });
    }
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id,long version)
    {
        var item=await db.Contents.FindAsync(id); if (item==null) return NotFound();
        if (!await Can(item.Module,"delete")) return Forbid();
        if (item.Version!=version) return Conflict("Nội dung đã thay đổi.");
        // Preserve version history and URLs; deletion archives the item instead of erasing business history.
        item.PublishedJson=null; item.ScheduledJson=null; item.ScheduledSlug=null; item.PublishAt=null; item.Version++; item.Module="archived";item.Slug=item.Id.ToString();item.DraftSlug=item.Slug;item.TranslationKey=Guid.NewGuid();
        content.Log(Actor,"Lưu trữ nội dung",id.ToString()); await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
