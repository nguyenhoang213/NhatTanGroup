using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Models;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Controllers;

public sealed class WebsiteController(WebsiteDbContext db, ContentService contents, MediaService media, IAuthorizationService authorization, IConfiguration config, PageModelService pageModels) : Controller
{
    [HttpGet("/")] public IActionResult Root() => Redirect("/vi");
    private Task<PublicPageModel> Model(string lang, string module) => pageModels.Build(lang,module);
    private Task Alternate(PublicPageModel model,ContentItem? item)=>pageModels.Alternate(model,item);
    [HttpGet("/{lang:regex(^(vi|en)$)}")]
    public async Task<IActionResult> Home(string lang)
    {
        var model=await Model(lang,"home"); model.Content=(await contents.Public("home",lang)).FirstOrDefault(x => x.Item.Slug=="home");
        await Alternate(model,model.Content?.Item); return View("Home",model);
    }
    [HttpGet("/{lang:regex(^(vi|en)$)}/{module:regex(^(sectors|brands|news|jobs)$)}")]
    public async Task<IActionResult> Listing(string lang,string module,string q="",string category="",string location="",string department="",Guid? sector=null,Guid? brand=null,int page=1)
    {
        var model=await Model(lang,module);
        SystemPageLayouts.Populate(model,q,category,location,department,sector,brand,page);
        await pageModels.ApplyLayout(model);
        await Alternate(model,null); return View("Listing",model);
    }
    [HttpGet("/{lang:regex(^(vi|en)$)}/{module:regex(^(pages|sectors|brands|news|jobs)$)}/{slug}")]
    public async Task<IActionResult> Detail(string lang,string module,string slug)
    {
        var item=(await contents.Public(module,lang)).FirstOrDefault(x => x.Item.Slug==slug);
        if (item==null) return await MissingRedirect();
        var model=await Model(lang,module); model.Content=item;
        await Alternate(model,item.Item); return View("Detail",model);
    }
    [HttpGet("/{lang:regex(^(vi|en)$)}/contact")]
    public async Task<IActionResult> Contact(string lang)
    {
        var model=await Model(lang,"contact"); model.Content=(await contents.Public("pages",lang)).FirstOrDefault(x => x.Item.Slug=="lien-he");
        model.AlternateUrl=$"/{(lang=="vi"?"en":"vi")}/contact"; await pageModels.ApplyLayout(model); return View(model);
    }
    [HttpPost("/{lang:regex(^(vi|en)$)}/contact"), EnableRateLimiting("forms")]
    public async Task<IActionResult> Contact(string lang,SubmissionModel form,CancellationToken ct)
    {
        return await Submit(lang,form,null,ct);
    }
    [HttpPost("/{lang:regex(^(vi|en)$)}/apply/{jobId:guid}"), EnableRateLimiting("forms"), RequestSizeLimit(6*1024*1024)]
    public async Task<IActionResult> Apply(string lang,Guid jobId,SubmissionModel form,CancellationToken ct)
    {
        var job=(await contents.Public("jobs",lang)).FirstOrDefault(x => x.Item.Id==jobId);
        if (job==null || job.Document.ClosingAt<=DateTimeOffset.UtcNow) return NotFound();
        if (form.Cv==null) ModelState.AddModelError("Cv","Vui lòng chọn CV định dạng PDF.");
        return await Submit(lang,form,job,ct);
    }
    private async Task<IActionResult> Submit(string lang,SubmissionModel form,PublicContent? job,CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(form.Website)) return BadRequest("Yêu cầu không hợp lệ.");
        if (!form.Consent) ModelState.AddModelError("Consent","Vui lòng đồng ý xử lý thông tin liên hệ.");
        string? cv=null;
        if (ModelState.IsValid && job!=null)
        { try { cv=await media.SaveCv(form.Cv!,ct); } catch (ArgumentException e) { ModelState.AddModelError("Cv",e.Message); } }
        if (!ModelState.IsValid)
        {
            if(lang=="en")foreach(var state in ModelState.Values){var messages=state.Errors.Select(x=>Ui.T(lang,x.ErrorMessage)).ToArray();state.Errors.Clear();foreach(var message in messages)state.Errors.Add(message);}
            ViewBag.Form=form;
            var model=await Model(lang,job==null?"contact":"jobs"); model.Content=job; model.Submission=form; if(job==null){await pageModels.ApplyLayout(model);model.Content=(await contents.Public("pages",lang)).FirstOrDefault(x=>x.Item.Slug=="lien-he");}
            if(job==null)model.AlternateUrl=$"/{(lang=="vi"?"en":"vi")}/contact";else await Alternate(model,job.Item);
            return View(job==null?"Contact":"Detail",model);
        }
        try
        {
            db.Submissions.Add(new() { Kind=job==null?"contact":"application", JobId=job?.Item.Id, Name=form.Name, Email=form.Email, Phone=form.Phone, Message=form.Message, CvFile=cv });
            await db.SaveChangesAsync(ct);
        }
        catch { if (cv!=null) System.IO.File.Delete(media.PathFor("cv",cv)); throw; }
        TempData["Success"]=lang=="vi"?"Đã nhận thông tin. Cảm ơn bạn đã liên hệ Nhật Tân Group.":"Thank you. Your information has been received.";
        return Redirect(job==null?$"/{lang}/contact":$"/{lang}/jobs/{job.Item.Slug}");
    }
    [HttpGet("admin/preview/{id:guid}"), Authorize]
    public async Task<IActionResult> Preview(Guid id)
    {
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id==id); if (item==null) return NotFound();
        if (!(await authorization.AuthorizeAsync(User,$"{item.Module}.edit")).Succeeded) return Forbid();
        if(item.Module is "menus" or "layouts")return Redirect($"/admin/designer/preview/{item.Id}");
        Response.Headers.CacheControl="no-store"; Response.Headers["X-Robots-Tag"]="noindex, nofollow";
        var model=await Model(item.Language,item.Module); model.Content=new(item,ContentDocument.Parse(item.DraftJson)); model.Preview=true; model.SandboxPreview=true; model.IsolatedDesign=true; model.DraftVisualIds.Add(item.Id); await pageModels.Alternate(model,item);
        return View(item.Module=="home"?"Home":"Detail",model);
    }
    [HttpGet("media/{id:guid}/{size?}")]
    public async Task<IActionResult> Image(Guid id,string? size)
    {
        var asset=await db.Media.AsNoTracking().FirstOrDefaultAsync(x => x.Id==id); if (asset==null) return NotFound();
        var path=media.PathFor("media",size=="thumb"?asset.ThumbnailFile:asset.WebFile);
        Response.Headers.CacheControl="public, max-age=2592000, immutable";
        return System.IO.File.Exists(path)?PhysicalFile(path,"image/webp"):NotFound();
    }
    [HttpGet("robots.txt")]
    public IActionResult Robots() => Content($"User-agent: *\nDisallow: /admin\nSitemap: {Origin()}/sitemap.xml\n","text/plain");
    private string Origin() => (config["Website:Origin"] ?? "https://localhost:7240").TrimEnd('/');
    [HttpGet("sitemap.xml")]
    public async Task<IActionResult> Sitemap()
    {
        System.Xml.Linq.XNamespace ns="http://www.sitemaps.org/schemas/sitemap/0.9";
        var root=new System.Xml.Linq.XElement(ns+"urlset");
        foreach (var lang in new[] { "vi", "en" })
            foreach (var module in new[] { "home", "pages", "sectors", "brands", "news", "jobs" })
                foreach (var item in await contents.Public(module,lang))
                    root.Add(new System.Xml.Linq.XElement(ns+"url", new System.Xml.Linq.XElement(ns+"loc",Origin()+(module=="home"?$"/{lang}":$"/{lang}/{module}/{item.Item.Slug}"))));
        return Content(root.ToString(),"application/xml");
    }
    [Route("error/{code:int?}"), IgnoreAntiforgeryToken]
    public IActionResult Error(int code=500)
    {
        Response.StatusCode=code;ViewBag.Code=code;
        var path=HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IStatusCodeReExecuteFeature>()?.OriginalPath??"";
        ViewBag.English=path.StartsWith("/en",StringComparison.OrdinalIgnoreCase);return View();
    }
    private async Task<IActionResult> MissingRedirect()
    {
        var path=Request.Path.ToString(); var rule=await db.Redirects.AsNoTracking().FirstOrDefaultAsync(x => x.Source==path);
        return rule!=null && ContentService.SafeUrl(rule.Destination)?RedirectPermanent(rule.Destination):NotFound();
    }
    [HttpGet("{**path}",Order=1000)]
    public async Task<IActionResult> Fallback(string? path)=>await MissingRedirect();
}

