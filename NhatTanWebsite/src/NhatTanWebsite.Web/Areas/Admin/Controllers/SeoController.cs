using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Data;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;
namespace NhatTanWebsite.Areas.Admin.Controllers;
[Area("Admin"),Route("admin/seo"),Authorize]
public sealed class SeoController(WebsiteDbContext db,ContentService content) : Controller
{
    [HttpGet(""),Authorize(Policy="redirects.view")]
    public async Task<IActionResult> Index(int page=1){ViewBag.Page=Math.Max(1,page);ViewBag.Pages=(int)Math.Ceiling(await db.Redirects.CountAsync()/30d);return View(await db.Redirects.AsNoTracking().OrderBy(x=>x.Source).Skip((Math.Max(1,page)-1)*30).Take(30).ToListAsync());}
    [HttpPost("save"),Authorize(Policy="redirects.create")]
    public async Task<IActionResult> Save(string source,string destination)
    {
        if(string.IsNullOrWhiteSpace(source)||string.IsNullOrWhiteSpace(destination)||!source.StartsWith('/')||source.StartsWith("//")||source.Length>500||destination.Length>500||!ContentService.SafeUrl(source)||!ContentService.SafeUrl(destination)||source==destination||source.StartsWith("/admin",StringComparison.OrdinalIgnoreCase))return BadRequest("Đường dẫn không hợp lệ.");
        var rules=await db.Redirects.AsNoTracking().ToDictionaryAsync(x=>x.Source,x=>x.Destination);
        if(rules.ContainsKey(source))return Conflict("Đường dẫn nguồn đã được sử dụng.");
        var visited=new HashSet<string>{source};var next=destination;
        while(rules.TryGetValue(next,out var target)){if(!visited.Add(next)||target==source)return BadRequest("Chuyển hướng tạo vòng lặp.");next=target;}
        db.Redirects.Add(new RedirectRule{Source=source,Destination=destination});content.Log(User.Identity?.Name??"","Thêm redirect 301",source);await db.SaveChangesAsync();return RedirectToAction(nameof(Index));
    }
    [HttpPost("delete/{id:int}"),Authorize(Policy="redirects.delete")]
    public async Task<IActionResult> Delete(int id){var item=await db.Redirects.FindAsync(id);if(item==null)return NotFound();db.Redirects.Remove(item);content.Log(User.Identity?.Name??"","Xóa redirect",item.Source);await db.SaveChangesAsync();return RedirectToAction(nameof(Index));}
    [HttpPost("edit/{id:int}"),Authorize(Policy="redirects.edit")]
    public async Task<IActionResult> Edit(int id,string destination)
    {
        var item=await db.Redirects.FindAsync(id);if(item==null)return NotFound();
        if(string.IsNullOrWhiteSpace(destination)||destination.Length>500||!ContentService.SafeUrl(destination)||destination==item.Source)return BadRequest("Đích không hợp lệ.");
        var rules=await db.Redirects.AsNoTracking().Where(x=>x.Id!=id).ToDictionaryAsync(x=>x.Source,x=>x.Destination);
        var visited=new HashSet<string>{item.Source};var next=destination;
        while(rules.TryGetValue(next,out var target)){if(!visited.Add(next)||target==item.Source)return BadRequest("Chuyển hướng tạo vòng lặp.");next=target;}
        item.Destination=destination;content.Log(User.Identity?.Name??"","Sửa redirect 301",item.Source);await db.SaveChangesAsync();return RedirectToAction(nameof(Index));
    }
}
