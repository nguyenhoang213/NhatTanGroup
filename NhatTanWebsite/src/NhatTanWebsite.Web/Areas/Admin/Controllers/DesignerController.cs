using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Areas.Admin.Controllers;

[Area("Admin"), Authorize, Route("admin/designer")]
public sealed class DesignerController(WebsiteDbContext db, ContentService contents, PageModelService models,
    RazorViewRenderer views, VisualPageRenderer renderer, MediaService media, IAuthorizationService authorization) : Controller
{
    private string Actor => User.Identity?.Name ?? "";
    private Task<bool> Allowed(string module, string operation) => CheckPermission(module + "." + operation);
    private async Task<bool> CanPublish(ContentItem item)=>item.Module!="templates"&&await Allowed(item.Module,"publish");
    private async Task<bool> CheckPermission(string policy) => (await authorization.AuthorizeAsync(User, policy)).Succeeded;
    private static bool Supported(ContentItem item) => VisualPageRenderer.Modules.Contains(item.Module) && (item.Module != "menus" || item.Slug is "header" or "footer") && (item.Module!="layouts"||SystemPageLayouts.Supports(item.Slug));
    private Task<PublicPageModel> ModelFor(ContentItem item)=>item.Module=="layouts"?models.System(item.Language,item.Slug):models.Build(item.Language,item.Module=="menus"?"home":item.Module);
    private static string Hash(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    private void Private() { Response.Headers.CacheControl = "no-store"; Response.Headers["X-Robots-Tag"] = "noindex, nofollow"; }

    [HttpGet("capabilities")]
    public IActionResult Capabilities(){Private();return Json(new{isolatedStudio=true,modules=VisualPageRenderer.Modules,systemPages=SystemPageLayouts.Pages.Keys});}

    [HttpGet("new")]
    public async Task<IActionResult> New(string module = "pages", string language = "vi", Guid? translationKey = null,string? slug=null)
    {
        if (!VisualPageRenderer.Modules.Contains(module) || !Catalog.Language(language) || !await Allowed(module, "create")) return Forbid();
        if(module=="home")
        {
            var home=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Module=="home"&&x.Language==language);
            if(home!=null)return await Allowed(module,"edit")?RedirectToAction(nameof(Index),new{id=home.Id}):Forbid();
        }
        if(translationKey.HasValue)
        {
            var pair=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.TranslationKey==translationKey&&x.Language==language);
            if(pair!=null)return RedirectToAction(nameof(Index),new{id=pair.Id});
            if(await db.Contents.AnyAsync(x=>x.TranslationKey==translationKey&&x.Module!=module))return BadRequest();
            if((module is "layouts" or "menus")&&slug==null)slug=await db.Contents.Where(x=>x.TranslationKey==translationKey).Select(x=>x.Slug).FirstOrDefaultAsync();
        }
        if(module=="layouts"&&slug!=null){if(!SystemPageLayouts.Supports(slug))return BadRequest();var existing=await db.Contents.FirstOrDefaultAsync(x=>x.Module==module&&x.Language==language&&x.Slug==slug);if(existing!=null)return RedirectToAction(nameof(Index),new{id=existing.Id});}
        if(slug!=null){ViewBag.SlugInput=slug;if(module=="layouts")ViewBag.TitleInput=SystemPageLayouts.Title(slug,language);}
        ViewBag.Module = module; ViewBag.Language = language; ViewBag.TranslationKey=translationKey;
        return View("New");
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create(string module, string language, string title, string slug, Guid? translationKey = null)
    {
        if (!VisualPageRenderer.Modules.Contains(module) || !Catalog.Language(language) || !await Allowed(module, "create")) return Forbid();
        IActionResult Invalid(string message,int status=400)
        {
            ModelState.AddModelError("",message);Response.StatusCode=status;
            ViewBag.Module=module;ViewBag.Language=language;ViewBag.TranslationKey=translationKey;ViewBag.TitleInput=title;ViewBag.SlugInput=slug;
            return View("New");
        }
        try
        {
            slug = ContentService.Slug(slug ?? title ?? "");
            ValidateSlug(module, slug);
            if (await SlugUsed(Guid.Empty, module, language, slug)) return Invalid("Đường dẫn đã tồn tại. Hãy chọn đường dẫn khác hoặc mở trang đã có trong danh sách.",409);
            if(translationKey.HasValue&&await db.Contents.AnyAsync(x=>x.TranslationKey==translationKey&&(x.Module!=module||x.Language==language)))return Invalid("Bản dịch đã tồn tại hoặc nhóm ngôn ngữ không khớp.",409);
            var item = new ContentItem { Module = module, Language = language, Slug = slug, DraftSlug = slug, TranslationKey=translationKey??Guid.NewGuid() };
            db.Contents.Add(item);
            await contents.Save(item, new() { Title = title ?? "", VisualPage = module is "layouts" or "menus" or "jobs"?null:new() }, 0, Actor);
            return RedirectToAction(nameof(Index), new { id = item.Id });
        }
        catch (Exception e) when (e is ArgumentException or DbUpdateException)
        { return Invalid(e is DbUpdateException ? "Tên hoặc đường dẫn đã tồn tại." : e.Message); }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Index(Guid id)
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!Supported(item) || !await Allowed(item.Module, "edit")) return Forbid();
        Private();
        return View("Index", new DesignerViewModel(item, ContentDocument.Parse(item.DraftJson).Title, await CanPublish(item)));
    }

    [HttpGet("{id:guid}/data")]
    public async Task<IActionResult> Data(Guid id)
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!Supported(item) || !await Allowed(item.Module, "edit")) return Forbid();
        Private();
        var doc = ContentDocument.Parse(item.DraftJson);
        var model = await ModelFor(item);
        if(item.Module=="layouts")model.LayoutContent=new(item,doc);else model.Content=new(item,doc);
        model.DesignerCanvas = true; model.Preview = true;model.IsolatedDesign=true;
        if(item.Module!="layouts")await models.Alternate(model,item);
        var html = doc.VisualPage?.Html;
        if (html == null)
        {
            if (item.Module == "menus")
            {
                if (item.Slug == "header") { model.Menu = doc.Links; html = await views.Render(ControllerContext, "/Views/Shared/_LegacyHeader.cshtml", model); }
                else { model.Footer = doc; html = await views.Render(ControllerContext, "/Views/Shared/_LegacyFooter.cshtml", model); }
            }
            else html = await views.Render(ControllerContext, item.Module=="layouts"?"/Views/Shared/_LegacySystemLayout.cshtml":"/Views/Shared/_LegacyDesignerContent.cshtml", model);
            var legacy=new HtmlParser().ParseDocument("<html><body>"+html+"</body></html>");
            if(item.Module=="layouts")foreach(var form in legacy.QuerySelectorAll("form.public-form")){var widget=legacy.CreateElement("div");widget.SetAttribute("data-nt-widget","contact");form.Replace(widget);}
            foreach(var iframe in legacy.QuerySelectorAll("iframe"))
            {
                if(!Uri.TryCreate(iframe.GetAttribute("src"),UriKind.Absolute,out var source)||source.Host!="www.google.com"||source.AbsolutePath!="/maps")continue;
                var widget=legacy.CreateElement("div");widget.SetAttribute("data-nt-widget","map");
                widget.SetAttribute("data-nt-map",QueryHelpers.ParseQuery(source.Query).GetValueOrDefault("q").ToString());
                iframe.Replace(widget);
            }
            if(item.Module=="menus")
            {
                foreach(var navigation in legacy.QuerySelectorAll("ul.navigation-list"))
                {
                    if(navigation.ParentElement?.Closest("ul.navigation-list")!=null)continue;
                    var widget=legacy.CreateElement("div");widget.SetAttribute("data-nt-widget","navigation");
                    widget.SetAttribute("data-nt-menu",item.Slug=="header"?"header":navigation.Closest(".social-links")!=null?"footer-social":"footer");
                    navigation.Replace(widget);
                }
                foreach(var languageSwitch in legacy.QuerySelectorAll(".language-switch"))
                {
                    var widget=legacy.CreateElement("div");widget.SetAttribute("data-nt-widget","language");languageSwitch.Replace(widget);
                }
            }
            html=legacy.Body!.InnerHtml;
        }
        var header = "";
        var footer = "";
        return Json(new
        {
            item.Id, item.Module, item.Language, item.Version, item.TranslationKey, Title = doc.Title, Slug = item.DraftSlug.Length > 0 ? item.DraftSlug : item.Slug,
            ProjectJson = doc.VisualPage?.ProjectJson ?? "{}", Html = html, Css = doc.VisualPage?.Css ?? "", Converted = doc.VisualPage == null,
            ShowPageHeading=doc.VisualPage?.ShowPageHeading??false,ShowFeaturedImage=doc.VisualPage?.ShowFeaturedImage??false,
            UseSiteLayout=doc.VisualPage?.UseSiteLayout??true,
            Header = item.Module == "menus" ? "" : header, Footer = item.Module == "menus" ? "" : footer,
            CanPublish = await CanPublish(item), CanUpload = await Allowed("media", "create"),
            CanSaveTemplate = await Allowed("templates", "create"), CanGlobal = await Allowed("settings", "edit"),
            Global = model.Settings.GlobalDesign ?? new GlobalDesignSettings(),
            Categories=model.Collections.ToDictionary(pair=>pair.Key,pair=>pair.Value.Select(x=>x.Document.Category).Where(x=>x.Length is >0 and <=100).Distinct().OrderBy(x=>x).Take(100).ToArray())
        });
    }

    [HttpPost("{id:guid}/save"), RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> Save(Guid id, [FromBody] DesignerSaveModel input)
    {
        if (input?.Page == null || !ModelState.IsValid) return BadRequest(new { error = "Dữ liệu thiết kế không hợp lệ." });
        var item = await db.Contents.FindAsync(id);
        if (item == null) return NotFound();
        if (!Supported(item) || !await Allowed(item.Module, "edit")) return Forbid();
        if (item.Version != input.Version) return Conflict(new { error = "Nội dung đã thay đổi ở phiên khác. Hãy tải lại; bản nháp của bạn chưa được ghi đè." });
        try
        {
            var slug = ContentService.Slug(input.Slug);
            ValidateSlug(item.Module, slug);
            if((item.Module is "menus" or "layouts")&&slug!=item.Slug)throw new ArgumentException("Không thể đổi loại phần thiết kế. Hãy mở đúng phần từ menu quản trị.");
            if (await SlugUsed(id, item.Module, item.Language, slug)) return Conflict(new { error = "Đường dẫn đã được sử dụng." });
            var doc = ContentDocument.Parse(item.DraftJson);
            doc.Title = input.Title;
            doc.VisualPage = VisualPageSecurity.Clean(input.Page);
            var mediaIds = Regex.Matches(doc.VisualPage.Html + doc.VisualPage.Css + doc.VisualPage.ProjectJson, @"/media/([0-9a-fA-F-]{36})")
                .Select(x => Guid.TryParse(x.Groups[1].Value, out var asset) ? asset : Guid.Empty).Distinct().ToList();
            if (mediaIds.Contains(Guid.Empty) || await db.Media.CountAsync(x => mediaIds.Contains(x.Id)) != mediaIds.Count) throw new ArgumentException("Có ảnh không còn tồn tại trong thư viện.");
            item.DraftSlug = slug;
            await contents.Save(item, doc, input.Version, Actor);
            return Json(new { item.Version, SavedAt = DateTimeOffset.UtcNow, Fingerprint = Hash(item.DraftJson), PreviewUrl = $"/admin/designer/preview/{id}?version={item.Version}" });
        }
        catch (DbUpdateException) { return Conflict(new { error = "Nội dung hoặc đường dẫn đã thay đổi. Hãy tải lại trước khi lưu." }); }
        catch (Exception e) when (e is ArgumentException or JsonException) { return BadRequest(new { error = e.Message }); }
    }

    [HttpGet("preview/{id:guid}")]
    public async Task<IActionResult> Preview(Guid id, long? version)
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!Supported(item) || !await Allowed(item.Module, "edit")) return Forbid();
        Private();
        if (version.HasValue && item.Version != version) return Conflict("Bản nháp đã thay đổi. Quay lại trình thiết kế và mở lại xem trước.");
        return View("Preview", new DesignerPreviewModel(item, ContentDocument.Parse(item.DraftJson).Title, item.Version, Hash(item.DraftJson), await CanPublish(item)));
    }

    [HttpGet("render/{id:guid}")]
    public async Task<IActionResult> Render(Guid id, long version, string mode = "draft")
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!Supported(item) || !await Allowed(item.Module, "edit")) return Forbid();
        Private();
        if (mode != "current" && item.Version != version) return Conflict("Bản nháp đã thay đổi. Vui lòng tải lại bản xem trước.");
        var json = mode == "current" ? Catalog.PublicJson(item, DateTimeOffset.UtcNow) : item.DraftJson;
        var model = await ModelFor(item);
        model.Preview = true; model.SandboxPreview = true; model.PreviewCurrent = mode == "current";model.IsolatedDesign=true;
        if (mode != "current") model.DraftVisualIds.Add(item.Id);
        if (item.Module == "menus")
        {
            if (json != null)
            {
                var shared = new PublicContent(item, ContentDocument.Parse(json));
                if (item.Slug == "header") { model.HeaderContent = shared; model.Menu = shared.Document.Links; }
                else { model.FooterContent = shared; model.Footer = shared.Document; }
            }
            model.Content=json!=null?new(item,ContentDocument.Parse(json)):null;
            ViewBag.SharedSlot=item.Slug;
            return View("/Views/Website/SharedDesignPreview.cshtml",model);
        }
        else if(item.Module=="layouts"){
            if(json!=null)model.LayoutContent=new(item,ContentDocument.Parse(json));
            return View(item.Slug=="contact"?"/Views/Website/Contact.cshtml":"/Views/Website/Listing.cshtml",model);
        }
        else if (json != null) model.Content = new(item, ContentDocument.Parse(json));
        await models.Alternate(model,model.Content?.Item);
        if (json == null && item.Module != "menus") return View("/Views/Website/PreviewEmpty.cshtml", model);
        return View(item.Module is "home" or "menus" ? "/Views/Website/Home.cshtml" : "/Views/Website/Detail.cshtml", model);
    }

    [HttpPost("{id:guid}/apply")]
    public async Task<IActionResult> Apply(Guid id, [FromBody] DesignerApplyModel input)
    {
        if (input == null || !ModelState.IsValid) return BadRequest(new { error = "Phiên bản xem trước không hợp lệ." });
        var item = await db.Contents.FindAsync(id);
        if (item == null) return NotFound();
        if (!Supported(item) || !await CanPublish(item)) return Forbid();
        if (item.Version != input.Version || !string.Equals(Hash(item.DraftJson), input.Fingerprint, StringComparison.Ordinal))
            return Conflict(new { error = "Bản nháp đã thay đổi từ lúc xem trước. Hãy tải lại bản xem trước trước khi áp dụng." });
        try
        {
            await contents.Publish(item, input.Version, null, Actor);
            return Json(new { item.Version, PublicUrl = item.Module == "home"||item.Module=="menus" ? $"/{item.Language}" : item.Module=="layouts"?SystemPageLayouts.Url(item.Language,item.Slug):$"/{item.Language}/{item.Module}/{item.Slug}" });
        }
        catch (DbUpdateException) { return Conflict(new { error = "Nội dung đã thay đổi. Hãy tải lại bản xem trước." }); }
        catch (ArgumentException e) { return BadRequest(new { error = e.Message }); }
    }

    [HttpGet("{id:guid}/css")]
    public async Task<IActionResult> DraftCss(Guid id, long version)
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!await Allowed(item.Module, "edit")) return Forbid();
        Private();
        if (version != item.Version) return Conflict();
        var page = ContentDocument.Parse(item.DraftJson).VisualPage;
        return Content(page == null ? "" : VisualPageRenderer.Css(page, id), "text/css");
    }

    [HttpGet("{id:guid}/map")]
    public async Task<IActionResult> Map(Guid id,string query,[FromServices] IHttpClientFactory clients,[FromServices] IMemoryCache cache)
    {
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if(item==null)return NotFound();
        if(!Supported(item)||!await Allowed(item.Module,"edit"))return Forbid();
        Private();
        try
        {
            var key="website-map:"+query;
            if(!cache.TryGetValue(key,out string? src)){src=await MapEmbed.Resolve(clients,query,HttpContext.RequestAborted);if(src!=null)cache.Set(key,src,TimeSpan.FromHours(24));}
            return Json(new{src});
        }
        catch(ArgumentException error){return BadRequest(new{error=error.Message});}
        catch(Exception error)when(error is HttpRequestException or OperationCanceledException){return BadRequest(new{error="Chưa tải được liên kết Google Maps. Hãy thử lại hoặc dán link Nhúng bản đồ đầy đủ."});}
    }

    [HttpGet("{id:guid}/dynamic")]
    public async Task<IActionResult> Dynamic(Guid id, string source = "news", string category = "", int count = 3, string order = "featured")
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!await Allowed(item.Module, "edit")) return Forbid();
        if (!new[] { "sectors", "brands", "hotels", "restaurants", "cafes", "news", "jobs", "contact", "contact-details" }.Contains(source) || category.Length > 100) return BadRequest();
        Private();
        return Content(await renderer.Dynamic(ControllerContext, await ModelFor(item), source, category, count, order), "text/html");
    }

    [HttpGet("{id:guid}/widget")]
    public async Task<IActionResult> Widget(Guid id,string kind)
    {
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if(item==null)return NotFound();
        if(!Supported(item)||!await Allowed(item.Module,"edit"))return Forbid();
        Private();var model=await ModelFor(item);
        if(kind=="brand-links")return Content(await views.Render(ControllerContext,"/Views/Shared/_FooterBrandLinks.cshtml",model),"text/html");
        if(kind=="listing"&&item.Module=="layouts"&&item.Slug!="contact")return Content(await views.Render(ControllerContext,"/Views/Shared/_ListingBody.cshtml",model),"text/html");
        if(kind=="detail-extras"&&item.Module is "brands" or "sectors" or "news" or "jobs"){
            model.Content=new(item,ContentDocument.Parse(item.DraftJson));return Content(await views.Render(ControllerContext,"/Views/Shared/_DetailAfterContent.cshtml",model),"text/html");
        }
        return Content("<div class=\"empty-state\">Khối dữ liệu chỉ hiển thị trên đúng loại trang.</div>","text/html");
    }

    [HttpGet("{id:guid}/history")]
    public async Task<IActionResult> History(Guid id)
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!await Allowed(item.Module, "edit")) return Forbid();
        Private();
        var rows = await db.Revisions.AsNoTracking().Where(x => x.ContentItemId == id).OrderByDescending(x => x.Id).Take(100).ToListAsync();
        return Json(rows.Select(x => new { x.Id, Title = ContentDocument.Parse(x.Json).Title, x.Actor, x.CreatedAt }));
    }

    [HttpGet("{id:guid}/navigation")]
    public async Task<IActionResult> Navigation(Guid id,string slot="header")
    {
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if(item==null)return NotFound();
        if(!await Allowed(item.Module,"edit"))return Forbid();
        if(slot is not ("header" or "footer" or "footer-social"))return BadRequest();
        Private();
        var model=await models.Build(item.Language,item.Module);
        var links=item.Module=="menus"&&item.Slug==slot?ContentDocument.Parse(item.DraftJson).Links:slot switch {"footer"=>model.Footer.Links,"footer-social"=>model.SocialLinks,_=>model.Menu};
        return Content(await views.Render(ControllerContext,"/Views/Shared/_Navigation.cshtml",links),"text/html");
    }

    [HttpGet("{id:guid}/language-switch")]
    public async Task<IActionResult> LanguageSwitch(Guid id)
    {
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id);
        if(item==null)return NotFound();
        if(!await Allowed(item.Module,"edit"))return Forbid();
        Private();
        var model=await ModelFor(item);
        var content=item.Module=="menus"?(await contents.Public("home",item.Language)).FirstOrDefault()?.Item:item;
        if(item.Module!="layouts")await models.Alternate(model,content);
        return Content(await views.Render(ControllerContext,"/Views/Shared/_LanguageSwitch.cshtml",model),"text/html");
    }

    [HttpPost("{id:guid}/restore/{revision:long}")]
    public async Task<IActionResult> Restore(Guid id, long revision, [FromBody] DesignerApplyModel input)
    {
        if (input == null || !ModelState.IsValid) return BadRequest(new { error = "Phiên bản khôi phục không hợp lệ." });
        var item = await db.Contents.FindAsync(id);
        if (item == null) return NotFound();
        if (!Supported(item) || !await Allowed(item.Module, "edit")) return Forbid();
        if (item.Version != input.Version) return Conflict(new { error = "Bản nháp đã thay đổi. Hãy tải lại trước khi khôi phục." });
        var previous = await db.Revisions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == revision && x.ContentItemId == id);
        if (previous == null) return NotFound();
        if (previous.Slug.Length > 0 && await SlugUsed(id, item.Module, item.Language, previous.Slug)) return Conflict(new { error = "Đường dẫn của phiên bản cũ đã được sử dụng." });
        try
        {
            item.DraftSlug = previous.Slug.Length > 0 ? previous.Slug : item.DraftSlug;
            await contents.Save(item, ContentDocument.Parse(previous.Json), input.Version, Actor);
            return Json(new { item.Version });
        }
        catch (DbUpdateException) { return Conflict(new { error = "Bản nháp đã thay đổi. Hãy tải lại." }); }
        catch (ArgumentException e) { return BadRequest(new { error = e.Message }); }
    }

    [HttpGet("{id:guid}/media")]
    public async Task<IActionResult> Media(Guid id, string q = "", string folder = "", int page = 1)
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (item == null) return NotFound();
        if (!await Allowed(item.Module, "edit")) return Forbid();
        Private();
        var query = db.Media.AsNoTracking().AsQueryable();
        if (q.Length > 0) query = query.Where(x => x.Name.Contains(q) || x.Alt.Contains(q));
        if (folder.Length > 0) query = query.Where(x => x.Folder == folder);
        var total = await query.CountAsync();
        var assets = await query.OrderByDescending(x => x.CreatedAt).Skip((Math.Max(1, page) - 1) * 36).Take(36)
            .Select(x => new { x.Id, x.Name, x.Alt, x.Folder, x.Width, x.Height, Src = "/media/" + x.Id, Thumb = "/media/" + x.Id + "/thumb" }).ToListAsync();
        return Json(new { Assets = assets, Total = total, Folders = await db.Media.Select(x => x.Folder).Distinct().OrderBy(x => x).ToListAsync() });
    }

    [HttpPost("{id:guid}/upload"), RequestSizeLimit(52 * 1024 * 1024)]
    public async Task<IActionResult> Upload(Guid id, List<IFormFile> files, string folder = "Chung", CancellationToken ct = default)
    {
        var item = await db.Contents.FindAsync(id);
        if (item == null) return NotFound();
        if (!await Allowed(item.Module, "edit") || !await Allowed("media", "create")) return Forbid();
        if (files.Count is 0 or > 10) return BadRequest(new { error = "Mỗi lượt chọn 1–10 ảnh." });
        var assets = new List<object>();
        try
        {
            foreach (var file in files)
            {
                var asset = await media.Upload(file, folder, ct);
                contents.Log(Actor, "Tải ảnh từ trình thiết kế", asset.Id.ToString());
                await db.SaveChangesAsync(ct);
                assets.Add(new { asset.Id, asset.Name, asset.Alt, Src = "/media/" + asset.Id, Thumb = "/media/" + asset.Id + "/thumb" });
            }
            return Json(new { Assets = assets });
        }
        catch (ArgumentException e) { return BadRequest(new { error = e.Message, Assets = assets }); }
    }

    [HttpGet("templates")]
    public async Task<IActionResult> Templates(string language = "vi")
    {
        if (!Catalog.Language(language) || !await Allowed("templates", "view")) return Forbid();
        Private();
        var templates = await db.Contents.AsNoTracking().Where(x => x.Module == "templates" && x.Language == language).OrderByDescending(x => x.UpdatedAt).Take(100).ToListAsync();
        return Json(templates.Select(x => new { x.Id, Name = ContentDocument.Parse(x.DraftJson).Title }));
    }

    [HttpGet("templates/{id:guid}")]
    public async Task<IActionResult> Template(Guid id)
    {
        if(!await Allowed("templates","view"))return Forbid();
        Private();
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Id==id&&x.Module=="templates");
        return item==null?NotFound():Json(new{Page=ContentDocument.Parse(item.DraftJson).VisualPage});
    }

    [HttpPost("templates"), RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<IActionResult> SaveTemplate(string language, [FromBody] DesignerTemplateModel input)
    {
        if (input?.Page == null || !ModelState.IsValid) return BadRequest(new { error = "Mẫu thiết kế không hợp lệ." });
        if (!Catalog.Language(language) || !await Allowed("templates", "create")) return Forbid();
        try
        {
            var item = new ContentItem { Module = "templates", Language = language, Slug = "template-" + Guid.NewGuid().ToString("N") };
            item.DraftSlug = item.Slug;
            db.Contents.Add(item);
            await contents.Save(item, new() { Title = input.Name, VisualPage = input.Page }, 0, Actor);
            return Json(new { item.Id });
        }
        catch (ArgumentException e) { return BadRequest(new { error = e.Message }); }
    }

    [HttpGet("global")]
    public async Task<IActionResult> Global(string language = "vi")
    {
        if (!Catalog.Language(language) || !await Allowed("settings", "edit")) return Forbid();
        Private();
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Module == "settings" && x.Language == language && x.Slug == "group");
        return Json(new { Id = item?.Id, Version = item?.Version ?? 0, Design = item == null ? new GlobalDesignSettings() : ContentDocument.Parse(item.DraftJson).GlobalDesign ?? new(), CanPublish = await Allowed("settings", "publish") });
    }

    [HttpPost("global")]
    public async Task<IActionResult> SaveGlobal(string language, long version, [FromBody] GlobalDesignSettings design)
    {
        if (design == null || !ModelState.IsValid) return BadRequest(new { error = "Cài đặt thiết kế không hợp lệ." });
        if (!Catalog.Language(language) || !await Allowed("settings", "edit")) return Forbid();
        var item = await db.Contents.FirstOrDefaultAsync(x => x.Module == "settings" && x.Language == language && x.Slug == "group");
        if ((item?.Version ?? 0) != version) return Conflict(new { error = "Cài đặt đã thay đổi. Hãy mở lại bảng thiết kế toàn website." });
        if (item == null && !await Allowed("settings", "create")) return Forbid();
        try
        {
            var doc = item == null ? new ContentDocument { Title = "Nhật Tân Group" } : ContentDocument.Parse(item.DraftJson);
            doc.GlobalDesign = VisualPageSecurity.CleanGlobal(design);
            if (item == null) { item = new() { Module = "settings", Language = language, Slug = "group", DraftSlug = "group" }; db.Contents.Add(item); }
            await contents.Save(item, doc, version, Actor);
            return Json(new { item.Id, item.Version, Fingerprint = Hash(item.DraftJson), Css = VisualPageRenderer.GlobalCss(design) });
        }
        catch (DbUpdateException) { return Conflict(new { error = "Cài đặt đã thay đổi. Hãy tải lại." }); }
        catch (ArgumentException e) { return BadRequest(new { error = e.Message }); }
    }

    [HttpPost("global/{id:guid}/apply")]
    public async Task<IActionResult> ApplyGlobal(Guid id, [FromBody] DesignerApplyModel input)
    {
        if (input == null || !ModelState.IsValid) return BadRequest(new { error = "Phiên bản cài đặt không hợp lệ." });
        if (!await Allowed("settings", "publish")) return Forbid();
        var item = await db.Contents.FindAsync(id);
        if (item == null || item.Module != "settings" || item.Slug != "group") return NotFound();
        if (item.Version != input.Version || Hash(item.DraftJson) != input.Fingerprint) return Conflict(new { error = "Cài đặt đã thay đổi. Hãy tải lại trước khi áp dụng." });
        try { await contents.Publish(item, input.Version, null, Actor); return Json(new { item.Version }); }
        catch (DbUpdateException) { return Conflict(new { error = "Cài đặt đã thay đổi. Hãy tải lại." }); }
        catch (ArgumentException e) { return BadRequest(new { error = e.Message }); }
    }

    private Task<bool> SlugUsed(Guid id, string module, string language, string slug) => db.Contents.AnyAsync(x => x.Id != id && x.Module == module && x.Language == language && (x.Slug == slug || x.DraftSlug == slug || x.ScheduledSlug == slug));
    private static void ValidateSlug(string module, string slug)
    {
        if (slug.Length is 0 or > 180) throw new ArgumentException("Đường dẫn bắt buộc, tối đa 180 ký tự.");
        if (module == "home" && slug != "home") throw new ArgumentException("Trang chủ dùng đường dẫn home.");
        if (module == "menus" && slug is not ("header" or "footer")) throw new ArgumentException("Thiết kế dùng chung chọn header hoặc footer.");
        if(module=="layouts"&&!SystemPageLayouts.Supports(slug))throw new ArgumentException("Loại trang hệ thống không hợp lệ.");
    }
}
