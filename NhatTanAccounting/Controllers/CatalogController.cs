using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.Services;
namespace NhatTanAccounting.Controllers;
[Authorize]
public class CatalogController(AccountingDbContext db,AccessService access,DocumentService documents) : Controller
{
    public async Task<IActionResult> Index(int companyId,int? branchId,string kind="Customer",string? search=null,int page=1)
    {
        await access.Require(companyId,branchId,"Catalog","View");if(!Modules.Catalogs.ContainsKey(kind))throw new InvalidOperationException("Danh mục không hợp lệ.");
        var q=db.Catalog.AsNoTracking().Where(x=>x.CompanyId==companyId&&x.Kind==kind&&(!branchId.HasValue||x.BranchId==null||x.BranchId==branchId));
        if(!string.IsNullOrWhiteSpace(search))q=q.Where(x=>x.Code.Contains(search)||x.Name.Contains(search));
        ViewData["CompanyId"]=companyId;ViewData["BranchId"]=branchId;ViewBag.Kind=kind;ViewBag.Search=search;ViewBag.Count=await q.CountAsync();ViewBag.Page=Math.Max(1,page);
        return View(await q.OrderBy(x=>x.Code).Skip((Math.Max(1,page)-1)*30).Take(30).ToListAsync());
    }
    [HttpPost] public async Task<IActionResult> Save(int id,int companyId,int? branchId,string kind,string code,string name,string? details,bool active=true,string? version=null,bool quick=false)
    {
        await access.Require(companyId,branchId,"Catalog",id==0?"Create":"Edit");
        if(!Modules.Catalogs.ContainsKey(kind)||string.IsNullOrWhiteSpace(code)||code.Length>50||string.IsNullOrWhiteSpace(name)||name.Length>200||details?.Length>500)throw new InvalidOperationException("Mã, tên hoặc loại danh mục không hợp lệ.");
        await using var tx=await documents.Begin();
        await db.LockCompany(companyId);
        var item=id==0?new CatalogItem{CompanyId=companyId,BranchId=branchId,Kind=kind}:await db.Catalog.SingleAsync(x=>x.Id==id&&x.CompanyId==companyId&&x.Kind==kind);
        if(id!=0){await access.Require(companyId,item.BranchId,"Catalog","Edit");if(version!=Convert.ToBase64String(item.RowVersion))throw new DbUpdateConcurrencyException("Danh mục đã thay đổi.");if(item.BranchId!=branchId)throw new InvalidOperationException("Không được đổi phạm vi danh mục.");}
        item.Code=code.Trim();item.Name=name.Trim();item.Details=details??"";item.Active=active;if(id==0)db.Catalog.Add(item);
        access.Audit(id==0?"Create":"Edit","Catalog",code,companyId,branchId,kind);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();
        if(quick)return Json(new{item.Id,item.Code,item.Name,item.Kind});TempData["Success"]="Đã lưu danh mục.";return RedirectToAction(nameof(Index),new{companyId,branchId,kind});
    }
    [HttpPost] public async Task<IActionResult> Delete(int id)
    {
        var i=await db.Catalog.SingleAsync(x=>x.Id==id);await access.Require(i.CompanyId,i.BranchId,"Catalog","Delete");
        if(await db.Documents.AnyAsync(x=>x.PartyId==id)||await db.DocumentLines.AnyAsync(x=>x.CostItemId==id||x.ItemId==id||x.WarehouseId==id||x.DepartmentId==id||x.DebitFundId==id||x.CreditFundId==id)||await db.Budgets.AnyAsync(x=>x.CostItemId==id)||await db.Mappings.AnyAsync(x=>x.LocalId==id&&x.Kind!="Account"&&x.Kind!="Branch")||await db.Statements.AnyAsync(x=>x.BankId==id))throw new InvalidOperationException("Danh mục đã sử dụng. Hãy ngừng hoạt động.");
        db.Catalog.Remove(i);access.Audit("Delete","Catalog",id,i.CompanyId,i.BranchId);await db.SaveChangesAsync();return RedirectToAction(nameof(Index),new{companyId=i.CompanyId,branchId=i.BranchId,kind=i.Kind});
    }
    public async Task<IActionResult> Export(int companyId,int? branchId,string kind="Customer")
    {
        await access.Require(companyId,branchId,"Catalog","Export");var list=await db.Catalog.AsNoTracking().Where(x=>x.CompanyId==companyId&&x.Kind==kind&&(!branchId.HasValue||x.BranchId==null||x.BranchId==branchId)).OrderBy(x=>x.Code).ToListAsync();
        access.Audit("Export","Catalog",kind,companyId,branchId);await db.SaveChangesAsync();return File(ExcelService.Workbook("DanhMuc",["Ma","Ten","ChiTiet","HoatDong"],list.Select(x=>new object?[]{x.Code,x.Name,x.Details,x.Active?1:0})),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","DanhMuc.xlsx");
    }
    [HttpPost] public async Task<IActionResult> Import(int companyId,int? branchId,string kind,IFormFile file)
    {
        await access.Require(companyId,branchId,"Catalog","Create");if(!Modules.Catalogs.ContainsKey(kind))throw new InvalidOperationException("Danh mục không hợp lệ.");
        using var wb=await ExcelService.Open(file);var ws=wb.Worksheet(1);if((ws.LastRowUsed()?.RowNumber()??0)>2001)throw new InvalidOperationException("Tối đa 2.000 dòng.");
        await using var tx=await documents.Begin();await db.LockCompany(companyId);
        for(int r=2;r<=(ws.LastRowUsed()?.RowNumber()??1);r++)
        {var code=ws.Cell(r,1).GetString().Trim();var name=ws.Cell(r,2).GetString().Trim();if(code.Length==0||code.Length>50||name.Length==0||name.Length>200)throw new InvalidOperationException($"Dòng {r}: mã / tên không hợp lệ.");db.Catalog.Add(new(){CompanyId=companyId,BranchId=branchId,Kind=kind,Code=code,Name=name,Details=ws.Cell(r,3).GetString(),Active=true});}
        access.Audit("Import","Catalog",kind,companyId,branchId);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Index),new{companyId,branchId,kind});
    }
}
