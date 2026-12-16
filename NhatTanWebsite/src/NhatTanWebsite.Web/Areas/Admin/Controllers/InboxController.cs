using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Services;
namespace NhatTanWebsite.Areas.Admin.Controllers;
[Area("Admin"),Route("admin/inbox"),Authorize]
public sealed class InboxController(WebsiteDbContext db,MediaService media,ContentService content,IAuthorizationService authorization) : Controller
{
    private async Task<bool> Can(string kind,string op) => (await authorization.AuthorizeAsync(User,$"{(kind=="application"?"applications":"contacts")}.{op}")).Succeeded;
    [HttpGet("")]
    public async Task<IActionResult> Index(string kind="contact",string status="",string q="",int page=1)
    {
        if (kind is not ("contact" or "application") || !await Can(kind,"view")) return Forbid();
        var query=db.Submissions.AsNoTracking().Where(x => x.Kind==kind);
        if (status!="") query=query.Where(x => x.Status==status);
        if (q!="") query=query.Where(x => x.Name.Contains(q) || x.Email.Contains(q));
        ViewBag.Kind=kind; ViewBag.Status=status; ViewBag.Q=q; ViewBag.Page=Math.Max(1,page); ViewBag.Pages=(int)Math.Ceiling(await query.CountAsync()/20d);
        return View(await query.OrderByDescending(x => x.CreatedAt).Skip((Math.Max(1,page)-1)*20).Take(20).ToListAsync());
    }
    [HttpPost("edit/{id:guid}")]
    public async Task<IActionResult> Edit(Guid id,string status,string notes)
    {
        var item=await db.Submissions.FindAsync(id); if (item==null) return NotFound();
        if (!await Can(item.Kind,"edit")) return Forbid();
        if (!new[] { "Mới","Đang xử lý","Hoàn tất","Từ chối" }.Contains(status) || (notes?.Length??0)>2000) return BadRequest();
        item.Status=status; item.Notes=notes??""; content.Log(User.Identity?.Name??"","Xử lý hồ sơ / liên hệ",id.ToString()); await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index),new { kind=item.Kind });
    }
    [HttpGet("cv/{id:guid}")]
    public async Task<IActionResult> Cv(Guid id)
    {
        if (!await Can("application","view")) return Forbid();
        var item=await db.Submissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id==id && x.Kind=="application");
        if (item?.CvFile==null) return NotFound();
        Response.Headers.CacheControl="no-store";
        content.Log(User.Identity?.Name??"","Tải CV",id.ToString()); await db.SaveChangesAsync();
        return PhysicalFile(media.PathFor("cv",item.CvFile),"application/pdf","CV.pdf");
    }
    [HttpPost("delete/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var item=await db.Submissions.FindAsync(id);if(item==null)return NotFound();
        if(item.Kind is not ("contact" or "application")||!await Can(item.Kind,"delete"))return Forbid();
        var originalKind=item.Kind;item.Kind="archived-"+item.Kind;item.Status="Đã lưu trữ";
        content.Log(User.Identity?.Name??"","Lưu trữ hồ sơ / liên hệ",id.ToString());await db.SaveChangesAsync();
        TempData["Success"]="Đã lưu trữ. Dữ liệu và nhật ký được giữ lại.";
        return RedirectToAction(nameof(Index),new{kind=originalKind});
    }
}
