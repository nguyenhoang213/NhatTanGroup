using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.Services;
namespace NhatTanAccounting.Controllers;
[Authorize]
public class ManagementController(AccountingDbContext db,AccessService access,AssetService assets,DocumentService documents) : Controller
{
    public async Task<IActionResult> Budget(int companyId,int? branchId)
    {
        await access.Require(companyId,branchId,"Budget","View");ViewData["CompanyId"]=companyId;ViewData["BranchId"]=branchId;
        ViewBag.CostItems=await db.Catalog.Where(x=>x.CompanyId==companyId&&x.Kind=="CostItem"&&x.Active&&(x.BranchId==null||x.BranchId==branchId)).ToListAsync();
        return View(await db.Budgets.AsNoTracking().Include(x=>x.CostItem).Include(x=>x.Branch).Where(x=>x.CompanyId==companyId&&(!branchId.HasValue||x.BranchId==branchId)).OrderByDescending(x=>x.Start).ToListAsync());
    }
    [HttpPost] public async Task<IActionResult> SaveBudget(int companyId,int? branchId,int costItemId,DateOnly start,DateOnly end,decimal amount)
    {
        await access.Require(companyId,branchId,"Budget","Create");if(start>end||amount<=0||decimal.Round(amount,4)!=amount||!await db.Catalog.AnyAsync(x=>x.Id==costItemId&&x.CompanyId==companyId&&x.Kind=="CostItem"&&x.Active&&(x.BranchId==null||x.BranchId==branchId)))throw new InvalidOperationException("Ngân sách không hợp lệ.");
        await using var tx=await documents.Begin();await db.LockCompany(companyId);
        if(await db.Budgets.AnyAsync(x=>x.CompanyId==companyId&&x.BranchId==branchId&&x.CostItemId==costItemId&&x.Start<=end&&x.End>=start))throw new InvalidOperationException("Ngân sách chồng lấn cùng phạm vi và khoản mục.");
        db.Budgets.Add(new(){CompanyId=companyId,BranchId=branchId,CostItemId=costItemId,Start=start,End=end,Amount=amount});access.Audit("Create","Budget",costItemId,companyId,branchId);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Budget),new{companyId,branchId});
    }
    [HttpPost] public async Task<IActionResult> DeleteBudget(int id)
    {var b=await db.Budgets.SingleAsync(x=>x.Id==id);await access.Require(b.CompanyId,b.BranchId,"Budget","Delete");db.Budgets.Remove(b);access.Audit("Delete","Budget",id,b.CompanyId,b.BranchId);await db.SaveChangesAsync();return RedirectToAction(nameof(Budget),new{companyId=b.CompanyId,branchId=b.BranchId});}
    public async Task<IActionResult> Assets(int companyId,int? branchId,bool tools=false)
    {
        await access.Require(companyId,branchId,tools?"Tools":"Assets","View");ViewData["CompanyId"]=companyId;ViewData["BranchId"]=branchId;ViewBag.Tools=tools;
        ViewBag.Branches=await access.Branches(companyId,tools?"Tools":"Assets");ViewBag.Accounts=await db.Accounts.Where(x=>x.CompanyId==companyId&&x.Active).OrderBy(x=>x.Code).ToListAsync();
        ViewBag.Allocations=await db.Allocations.AsNoTracking().Include(x=>x.Document).Where(x=>x.Asset.CompanyId==companyId&&x.Asset.IsTool==tools&&(!branchId.HasValue||x.Asset.BranchId==branchId)).OrderByDescending(x=>x.Month).Take(100).ToListAsync();
        return View(await db.Assets.AsNoTracking().Include(x=>x.Branch).Where(x=>x.CompanyId==companyId&&x.IsTool==tools&&(!branchId.HasValue||x.BranchId==branchId)).ToListAsync());
    }
    [HttpPost] public async Task<IActionResult> SaveAsset(int companyId,int branchId,string code,string name,bool isTool,DateOnly start,decimal cost,decimal residual,int months,int expenseAccountId,int accumulatedAccountId)
    {
        await access.Require(companyId,branchId,isTool?"Tools":"Assets","Create");
        if(string.IsNullOrWhiteSpace(code)||string.IsNullOrWhiteSpace(name)||cost<=0||residual<0||residual>=cost||months<1||months>1200||expenseAccountId==accumulatedAccountId||await db.Accounts.CountAsync(x=>x.CompanyId==companyId&&x.Active&&(x.Id==expenseAccountId||x.Id==accumulatedAccountId))!=2)throw new InvalidOperationException("Thông tin tài sản / phân bổ không hợp lệ.");
        db.Assets.Add(new(){CompanyId=companyId,BranchId=branchId,Code=code,Name=name,IsTool=isTool,Start=start,Cost=cost,Residual=residual,Months=months,ExpenseAccountId=expenseAccountId,AccumulatedAccountId=accumulatedAccountId});access.Audit("Create","Asset",code,companyId,branchId);await db.SaveChangesAsync();TempData["Success"]="Đã tạo hồ sơ. Lập chứng từ ghi tăng để ghi nhận nguyên giá vào sổ.";return RedirectToAction(nameof(Assets),new{companyId,branchId,tools=isTool});
    }
    [HttpPost] public async Task<IActionResult> Allocate(int id,DateOnly month){var d=await assets.Allocate(id,month);return RedirectToAction("Edit","Documents",new{id=d});}
    [HttpPost] public async Task<IActionResult> TransferAsset(int id,int branchId,string reason)
    {
        var a=await db.Assets.SingleAsync(x=>x.Id==id);var m=a.IsTool?"Tools":"Assets";await access.Require(a.CompanyId,a.BranchId,m,"Edit");await access.Require(a.CompanyId,branchId,m,"Edit");
        if(string.IsNullOrWhiteSpace(reason))throw new InvalidOperationException("Nhập lý do điều chuyển.");
        if(await db.Allocations.AnyAsync(x=>x.AssetId==id&&x.Document.Status!=DocumentStatus.Posted))throw new InvalidOperationException("Cần xử lý hết chứng từ phân bổ nháp trước khi điều chuyển.");
        var old=a.BranchId;a.BranchId=branchId;access.Audit("Transfer","Asset",id,a.CompanyId,branchId,$"{old} -> {branchId}: {reason}");await db.SaveChangesAsync();return RedirectToAction(nameof(Assets),new{companyId=a.CompanyId,branchId,tools=a.IsTool});
    }
    [HttpPost] public async Task<IActionResult> RetireAsset(int id,string reason)
    {
        var a=await db.Assets.SingleAsync(x=>x.Id==id);await access.Require(a.CompanyId,a.BranchId,a.IsTool?"Tools":"Assets","Edit");if(string.IsNullOrWhiteSpace(reason))throw new InvalidOperationException("Nhập lý do ngừng phân bổ.");a.Active=false;access.Audit("Retire","Asset",id,a.CompanyId,a.BranchId,reason);await db.SaveChangesAsync();TempData["Success"]="Đã ngừng phân bổ. Lập chứng từ ghi giảm / thanh lý để cập nhật sổ.";return RedirectToAction(nameof(Assets),new{companyId=a.CompanyId,branchId=a.BranchId,tools=a.IsTool});
    }
    public async Task<IActionResult> Bank(int companyId,int branchId)
    {
        await access.Require(companyId,branchId,"Bank","View");ViewData["CompanyId"]=companyId;ViewData["BranchId"]=branchId;
        ViewBag.Banks=await db.Catalog.Where(x=>x.CompanyId==companyId&&x.Kind=="Bank"&&x.Active&&(x.BranchId==null||x.BranchId==branchId)).ToListAsync();
        return View(await db.Statements.AsNoTracking().Include(x=>x.MatchedDocument).Where(x=>x.CompanyId==companyId&&x.BranchId==branchId).OrderByDescending(x=>x.Date).Take(500).ToListAsync());
    }
    public IActionResult BankTemplate()=>File(ExcelService.Workbook("SaoKe",["MaThamChieu","Ngay (yyyy-MM-dd)","SoTien (+thu/-chi)","DienGiai"],[new object?[]{"GD001",DateTime.Today.ToString("yyyy-MM-dd"),1000000,"Thu tiền"}]),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","MauSaoKe.xlsx");
    [HttpPost] public async Task<IActionResult> ImportBank(int companyId,int branchId,int bankId,IFormFile file)
    {
        await access.Require(companyId,branchId,"Bank","Create");if(!await db.Catalog.AnyAsync(x=>x.Id==bankId&&x.CompanyId==companyId&&x.Kind=="Bank"&&(x.BranchId==null||x.BranchId==branchId)))throw new InvalidOperationException("Tài khoản ngân hàng không hợp lệ.");
        using var wb=await ExcelService.Open(file);var ws=wb.Worksheet(1);if((ws.LastRowUsed()?.RowNumber()??0)>2001)throw new InvalidOperationException("Tối đa 2.000 dòng.");await using var tx=await documents.Begin();
        for(int row=2;row<=(ws.LastRowUsed()?.RowNumber()??1);row++)
        {
            var reference=ws.Cell(row,1).GetString().Trim();if(string.IsNullOrEmpty(reference)||reference.Length>150)throw new InvalidOperationException($"Dòng {row}: thiếu mã tham chiếu.");
            var date=ws.Cell(row,2).DataType==ClosedXML.Excel.XLDataType.DateTime?DateOnly.FromDateTime(ws.Cell(row,2).GetDateTime()):DateOnly.ParseExact(ws.Cell(row,2).GetString(),"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            var amount=ws.Cell(row,3).GetValue<decimal>();if(amount==0)throw new InvalidOperationException("Số tiền sao kê không được bằng 0.");
            if(await db.Statements.AnyAsync(x=>x.CompanyId==companyId&&x.BankId==bankId&&x.Reference==reference))continue;
            db.Statements.Add(new(){CompanyId=companyId,BranchId=branchId,BankId=bankId,Reference=reference,Date=date,Amount=amount,Description=ws.Cell(row,4).GetString()});
        }
        access.Audit("Import","BankStatement",bankId,companyId,branchId);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Bank),new{companyId,branchId});
    }
    [HttpPost] public async Task<IActionResult> MatchBank(long id,long documentId)
    {
        await using var tx=await documents.Begin();var s=await db.Statements.SingleAsync(x=>x.Id==id);await access.Require(s.CompanyId,s.BranchId,"Bank","Edit");var d=await documents.Get(documentId);
        if(s.CompanyId!=d.CompanyId||s.BranchId!=d.BranchId||d.Module!="Bank"||d.Status!=DocumentStatus.Posted||s.MatchedDocumentId.HasValue)throw new InvalidOperationException("Chứng từ phải đã ghi sổ, cùng cơ sở và phân hệ ngân hàng; sao kê chưa đối soát.");
        var value=await db.Ledger.Where(x=>x.DocumentId==documentId&&x.Account.Category=="Bank"&&x.FinancialAccountId==s.BankId).SumAsync(x=>x.Debit-x.Credit);
        if(value!=s.Amount)throw new InvalidOperationException("Số tiền thu / chi ngân hàng không khớp sao kê.");
        s.MatchedDocumentId=documentId;access.Audit("Reconcile","BankStatement",id,s.CompanyId,s.BranchId,$"Document {documentId}");await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return RedirectToAction(nameof(Bank),new{companyId=s.CompanyId,branchId=s.BranchId});
    }
    [HttpPost] public async Task<IActionResult> UnmatchBank(long id)
    {var s=await db.Statements.SingleAsync(x=>x.Id==id);await access.Require(s.CompanyId,s.BranchId,"Bank","Edit");s.MatchedDocumentId=null;access.Audit("Unreconcile","BankStatement",id,s.CompanyId,s.BranchId);await db.SaveChangesAsync();return RedirectToAction(nameof(Bank),new{companyId=s.CompanyId,branchId=s.BranchId});}
}
