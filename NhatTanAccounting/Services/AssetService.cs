using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Services;
public class AssetService(AccountingDbContext db,AccessService access,DocumentService documents)
{
    public async Task<long> Allocate(int id,DateOnly month)
    {
        var a=await db.Assets.SingleAsync(x=>x.Id==id);var module=a.IsTool?"Tools":"Assets";
        await access.Require(a.CompanyId,a.BranchId,module,"Create");
        month=new(month.Year,month.Month,1);await using var tx=await documents.Begin();await documents.CheckPeriod(a.CompanyId,month.AddMonths(1).AddDays(-1));
        if(!a.Active||month<new DateOnly(a.Start.Year,a.Start.Month,1)||month>=new DateOnly(a.Start.Year,a.Start.Month,1).AddMonths(a.Months))throw new InvalidOperationException("Tháng ngoài thời gian phân bổ hoặc tài sản ngừng hoạt động.");
        if(await db.Allocations.AnyAsync(x=>x.AssetId==id&&x.Month==month))throw new InvalidOperationException("Tháng này đã tạo chứng từ phân bổ.");
        var recognized=await db.Ledger.Where(x=>x.AssetId==a.Id&&x.Date<=month.AddMonths(1).AddDays(-1)&&x.Document.Status==DocumentStatus.Posted&&x.Document.Operation!="Depreciation"&&x.Document.Operation!="ToolAllocation"&&x.Account.Category=="Asset").SumAsync(x=>x.Debit-x.Credit);
        if(recognized<a.Cost)throw new InvalidOperationException("Chưa ghi sổ đủ nguyên giá theo hồ sơ. Chọn tài sản trên dòng chứng từ ghi tăng trước khi phân bổ.");
        var ordinal=(month.Year-a.Start.Year)*12+month.Month-a.Start.Month;
        var depreciable=a.Cost-a.Residual;var monthly=decimal.Round(depreciable/a.Months,4);
        var amount=ordinal==a.Months-1?depreciable-monthly*(a.Months-1):monthly;
        var d=await documents.Save(new(){CompanyId=a.CompanyId,BranchId=a.BranchId,Module=module,Operation=a.IsTool?"ToolAllocation":"Depreciation",Number=$"{(a.IsTool?"PB":"KH")}-{id}-{month:yyyyMM}",DocumentDate=month.AddMonths(1).AddDays(-1),PostingDate=month.AddMonths(1).AddDays(-1),Description=$"{(a.IsTool?"Phân bổ":"Khấu hao")} {a.Name} tháng {month:MM/yyyy}",Lines=[new(){Description=a.Name,DebitAccountId=a.ExpenseAccountId,CreditAccountId=a.AccumulatedAccountId,Amount=amount,BranchId=a.BranchId,AssetId=a.Id}]});
        db.Allocations.Add(new(){AssetId=id,Month=month,DocumentId=d.Id});access.Audit("AllocateDraft","Asset",id,a.CompanyId,a.BranchId);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return d.Id;
    }
}
