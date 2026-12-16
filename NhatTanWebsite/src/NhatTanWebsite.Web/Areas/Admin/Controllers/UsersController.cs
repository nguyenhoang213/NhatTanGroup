using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanWebsite.Domain;
using NhatTanWebsite.Services;
namespace NhatTanWebsite.Areas.Admin.Controllers;
[Area("Admin"),Route("admin/users"),Authorize(Roles="SuperAdmin")]
public sealed class UsersController(UserManager<WebsiteUser> users,ContentService content,NhatTanWebsite.Data.WebsiteDbContext db) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string q="",int page=1)
    {
        var query=users.Users.AsNoTracking();if(q!="")query=query.Where(x=>(x.Email!=null&&x.Email.Contains(q))||(x.UserName!=null&&x.UserName.Contains(q)));
        ViewBag.Q=q;ViewBag.Page=Math.Max(1,page);ViewBag.Pages=(int)Math.Ceiling(await query.CountAsync()/20d);
        return View(await query.OrderBy(x=>x.Email).Skip((Math.Max(1,page)-1)*20).Take(20).ToListAsync());
    }
    [HttpGet("edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var user=id==null?null:await users.FindByIdAsync(id);if(id!=null&&user==null)return NotFound();
        ViewBag.Roles=user==null?new List<string>():await users.GetRolesAsync(user);
        ViewBag.Permissions=user==null?new List<string>():(await users.GetClaimsAsync(user)).Where(x=>x.Type=="permission").Select(x=>x.Value).ToList();
        return View(user??new WebsiteUser { Id="" });
    }
    [HttpPost("edit/{id?}")]
    public async Task<IActionResult> Edit(string? id,string email,string? password,string role,bool active,string[] permissions)
    {
        if(!new[]{"SuperAdmin","Admin","Editor"}.Contains(role))return BadRequest();
        var user=id==null?null:await users.FindByIdAsync(id);if(id!=null&&user==null)return NotFound();
        if(user!=null && (await users.IsInRoleAsync(user,"SuperAdmin")) && (!active||role!="SuperAdmin"))
        {TempData["Error"]="Không thể vô hiệu hóa hoặc hạ quyền tài khoản SuperAdmin tại CMS.";return RedirectToAction(nameof(Edit),new{id});}
        if(user?.Id==users.GetUserId(User)&&!active)return BadRequest("Không thể tự vô hiệu hóa.");
        var allowed=Catalog.Modules.Keys.Concat(Catalog.ExtraModules).SelectMany(m=>Catalog.Operations.Select(op=>$"{m}.{op}")).ToHashSet();
        if(permissions.Any(x=>!allowed.Contains(x)))return BadRequest();
        var fresh=user==null;
        user??=new WebsiteUser { UserName=email,Email=email,EmailConfirmed=true };
        IdentityResult result;
        if(fresh){if(string.IsNullOrWhiteSpace(password)){TempData["Error"]="Mật khẩu bắt buộc khi tạo tài khoản.";return RedirectToAction(nameof(Edit));}result=await users.CreateAsync(user,password);}
        else {user.Email=email;user.UserName??=email;user.IsActive=active;result=await users.UpdateAsync(user);}
        if(!result.Succeeded){TempData["Error"]=string.Join("; ",result.Errors.Select(x=>x.Description));return RedirectToAction(nameof(Edit),new{id});}
        var priorRoles=await users.GetRolesAsync(user);
        if(!priorRoles.Contains(role)){Check(await users.AddToRoleAsync(user,role));Check(await users.RemoveFromRolesAsync(user,priorRoles));}
        Check(await users.RemoveClaimsAsync(user,(await users.GetClaimsAsync(user)).Where(x=>x.Type=="permission")));
        Check(await users.AddClaimsAsync(user,permissions.Distinct().Select(x=>new Claim("permission",x))));
        Check(await users.UpdateSecurityStampAsync(user));
        content.Log(User.Identity?.Name??"",fresh?"Tạo tài khoản":"Cập nhật tài khoản và quyền",user.Id);await db.SaveChangesAsync();
        TempData["Success"]="Đã lưu tài khoản.";return RedirectToAction(nameof(Edit),new{id=user.Id});
    }
    [HttpPost("delete/{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var user=await users.FindByIdAsync(id);if(user==null)return NotFound();
        if(user.Id==users.GetUserId(User)||await users.IsInRoleAsync(user,"SuperAdmin"))return BadRequest("Không thể xóa tài khoản này.");
        // Disable rather than discard the identity referenced in audit history.
        user.IsActive=false;Check(await users.UpdateAsync(user));Check(await users.UpdateSecurityStampAsync(user));
        content.Log(User.Identity?.Name??"","Vô hiệu hóa tài khoản",id);await db.SaveChangesAsync();return RedirectToAction(nameof(Index));
    }
    private static void Check(IdentityResult result){if(!result.Succeeded)throw new InvalidOperationException(string.Join("; ",result.Errors.Select(x=>x.Description)));}
}
