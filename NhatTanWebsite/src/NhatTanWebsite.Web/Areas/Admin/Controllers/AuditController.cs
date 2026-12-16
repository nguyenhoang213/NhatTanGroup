using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
namespace NhatTanWebsite.Areas.Admin.Controllers;
[Area("Admin"),Route("admin/audit"),Authorize(Policy="audit.view")]
public sealed class AuditController(WebsiteDbContext db) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string q="",int page=1){var query=db.Activity.AsNoTracking();if(q!="")query=query.Where(x=>x.Actor.Contains(q)||x.Action.Contains(q)||x.Target.Contains(q));ViewBag.Q=q;ViewBag.Pages=(int)Math.Ceiling(await query.CountAsync()/30d);return View(await query.OrderByDescending(x=>x.Id).Skip((Math.Max(1,page)-1)*30).Take(30).ToListAsync());}
}
