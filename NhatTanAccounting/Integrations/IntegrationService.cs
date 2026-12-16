using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.Services;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Integrations;
public record SourceLine(string DebitCode,string CreditCode,decimal Amount,string Description,string? CostCode=null);
public record SourceDocument(string Reference,string BranchCode,string? PartyCode,DateOnly Date,string Description,List<SourceLine> Lines);
public interface IAccountingSource
{
    string Provider { get; }
    Task<IReadOnlyList<SourceDocument>> ReadApprovedAsync(CancellationToken cancellationToken);
}
// Real adapters must implement authentication, timeout, paging and external approval verification.
public class UnconfiguredSource(string provider) : IAccountingSource
{
    public string Provider => provider;
    public Task<IReadOnlyList<SourceDocument>> ReadApprovedAsync(CancellationToken ct) => throw new NotSupportedException($"{Provider}: chưa cấu hình API thật. Không có kết nối được thực hiện.");
}
public class IntegrationService(AccountingDbContext db,AccessService access,DocumentService documents)
{
    public static readonly string[] Providers=["HRM","Revenue","Goods","PMS","Bank"];
    public async Task<long> Receive(int company,string provider,SourceDocument source)
    {
        await access.Require(company,null,"Integrations","Create");
        if(source==null||source.Lines==null||source.Lines.Count==0||source.Lines.Count>500||source.Lines.Any(x=>x==null)||source.Date==default||!Providers.Contains(provider)||string.IsNullOrWhiteSpace(source.Reference)||source.Reference.Length>150) throw new InvalidOperationException("Nguồn, ngày, dòng dữ liệu hoặc mã tham chiếu không hợp lệ.");
        var existing=await db.Receipts.SingleOrDefaultAsync(x=>x.CompanyId==company&&x.Provider==provider&&x.SourceReference==source.Reference);
        if(existing!=null)return existing.DocumentId;
        await using var tx=await documents.Begin();
        await documents.CheckPeriod(company,source.Date);
        existing=await db.Receipts.SingleOrDefaultAsync(x=>x.CompanyId==company&&x.Provider==provider&&x.SourceReference==source.Reference);
        if(existing!=null) {if(tx!=null)await tx.CommitAsync();return existing.DocumentId;}
        async Task<int> Map(string kind,string code)
        {return (await db.Mappings.SingleOrDefaultAsync(x=>x.CompanyId==company&&x.Provider==provider&&x.Kind==kind&&x.SourceCode==code))?.LocalId??throw new InvalidOperationException($"Thiếu ánh xạ {kind}: {code}");}
        var branch=await Map("Branch",source.BranchCode);var party=source.PartyCode==null?(int?)null:await Map("Party",source.PartyCode);
        var module=provider=="HRM"?"Payroll":provider is "Revenue" or "PMS"?"Sales":provider=="Goods"?"Inventory":"Bank";
        var operation=module=="Payroll"?"PayrollAccrual":module=="Sales"?"Sale":module=="Inventory"?"StockIn":"BankReceipt";
        var f=new DocumentForm{CompanyId=company,BranchId=branch,Number="SYNC-"+Guid.NewGuid().ToString("N")[..20],Module=module,Operation=operation,DocumentDate=source.Date,PostingDate=source.Date,PartyId=party,Description=source.Description,Lines=[]};
        foreach(var l in source.Lines)f.Lines.Add(new(){DebitAccountId=await Map("Account",l.DebitCode),CreditAccountId=await Map("Account",l.CreditCode),Amount=l.Amount,Description=l.Description,BranchId=branch,CostItemId=l.CostCode==null?null:await Map("CostItem",l.CostCode)});
        var d=await documents.Save(f);db.Receipts.Add(new(){CompanyId=company,Provider=provider,SourceReference=source.Reference,DocumentId=d.Id});
        db.SyncLogs.Add(new(){CompanyId=company,Provider=provider,SourceReference=source.Reference,Success=true,Message=$"Đã tạo nháp {d.Number}; chưa ghi sổ. Dữ liệu tiếp nhận, không xác nhận kết nối API thật."});
        access.Audit("Receive","Integration",source.Reference,company,null,provider);await db.SaveChangesAsync();if(tx!=null)await tx.CommitAsync();return d.Id;
    }
}
