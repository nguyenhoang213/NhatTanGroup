using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Services;

namespace NhatTanWebsite.Areas.Admin.Controllers;

[Area("Admin"),Authorize,Route("admin/site-design")]
public sealed class SiteDesignController(WebsiteDbContext db,IAuthorizationService authorization):Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string language="vi")
    {
        if(!CatalogLanguage(language))return BadRequest();
        if(!(await authorization.AuthorizeAsync(User,"layouts.view")).Succeeded)return Forbid();
        var items=await db.Contents.AsNoTracking().Where(x=>x.Language==language&&(x.Module=="layouts"||x.Module=="menus")).ToListAsync();
        return View((items,language));
    }
    [HttpGet("shared/{slot}")]
    public async Task<IActionResult> Shared(string slot,string language="vi")
    {
        if(!CatalogLanguage(language)||slot is not ("header" or "footer"))return BadRequest();
        if(!(await authorization.AuthorizeAsync(User,"menus.edit")).Succeeded)return Forbid();
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Module=="menus"&&x.Language==language&&x.Slug==slot);
        return item!=null?RedirectToAction("Index","Designer",new{id=item.Id}):RedirectToAction("New","Designer",new{module="menus",language,slug=slot});
    }
    [HttpGet("page/{slug}")]
    public async Task<IActionResult> Page(string slug,string language="vi")
    {
        if(!CatalogLanguage(language)||!SystemPageLayouts.Supports(slug))return BadRequest();
        if(!(await authorization.AuthorizeAsync(User,"layouts.edit")).Succeeded)return Forbid();
        var item=await db.Contents.AsNoTracking().FirstOrDefaultAsync(x=>x.Module=="layouts"&&x.Language==language&&x.Slug==slug);
        return item!=null?RedirectToAction("Index","Designer",new{id=item.Id}):RedirectToAction("New","Designer",new{module="layouts",language,slug});
    }
    private static bool CatalogLanguage(string language)=>language is "vi" or "en";
}
