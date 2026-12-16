using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
namespace NhatTanWebsite.Areas.Admin.Controllers;
[Area("Admin"), Authorize, Route("admin")]
public sealed class DashboardController(WebsiteDbContext db,IAuthorizationService authorization) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var allowed=new List<string>();foreach(var module in NhatTanWebsite.Domain.Catalog.Modules.Keys)if((await authorization.AuthorizeAsync(User,module+".view")).Succeeded)allowed.Add(module);
        ViewBag.Counts = await db.Contents.Where(x=>allowed.Contains(x.Module)).GroupBy(x => x.Module).Select(g => new { Module=g.Key, Count=g.Count() }).ToDictionaryAsync(x => x.Module, x => x.Count);
        ViewBag.Applications=(await authorization.AuthorizeAsync(User,"applications.view")).Succeeded?await db.Submissions.CountAsync(x => x.Kind=="application"):0;
        ViewBag.Contacts=(await authorization.AuthorizeAsync(User,"contacts.view")).Succeeded?await db.Submissions.CountAsync(x => x.Kind=="contact" && x.Status=="Mới"):0;
        return View();
    }
}
