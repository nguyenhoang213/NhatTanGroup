using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Controllers;

public sealed class DesignAssetsController(WebsiteDbContext db, ContentService contents, IMemoryCache cache) : Controller
{
    [HttpGet("design/pages/{id:guid}.css")]
    public async Task<IActionResult> PageCss(Guid id)
    {
        var item = await db.Contents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        var json = item == null ? null : Catalog.PublicJson(item, DateTimeOffset.UtcNow);
        if (json == null) return NotFound();
        var page = ContentDocument.Parse(json).VisualPage;
        Response.Headers.CacheControl = "public, max-age=0, must-revalidate";
        if(page == null) return Content("", "text/css");
        var fingerprint=VisualPageRenderer.Fingerprint(page);
        var etag="\""+fingerprint+"\"";
        Response.Headers.ETag=etag;
        if(Request.Headers.IfNoneMatch==etag)return StatusCode(304);
        var css=cache.GetOrCreate("visual-css:"+id+":"+fingerprint,entry=>{entry.AbsoluteExpirationRelativeToNow=TimeSpan.FromMinutes(20);return VisualPageRenderer.Css(page,id);})??"";
        return Content(css, "text/css");
    }

    [HttpGet("design/global/{language:regex(^(vi|en)$)}.css")]
    public async Task<IActionResult> GlobalCss(string language)
    {
        var settings = (await contents.Public("settings", language)).FirstOrDefault(x => x.Item.Slug == "group")?.Document.GlobalDesign;
        Response.Headers.CacheControl = "public, max-age=0, must-revalidate";
        return Content(VisualPageRenderer.GlobalCss(settings), "text/css");
    }
}
