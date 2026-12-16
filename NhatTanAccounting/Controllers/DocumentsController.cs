using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.Services;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Controllers;
[Authorize]
public class DocumentsController(AccountingDbContext db,DocumentService service,AccessService access) : Controller
{
    public async Task<IActionResult> Index(int companyId,int? branchId,string module="General",string? search=null,DocumentStatus? status=null,int page=1)
    {
        Modules.Get(module);await access.Require(companyId,branchId,module,"View");page=Math.Max(1,page);
        var q=db.Documents.AsNoTracking().Where(x=>x.CompanyId==companyId&&x.Module==module&&(!branchId.HasValue||x.BranchId==branchId));
        if(!string.IsNullOrWhiteSpace(search))q=q.Where(x=>x.Number.Contains(search)||x.Description.Contains(search));
        if(status.HasValue)q=q.Where(x=>x.Status==status);
        ViewBag.Count=await q.CountAsync();ViewBag.Page=page;ViewBag.Search=search;ViewBag.Status=status;ViewBag.Module=module;ViewData["CompanyId"]=companyId;ViewData["BranchId"]=branchId;
        return View(await q.Include(x=>x.Branch).Include(x=>x.Party).OrderByDescending(x=>x.PostingDate).ThenByDescending(x=>x.Id).Skip((page-1)*30).Take(30).ToListAsync());
    }
    private async Task Lookups(DocumentForm f)
    {
        ViewData["CompanyId"]=f.CompanyId;ViewData["BranchId"]=f.BranchId;
        ViewBag.Branches=await access.Branches(f.CompanyId,f.Module,f.Id==0?"Create":"View");
        ViewBag.Accounts=await db.Accounts.AsNoTracking().Where(x=>x.CompanyId==f.CompanyId&&x.Active&&!db.Accounts.Any(a=>a.ParentId==x.Id)).OrderBy(x=>x.Code).ToListAsync();
        ViewBag.Catalog=await db.Catalog.AsNoTracking().Where(x=>x.CompanyId==f.CompanyId&&x.Active&&(x.BranchId==null||x.BranchId==f.BranchId)).OrderBy(x=>x.Code).ToListAsync();
        ViewBag.Assets=await db.Assets.AsNoTracking().Where(x=>x.CompanyId==f.CompanyId&&x.BranchId==f.BranchId).OrderBy(x=>x.Code).ToListAsync(); ViewBag.Companies=await access.Companies(); ViewBag.ApprovalRequired=await db.Companies.Where(x=>x.Id==f.CompanyId).Select(x=>x.ApprovalRequired).SingleAsync();
        ViewBag.Attachments=f.Id==0?[]:await db.Attachments.Where(x=>x.DocumentId==f.Id).Select(x=>new Attachment{Id=x.Id,FileName=x.FileName}).ToListAsync();
    }
    public async Task<IActionResult> Create(int companyId,int branchId,string module="General",string? operation=null)
    {
        var mod=Modules.Get(module);await access.Require(companyId,branchId,module,"Create");
        operation??=mod.Operations[0].Key;
        var defaults=await db.Defaults.SingleOrDefaultAsync(x=>x.CompanyId==companyId&&x.Operation==operation);
        var f=new DocumentForm{CompanyId=companyId,BranchId=branchId,Module=module,Operation=operation,Number=module[..Math.Min(3,module.Length)].ToUpper()+"-"+DateTime.Now.ToString("yyMMddHHmmssfff"),Lines=[new(){BranchId=branchId,DebitAccountId=defaults?.DebitAccountId??0,CreditAccountId=defaults?.CreditAccountId??0}]};
        await Lookups(f);return View("Edit",f);
    }
    public async Task<IActionResult> Edit(long id)
    {
        var d=await service.Get(id);
        var f=new DocumentForm{Id=d.Id,CompanyId=d.CompanyId,BranchId=d.BranchId,Number=d.Number,Module=d.Module,Operation=d.Operation,DocumentDate=d.DocumentDate,PostingDate=d.PostingDate,DueDate=d.DueDate,PartyId=d.PartyId,Description=d.Description,CounterpartyCompanyId=d.CounterpartyCompanyId,InternalReference=d.InternalReference,Status=d.Status,Version=Convert.ToBase64String(d.RowVersion),Lines=d.Lines.OrderBy(x=>x.Position).Select(l=>new LineForm{Description=l.Description,DebitAccountId=l.DebitAccountId,CreditAccountId=l.CreditAccountId,Amount=l.Amount,BranchId=l.BranchId,CostItemId=l.CostItemId,ItemId=l.ItemId,WarehouseId=l.WarehouseId,Quantity=l.Quantity,SettlesDocumentId=l.SettlesDocumentId,DebitFundId=l.DebitFundId,CreditFundId=l.CreditFundId,DepartmentId=l.DepartmentId,AssetId=l.AssetId}).ToList()};
        await Lookups(f);return View(f);
    }
    [HttpPost] public async Task<IActionResult> Save(DocumentForm f,string intent="Save")
    {
        await access.Require(f.CompanyId,f.BranchId,f.Module,f.Id==0?"Create":"Edit");
        if(ModelState.IsValid)
        {
            try {var d=await service.Save(f);TempData["Success"]="Đã lưu chứng từ nháp.";return intent=="SaveNew"?RedirectToAction(nameof(Create),new{companyId=d.CompanyId,branchId=d.BranchId,module=d.Module,operation=d.Operation}):RedirectToAction(nameof(Edit),new{id=d.Id});}
            catch(Exception e) when(e is InvalidOperationException or DbUpdateConcurrencyException or DbUpdateException){ModelState.AddModelError("",e is DbUpdateException?"Mã trùng hoặc dữ liệu liên kết không hợp lệ.":e.Message);db.ChangeTracker.Clear();}
        }
        await Lookups(f);return View("Edit",f);
    }
    [HttpPost] public async Task<IActionResult> Transition(long id,string command,string version)
    {
        var d=await service.Get(id);var c=d.CompanyId;var b=d.BranchId;var m=d.Module;
        await service.Transition(id,command,version);TempData["Success"]="Đã cập nhật trạng thái chứng từ.";
        return command=="Delete"?RedirectToAction(nameof(Index),new{companyId=c,branchId=b,module=m}):RedirectToAction(nameof(Edit),new{id});
    }
    [HttpPost] public async Task<IActionResult> Reverse(long id,DateOnly date,string number,string version){var d=await service.Reverse(id,date,number,version);return RedirectToAction(nameof(Edit),new{id=d.Id});}
    [HttpPost] public async Task<IActionResult> Closing(int companyId,int branchId,DateOnly from,DateOnly to,string number){var id=await service.ClosingDraft(companyId,branchId,from,to,number);return RedirectToAction(nameof(Edit),new{id});}
    public async Task<IActionResult> Attachment(long id)
    {
        var a=await db.Attachments.SingleOrDefaultAsync(x=>x.Id==id)??throw new KeyNotFoundException();await service.Get(a.DocumentId);
        return File(a.Content,"application/octet-stream",a.FileName);
    }
    public async Task<IActionResult> Export(int companyId,int? branchId,string module="General")
    {
        await access.Require(companyId,branchId,module,"Export");
        var lines=await db.DocumentLines.AsNoTracking().Where(x=>x.Document.CompanyId==companyId&&x.Document.Module==module&&(!branchId.HasValue||x.BranchId==branchId)).Include(x=>x.Document).Include(x=>x.DebitAccount).Include(x=>x.CreditAccount).OrderBy(x=>x.DocumentId).ThenBy(x=>x.Position).Take(10000).ToListAsync();
        access.Audit("Export","Documents",module,companyId,branchId);await db.SaveChangesAsync();
        return File(ExcelService.Workbook("ChungTu",["Số CT","Ngày HT","Diễn giải","TK Nợ","TK Có","Số tiền","Trạng thái"],lines.Select(x=>new object?[]{x.Document.Number,x.Document.PostingDate,x.Description,x.DebitAccount.Code,x.CreditAccount.Code,x.Amount,x.Document.Status})),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","ChungTu.xlsx");
    }
    public IActionResult Template()=>File(ExcelService.Workbook("NhapChungTu",["DienGiai","TKNo","TKCo","SoTien","MaKhoanMuc","MaHang","MaKho","SoLuong"],[new object?[]{"Chi phí văn phòng","642","111",100000,"VP",null,null,0}]),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","MauChungTu.xlsx");
    [HttpPost] public async Task<IActionResult> Import(int companyId,int branchId,string module,string operation,string number,DateOnly date,int? partyId,IFormFile file)
    {
        await access.Require(companyId,branchId,module,"Create");using var wb=await ExcelService.Open(file);var ws=wb.Worksheet(1);
        if((ws.LastRowUsed()?.RowNumber()??0)>501)throw new InvalidOperationException("Tối đa 500 dòng.");
        var accounts=await db.Accounts.Where(x=>x.CompanyId==companyId).ToDictionaryAsync(x=>x.Code,x=>x.Id);
        var cats=await db.Catalog.Where(x=>x.CompanyId==companyId&&x.Active).ToListAsync();
        int? Cat(int row,int col,string kind){var code=ws.Cell(row,col).GetString().Trim();return code==""?null:cats.SingleOrDefault(x=>x.Kind==kind&&x.Code==code)?.Id??throw new InvalidOperationException($"Dòng {row}: không tìm thấy {code}.");}
        var f=new DocumentForm{CompanyId=companyId,BranchId=branchId,Module=module,Operation=operation,Number=number,DocumentDate=date,PostingDate=date,PartyId=partyId,Description="Nhập từ Excel",Lines=[]};
        for(int row=2;row<=(ws.LastRowUsed()?.RowNumber()??1);row++)
        {
            if(!accounts.TryGetValue(ws.Cell(row,2).GetString().Trim(),out var debit)||!accounts.TryGetValue(ws.Cell(row,3).GetString().Trim(),out var credit))throw new InvalidOperationException($"Dòng {row}: tài khoản không hợp lệ.");
            f.Lines.Add(new(){Description=ws.Cell(row,1).GetString(),DebitAccountId=debit,CreditAccountId=credit,Amount=ws.Cell(row,4).GetValue<decimal>(),BranchId=branchId,CostItemId=Cat(row,5,"CostItem"),ItemId=Cat(row,6,"Item"),WarehouseId=Cat(row,7,"Warehouse"),Quantity=ws.Cell(row,8).IsEmpty()?0:ws.Cell(row,8).GetValue<decimal>()});
        }
        var d=await service.Save(f);return RedirectToAction(nameof(Edit),new{id=d.Id});
    }
}
