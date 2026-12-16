using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
namespace NhatTanWebsite.Areas.Admin.Controllers;
[Area("Admin"),Route("admin/languages"),Authorize(Policy="languages.view")]
public sealed class LanguagesController(WebsiteDbContext db,IAuthorizationService authorization) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string q="",bool missing=false,int page=1)
    {
        var allowed=new List<string>();foreach(var module in Catalog.Modules.Keys)if((await authorization.AuthorizeAsync(User,module+".view")).Succeeded)allowed.Add(module);
        var rows=await db.Contents.AsNoTracking().Where(x=>allowed.Contains(x.Module)).OrderBy(x=>x.Module).ThenBy(x=>x.Slug).ToListAsync();
        var groups=rows.GroupBy(x=>x.TranslationKey).Where(g=>q==""||g.Any(x=>x.DraftJson.Contains(q,StringComparison.OrdinalIgnoreCase))).Where(g=>!missing||g.Count()<2).ToList();
        ViewBag.Q=q;ViewBag.Missing=missing;ViewBag.Pages=(int)Math.Ceiling(groups.Count/20d);
        return View(groups.Skip((Math.Max(1,page)-1)*20).Take(20).ToList());
    }
}
