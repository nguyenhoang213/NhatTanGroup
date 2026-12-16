using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.Services;
namespace NhatTanAccounting.Controllers;
[Authorize]
public class SettingsController(AccountingDbContext db,AccessService access,DocumentService documents,UserManager<AppUser> users,RoleManager<IdentityRole> roles) : Controller
{
    public async Task<IActionResult> Index(int companyId)
    {
        await access.Require(companyId,null,"Settings","View");ViewData["CompanyId"]=companyId;
        ViewBag.Company=await db.Companies.SingleAsync(x=>x.Id==companyId);ViewBag.Branches=await db.Branches.Where(x=>x.CompanyId==companyId).ToListAsync();
        ViewBag.Periods=await db.Periods.Where(x=>x.CompanyId==companyId).OrderBy(x=>x.Start).ToListAsync();
        ViewBag.Accounts=await db.Accounts.Where(x=>x.CompanyId==companyId).OrderBy(x=>x.Code).ToListAsync();
        ViewBag.Defaults=await db.Defaults.Where(x=>x.CompanyId==companyId).OrderBy(x=>x.Operation).ToListAsync();
        return View();
    }
    [HttpPost] public async Task<IActionResult> Company(int id,string code,string name,string? taxCode,string? address,bool approvalRequired,string? accountingRegime)
    {
        if(id==0)access.RequireAdmin();else await access.Require(id,null,"Settings","Edit");
        if(string.IsNullOrWhiteSpace(code)||code.Length>30||string.IsNullOrWhiteSpace(name)||name.Length>200)throw new InvalidOperationException("Mã và tên công ty không hợp lệ.");
        await using var tx=await documents.Begin();
        var c=id==0?new Company():await db.Companies.SingleAsync(x=>x.Id==id);c.Code=code.Trim();c.Name=name.Trim();c.TaxCode=taxCode??"";c.Address=address??"";c.ApprovalRequired=approvalRequired;c.AccountingRegime=accountingRegime??"Nội bộ";
        if(id==0)db.Companies.Add(c);access.Audit("Save","Company",code,id==0?null:id);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Index),new{companyId=c.Id});
    }
    [HttpPost] public async Task<IActionResult> Branch(int companyId,string code,string name)
    {await access.Require(companyId,null,"Settings","Edit");if(string.IsNullOrWhiteSpace(code)||code.Length>30||string.IsNullOrWhiteSpace(name)||name.Length>200)throw new InvalidOperationException("Mã / tên cơ sở không hợp lệ.");db.Branches.Add(new(){CompanyId=companyId,Code=code,Name=name});access.Audit("Create","Branch",code,companyId);await db.SaveChangesAsync();return RedirectToAction(nameof(Index),new{companyId});}
    [HttpPost] public async Task<IActionResult> Period(int companyId,DateOnly start,DateOnly end)
    {
        await access.Require(companyId,null,"Settings","Edit");await using var tx=await documents.Begin();
        await db.LockCompany(companyId);
        if(start>end||await db.Periods.AnyAsync(x=>x.CompanyId==companyId&&x.Start<=end&&x.End>=start))throw new InvalidOperationException("Kỳ bị chồng lấn hoặc ngày không hợp lệ.");
        db.Periods.Add(new(){CompanyId=companyId,Start=start,End=end});access.Audit("Create","Period",start,companyId);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Index),new{companyId});
    }
    [HttpPost] public async Task<IActionResult> Lock(int id,bool locked,string reason){await documents.LockPeriod(id,locked,reason);return RedirectToAction(nameof(Index),new{companyId=(await db.Periods.SingleAsync(x=>x.Id==id)).CompanyId});}
    [HttpPost] public async Task<IActionResult> Account(int companyId,int id,string code,string name,string category,int? parentId,bool requiresParty,bool active=true)
    {
        await access.Require(companyId,null,"Settings","Edit");
        if(!new[]{"Asset","ContraAsset","Cash","Bank","Receivable","Payable","Inventory","Advance","Equity","Revenue","Expense","Result"}.Contains(category)||string.IsNullOrWhiteSpace(code)||string.IsNullOrWhiteSpace(name))throw new InvalidOperationException("Tài khoản không hợp lệ.");
        await using var tx=await documents.Begin();
        await db.LockCompany(companyId);
        if(id!=0 && await db.DocumentLines.AnyAsync(x=>x.DebitAccountId==id||x.CreditAccountId==id))throw new InvalidOperationException("Tài khoản đã có chứng từ; giữ nguyên để bảo toàn báo cáo.");
        if(parentId.HasValue)
        {
            if(parentId==id||!await db.Accounts.AnyAsync(x=>x.Id==parentId&&x.CompanyId==companyId)||await db.DocumentLines.AnyAsync(x=>x.DebitAccountId==parentId||x.CreditAccountId==parentId))throw new InvalidOperationException("Tài khoản cha không hợp lệ hoặc đã có phát sinh.");
            var seen=new HashSet<int>{id};var p=parentId;while(p.HasValue){if(!seen.Add(p.Value))throw new InvalidOperationException("Cây tài khoản bị vòng lặp.");p=await db.Accounts.Where(x=>x.Id==p).Select(x=>x.ParentId).SingleAsync();}
        }
        var a=id==0?new Account{CompanyId=companyId}:await db.Accounts.SingleAsync(x=>x.Id==id&&x.CompanyId==companyId);a.Code=code;a.Name=name;a.Category=category;a.ParentId=parentId;a.RequiresParty=requiresParty;a.Active=active;if(id==0)db.Accounts.Add(a);
        access.Audit("Save","Account",code,companyId);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Index),new{companyId});
    }
    [HttpPost] public async Task<IActionResult> Default(int companyId,string operation,int debitAccountId,int creditAccountId)
    {
        await access.Require(companyId,null,"Settings","Edit");if(!Modules.All.Any(m=>m.Operations.Any(o=>o.Key==operation))||debitAccountId==creditAccountId||await db.Accounts.CountAsync(x=>x.CompanyId==companyId&&x.Active&&(x.Id==debitAccountId||x.Id==creditAccountId))!=2)throw new InvalidOperationException("Tài khoản mặc định không hợp lệ.");
        var d=await db.Defaults.SingleOrDefaultAsync(x=>x.CompanyId==companyId&&x.Operation==operation);if(d==null){d=new(){CompanyId=companyId,Operation=operation};db.Defaults.Add(d);}d.DebitAccountId=debitAccountId;d.CreditAccountId=creditAccountId;access.Audit("Save","DefaultPosting",operation,companyId);await db.SaveChangesAsync();return RedirectToAction(nameof(Index),new{companyId});
    }
    public async Task<IActionResult> Security()
    {
        access.RequireAdmin();ViewBag.Users=await users.Users.OrderBy(x=>x.UserName).ToListAsync();ViewBag.Roles=await roles.Roles.OrderBy(x=>x.Name).ToListAsync();ViewBag.Grants=await db.Grants.Include(x=>x.Role).Include(x=>x.Company).Include(x=>x.Branch).ToListAsync();ViewBag.Branches=await db.Branches.ToListAsync();ViewBag.UserRoles=await db.UserRoles.ToListAsync();return View();
    }
    [HttpPost] public async Task<IActionResult> CreateUser(string userName,string email,string displayName,string password,string role)
    {
        access.RequireAdmin();await using var tx=await documents.Begin();if(!await roles.RoleExistsAsync(role))throw new InvalidOperationException("Vai trò không tồn tại.");
        var u=new AppUser{UserName=userName,Email=email,DisplayName=displayName,EmailConfirmed=true};var result=await users.CreateAsync(u,password);if(!result.Succeeded)throw new InvalidOperationException(string.Join("; ",result.Errors.Select(x=>x.Description)));
        var add=await users.AddToRoleAsync(u,role);if(!add.Succeeded)throw new InvalidOperationException("Không thể cấp vai trò.");access.Audit("CreateUser","User",u.Id,null);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Security));
    }
    [HttpPost] public async Task<IActionResult> Role(string name)
    {access.RequireAdmin();var r=await roles.CreateAsync(new(name));if(!r.Succeeded)throw new InvalidOperationException("Vai trò trùng hoặc không hợp lệ.");access.Audit("CreateRole","Role",name,null);await db.SaveChangesAsync();return RedirectToAction(nameof(Security));}
    [HttpPost] public async Task<IActionResult> UserRole(string userId,string role,bool remove=false)
    {
        access.RequireAdmin();var u=await users.FindByIdAsync(userId)??throw new KeyNotFoundException();if(role=="SystemAdmin"&&remove)throw new InvalidOperationException("Không xóa vai trò quản trị qua chức năng này.");
        var r=remove?await users.RemoveFromRoleAsync(u,role):await users.AddToRoleAsync(u,role);if(!r.Succeeded)throw new InvalidOperationException("Không cập nhật được vai trò.");await users.UpdateSecurityStampAsync(u);access.Audit("UserRole","User",u.Id,null,null,role+(remove?" remove":" add"));await db.SaveChangesAsync();return RedirectToAction(nameof(Security));
    }
    [HttpPost] public async Task<IActionResult> ToggleUser(string userId)
    {
        access.RequireAdmin();var u=await users.FindByIdAsync(userId)??throw new KeyNotFoundException();if(u.Id==access.UserId||await users.IsInRoleAsync(u,"SystemAdmin"))throw new InvalidOperationException("Không thể vô hiệu hóa quản trị viên.");u.Active=!u.Active;await users.UpdateAsync(u);await users.UpdateSecurityStampAsync(u);access.Audit("ToggleActive","User",u.Id,null);await db.SaveChangesAsync();return RedirectToAction(nameof(Security));
    }
    [HttpPost] public async Task<IActionResult> Grant(string roleId,int companyId,int? branchId,string module,string action)
    {
        access.RequireAdmin();if(!Modules.Actions.Contains(action)||!(Modules.All.Any(m=>m.Key==module)||new[]{"*","Reports","Catalog","Settings","Budget","Integrations"}.Contains(module))||(branchId.HasValue&&!await db.Branches.AnyAsync(x=>x.CompanyId==companyId&&x.Id==branchId)))throw new InvalidOperationException("Quyền không hợp lệ.");
        db.Grants.Add(new(){RoleId=roleId,CompanyId=companyId,BranchId=branchId,Module=module,Action=action});access.Audit("Grant","Role",roleId,companyId,branchId,module+":"+action);await db.SaveChangesAsync();return RedirectToAction(nameof(Security));
    }
    [HttpPost] public async Task<IActionResult> Revoke(int id){access.RequireAdmin();var g=await db.Grants.SingleAsync(x=>x.Id==id);db.Grants.Remove(g);access.Audit("Revoke","Role",g.RoleId,g.CompanyId,g.BranchId,g.Module+":"+g.Action);await db.SaveChangesAsync();return RedirectToAction(nameof(Security));}
    public async Task<IActionResult> Audit(int companyId,int? branchId,int page=1)
    {await access.Require(companyId,branchId,"Settings","View");ViewData["CompanyId"]=companyId;ViewData["BranchId"]=branchId;ViewBag.Page=Math.Max(1,page);return View(await db.Audit.AsNoTracking().Where(x=>x.CompanyId==companyId&&(!branchId.HasValue||x.BranchId==branchId)).OrderByDescending(x=>x.Id).Skip((Math.Max(1,page)-1)*100).Take(100).ToListAsync());}
}
