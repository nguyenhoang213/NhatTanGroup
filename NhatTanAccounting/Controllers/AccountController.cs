using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Controllers;
public class AccountController(SignInManager<AppUser> signIn,UserManager<AppUser> users,AccountingDbContext db) : Controller
{
    [HttpGet] public IActionResult Login(string? returnUrl=null)=>View(new LoginForm{ReturnUrl=returnUrl});
    [HttpPost] public async Task<IActionResult> Login(LoginForm f)
    {
        if(!ModelState.IsValid)return View(f);
        var user=await users.FindByNameAsync(f.UserName);
        var result=user?.Active==true?await signIn.PasswordSignInAsync(user,f.Password,false,true):Microsoft.AspNetCore.Identity.SignInResult.Failed;
        db.Audit.Add(new(){UserId=user?.Id??"anonymous",Action=result.Succeeded?"Login":"LoginFailed",Entity="Account",Detail="Đăng nhập"});await db.SaveChangesAsync();
        if(result.Succeeded)return LocalRedirect(Url.IsLocalUrl(f.ReturnUrl)?f.ReturnUrl!:"/");
        ModelState.AddModelError("","Thông tin đăng nhập không đúng hoặc tài khoản đang bị khóa.");return View(f);
    }
    [Authorize,HttpPost] public async Task<IActionResult> Logout(){await signIn.SignOutAsync();return RedirectToAction(nameof(Login));}
    public IActionResult Denied()=>StatusCode(403,"Bạn không có quyền truy cập.");
}
