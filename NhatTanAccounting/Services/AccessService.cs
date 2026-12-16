using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;

namespace NhatTanAccounting.Services;
public class AccessService(AccountingDbContext db, IHttpContextAccessor http)
{
    public ClaimsPrincipal User => http.HttpContext?.User ?? new();
    public string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException("Bạn cần đăng nhập.");
    public bool Admin => User.IsInRole("SystemAdmin");
    public async Task<bool> Can(int company, int? branch, string module, string action)
    {
        if (User.Identity?.IsAuthenticated != true) return false;
        if (branch.HasValue && !await db.Branches.AnyAsync(x=>x.Id==branch && x.CompanyId==company)) return false;
        if (Admin) return true;
        var roles = await db.UserRoles.Where(x=>x.UserId==UserId).Select(x=>x.RoleId).ToListAsync();
        return await db.Grants.AnyAsync(x=>roles.Contains(x.RoleId) && x.CompanyId==company &&
            (x.BranchId==null || (branch!=null && x.BranchId==branch)) && (x.Module==module || x.Module=="*") && x.Action==action);
    }
    public async Task Require(int company, int? branch, string module, string action)
    { if (!await Can(company,branch,module,action)) throw new UnauthorizedAccessException("Bạn không có quyền thực hiện trong công ty / cơ sở này."); }
    public void RequireAdmin() { if (!Admin) throw new UnauthorizedAccessException("Chỉ quản trị hệ thống được thực hiện thao tác này."); }
    public void Audit(string action,string entity,object id,int? company,int? branch=null,string detail="") => db.Audit.Add(new AuditLog { UserId=UserId,Action=action,Entity=entity,EntityId=id.ToString()!,CompanyId=company,BranchId=branch,Detail=detail });
    public async Task<List<Company>> Companies()
    {
        if (Admin) return await db.Companies.AsNoTracking().OrderBy(x=>x.Code).ToListAsync();
        var roles=await db.UserRoles.Where(x=>x.UserId==UserId).Select(x=>x.RoleId).ToListAsync();
        return await db.Companies.AsNoTracking().Where(c=>db.Grants.Any(g=>roles.Contains(g.RoleId)&&g.CompanyId==c.Id&&g.Action=="View")).OrderBy(x=>x.Code).ToListAsync();
    }
    public async Task<List<Branch>> Branches(int company,string module="*",string action="View")
    {
        var result=new List<Branch>();
        foreach(var b in await db.Branches.AsNoTracking().Where(x=>x.CompanyId==company).OrderBy(x=>x.Code).ToListAsync())
            if(await Can(company,b.Id,module,action)) result.Add(b);
        return result;
    }
}
