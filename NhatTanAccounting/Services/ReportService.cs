using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Data;
using NhatTanAccounting.Models;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Services;
public class ReportService(AccountingDbContext db,AccessService access)
{
    public async Task<IQueryable<LedgerEntry>> Query(ReportFilter f,string action="View")
    {
        if(f.From>f.To) throw new InvalidOperationException("Ngày bắt đầu phải trước ngày kết thúc.");
        List<int> companies;
        if(f.Group)
        {
            companies=(await access.Companies()).Select(x=>x.Id).ToList();
            foreach(var id in companies) await access.Require(id,null,"Reports",action);
            if(f.BranchId.HasValue) throw new InvalidOperationException("Báo cáo tập đoàn không chọn cơ sở.");
        }
        else {await access.Require(f.CompanyId,f.BranchId,"Reports",action);companies=[f.CompanyId];}
        var q=db.Ledger.AsNoTracking().Where(x=>companies.Contains(x.CompanyId)&&x.Date<=f.To&&x.Document.Status==DocumentStatus.Posted);
        if(f.BranchId.HasValue) q=q.Where(x=>x.BranchId==f.BranchId);
        if(f.FinancialAccountId.HasValue)
        {
            if(!await db.Catalog.AnyAsync(x=>x.Id==f.FinancialAccountId&&companies.Contains(x.CompanyId)&&(x.Kind=="CashFund"||x.Kind=="Bank")&&(!f.BranchId.HasValue||x.BranchId==null||x.BranchId==f.BranchId)))throw new InvalidOperationException("Quỹ / ngân hàng không thuộc phạm vi báo cáo.");
            q=q.Where(x=>x.FinancialAccountId==f.FinancialAccountId);
        }
        if(f.AccountId.HasValue)q=q.Where(x=>x.AccountId==f.AccountId);
        if(f.Group && f.EliminateInternal)
        {
            var docs=await db.Documents.AsNoTracking().Where(d=>companies.Contains(d.CompanyId)&&d.Status==DocumentStatus.Posted&&d.CounterpartyCompanyId!=null&&d.InternalReference!=null&&d.PostingDate<=f.To).Select(d=>new{d.Id,d.CompanyId,d.CounterpartyCompanyId,d.InternalReference,d.PostingDate,Total=d.Lines.Sum(l=>l.Amount)}).ToListAsync();
            // Only eliminate a matched reciprocal pair in the same posting date. Unmatched records remain visible.
            var excluded=docs.Where(d=>d.CompanyId!=d.CounterpartyCompanyId&&docs.Count(o=>o.CompanyId==d.CounterpartyCompanyId&&o.CounterpartyCompanyId==d.CompanyId&&o.InternalReference==d.InternalReference&&o.PostingDate==d.PostingDate&&o.Total==d.Total)==1&&docs.Count(o=>o.CompanyId==d.CompanyId&&o.CounterpartyCompanyId==d.CounterpartyCompanyId&&o.InternalReference==d.InternalReference&&o.PostingDate==d.PostingDate&&o.Total==d.Total)==1).Select(d=>d.Id).ToList();
            q=q.Where(x=>!excluded.Contains(x.DocumentId));
        }
        return q;
    }
    public async Task<ReportPage> Build(ReportFilter f,string action="View")
    {
        var q=await Query(f,action);var current=q.Where(x=>x.Date>=f.From);
        var rows=await q.GroupBy(x=>new{x.Account.Code,x.Account.Name,x.Account.Category}).Select(g=>new{g.Key.Code,g.Key.Name,g.Key.Category,Opening=g.Sum(x=>x.Date<f.From?x.Debit-x.Credit:0),Debit=g.Sum(x=>x.Date>=f.From?x.Debit:0),Credit=g.Sum(x=>x.Date>=f.From?x.Credit:0),Balance=g.Sum(x=>x.Debit-x.Credit)}).OrderBy(x=>x.Code).ToListAsync();
        var result=new ReportPage{Filter=f,Trial=rows.Select(x=>new TrialRow(x.Code,x.Name,x.Category,x.Opening,x.Debit,x.Credit,x.Balance)).ToList()};
        result.Metrics=await MetricsQuery(q,f.From);
        var duration=f.To.DayNumber-f.From.DayNumber+1;
        var prev=await Query(new(){CompanyId=f.CompanyId,BranchId=f.BranchId,From=f.From.AddDays(-duration),To=f.From.AddDays(-1),Group=f.Group,EliminateInternal=f.EliminateInternal,FinancialAccountId=f.FinancialAccountId,AccountId=f.AccountId},action);
        result.Previous=await MetricsQuery(prev,f.From.AddDays(-duration));
        var prior=await Query(new(){CompanyId=f.CompanyId,BranchId=f.BranchId,From=f.From.AddYears(-1),To=f.To.AddYears(-1),Group=f.Group,EliminateInternal=f.EliminateInternal,FinancialAccountId=f.FinancialAccountId,AccountId=f.AccountId},action);
        result.PriorYear=await MetricsQuery(prior,f.From.AddYears(-1));
        var activity=current.Where(x=>x.Document.Operation!="Closing"&&x.Document.Operation!="Opening");
        var timeline=await activity.GroupBy(x=>new{x.Date.Year,x.Date.Month}).Select(g=>new{g.Key.Year,g.Key.Month,Revenue=g.Sum(x=>x.Account.Category=="Revenue"?x.Credit-x.Debit:0),Expense=g.Sum(x=>x.Account.Category=="Expense"?x.Debit-x.Credit:0)}).OrderBy(x=>x.Year).ThenBy(x=>x.Month).ToListAsync();
        result.Timeline=timeline.Select(x=>new ChartPoint($"{x.Month:00}/{x.Year}",x.Revenue,x.Expense,x.Revenue-x.Expense)).ToList();
        result.BranchComparison=await activity.GroupBy(x=>new{x.Document.Company.Name,x.BranchId}).Select(g=>new Metric(g.Key.Name+" / "+g.Key.BranchId,g.Sum(x=>x.Account.Category=="Revenue"?x.Credit-x.Debit:x.Account.Category=="Expense"?x.Credit-x.Debit:0))).ToListAsync();
        result.ExpenseStructure=await activity.Where(x=>x.Account.Category=="Expense").GroupBy(x=>x.Account.Name).Select(g=>new Metric(g.Key,g.Sum(x=>x.Debit-x.Credit))).ToListAsync();
        result.CashFlow=await current.Where(x=>x.Account.Category=="Cash"||x.Account.Category=="Bank").GroupBy(x=>new{x.Date.Year,x.Date.Month}).OrderBy(g=>g.Key.Year).ThenBy(g=>g.Key.Month).Select(g=>new Metric(g.Key.Month+"/"+g.Key.Year,g.Sum(x=>x.Debit-x.Credit))).ToListAsync();
        if(f.Kind=="Journal"||f.Kind=="Ledger"||f.Kind=="Cash"||f.Kind=="Bank")
        {
            var detail=current;
            if(f.Kind=="Cash"||f.Kind=="Bank")detail=detail.Where(x=>x.Account.Category==f.Kind);
            result.Entries=await detail.Include(x=>x.Account).Include(x=>x.Document).OrderBy(x=>x.Date).ThenBy(x=>x.Id).Take(2000).ToListAsync();
            if(f.Kind=="Cash"||f.Kind=="Bank")result.FinancialBalances=await q.Where(x=>x.Account.Category==f.Kind).GroupBy(x=>x.FinancialAccountId).Select(g=>new Metric(db.Catalog.Where(c=>c.Id==g.Key).Select(c=>c.Name).FirstOrDefault()??"Chưa phân quỹ",g.Sum(x=>x.Debit-x.Credit))).ToListAsync();
        }
        if(f.Kind=="Debt"||f.Kind=="Dashboard")result.Debts=await Debt(q,f.To);
        if(f.Kind=="Stock")
        {
            var docIds=q.Select(x=>x.DocumentId);
            var stock=db.Stock.AsNoTracking().Where(x=>docIds.Contains(x.DocumentId));
            result.Stock=await stock.GroupBy(x=>new{x.ItemId,x.WarehouseId}).Select(g=>new StockRow(db.Catalog.Where(c=>c.Id==g.Key.ItemId).Select(c=>c.Name).First(),db.Catalog.Where(c=>c.Id==g.Key.WarehouseId).Select(c=>c.Name).First(),g.Sum(x=>x.Date<f.From?x.Quantity:0),g.Sum(x=>x.Date>=f.From&&x.Quantity>0?x.Quantity:0),g.Sum(x=>x.Date>=f.From&&x.Quantity<0?-x.Quantity:0),g.Sum(x=>x.Quantity),g.Sum(x=>x.Value))).ToListAsync();
        }
        if(f.Kind=="Budget"||f.Kind=="Dashboard")
        {
            var companies=await q.Select(x=>x.CompanyId).Distinct().ToListAsync();
            if(!f.Group&&!companies.Contains(f.CompanyId)) companies.Add(f.CompanyId);
            var budgets=await db.Budgets.AsNoTracking().Include(x=>x.CostItem).Include(x=>x.Branch).Where(x=>companies.Contains(x.CompanyId)&&(!f.BranchId.HasValue||x.BranchId==f.BranchId)&&x.Start>=f.From&&x.End<=f.To).ToListAsync();
            foreach(var b in budgets)result.Budgets.Add(new(b.CostItem.Name,b.Branch?.Name??"Toàn công ty",b.Amount,await q.Where(x=>x.CompanyId==b.CompanyId&&(b.BranchId==null||x.BranchId==b.BranchId)&&x.CostItemId==b.CostItemId&&x.Date>=b.Start&&x.Date<=b.End&&x.Account.Category=="Expense"&&x.Document.Operation!="Closing"&&x.Document.Operation!="Opening").SumAsync(x=>x.Debit-x.Credit)));
        }
        if(f.Kind=="Assets")
        {
            var companies=f.Group?(await access.Companies()).Select(x=>x.Id).ToList():[f.CompanyId];
            foreach(var a in await db.Assets.AsNoTracking().Where(x=>companies.Contains(x.CompanyId)&&(!f.BranchId.HasValue||x.BranchId==f.BranchId)).ToListAsync())
            {var cost=await q.Where(x=>x.AssetId==a.Id&&x.Account.Category=="Asset"&&x.Document.Operation!="ToolAllocation").SumAsync(x=>x.Debit-x.Credit);var accum=a.IsTool?await q.Where(x=>x.AssetId==a.Id&&x.AccountId==a.AccumulatedAccountId&&x.Document.Operation=="ToolAllocation").SumAsync(x=>x.Credit-x.Debit):await q.Where(x=>x.AssetId==a.Id&&x.AccountId==a.AccumulatedAccountId).SumAsync(x=>x.Credit-x.Debit);result.Assets.Add(new(a.Code,a.Name,cost,accum,cost-accum));}
        }
        return result;
    }
    private static List<Metric> Metrics(List<TrialRow> t)
    {
        decimal Rev=t.Where(x=>x.Category=="Revenue").Sum(x=>x.Credit-x.Debit), Exp=t.Where(x=>x.Category=="Expense").Sum(x=>x.Debit-x.Credit);
        return [new("Doanh thu",Rev),new("Chi phí",Exp),new("Lợi nhuận",Rev-Exp),new("Tiền mặt",t.Where(x=>x.Category=="Cash").Sum(x=>x.Balance)),new("Ngân hàng",t.Where(x=>x.Category=="Bank").Sum(x=>x.Balance)),new("Phải thu",t.Where(x=>x.Category=="Receivable").Sum(x=>x.Balance)),new("Phải trả",-t.Where(x=>x.Category=="Payable").Sum(x=>x.Balance)),new("Tồn kho",t.Where(x=>x.Category=="Inventory").Sum(x=>x.Balance))];
    }
    private async Task<List<Metric>> MetricsQuery(IQueryable<LedgerEntry> q,DateOnly from)
    {
        var rows=await q.GroupBy(x=>x.Account.Category).Select(g=>new{Category=g.Key,Debit=g.Sum(x=>x.Date>=from&&x.Document.Operation!="Closing"&&x.Document.Operation!="Opening"?x.Debit:0),Credit=g.Sum(x=>x.Date>=from&&x.Document.Operation!="Closing"&&x.Document.Operation!="Opening"?x.Credit:0),Balance=g.Sum(x=>x.Debit-x.Credit)}).ToListAsync();
        return Metrics(rows.Select(x=>new TrialRow("","",x.Category,0,x.Debit,x.Credit,x.Balance)).ToList());
    }
    private async Task<List<DebtRow>> Debt(IQueryable<LedgerEntry> q,DateOnly to)
    {
        
        var entries=await q.Where(x=>x.Account.Category=="Receivable"||x.Account.Category=="Payable"||x.Account.Category=="Advance").Include(x=>x.Document).ThenInclude(x=>x.Party).Include(x=>x.Account).Include(x=>x.DocumentLine).ToListAsync();
        return entries.Where(x=>x.DocumentLine.SettlesDocumentId==null).GroupBy(x=>new{x.DocumentId,x.AccountId}).Select(g=>{
            var e=g.First();var sign=e.Account.Category=="Payable"?-1m:1m;
            var amount=sign*(g.Sum(x=>x.Debit-x.Credit)+entries.Where(x=>x.DocumentLine.SettlesDocumentId==e.DocumentId&&x.AccountId==e.AccountId).Sum(x=>x.Debit-x.Credit));
            return new DebtRow(e.DocumentId,e.Document.Number,e.Document.Party?.Name??"Chưa gán đối tượng",e.Account.Code,e.Document.DueDate,amount,e.Document.DueDate.HasValue?Math.Max(0,to.DayNumber-e.Document.DueDate.Value.DayNumber):0);
        }).Where(x=>x.Outstanding!=0).ToList();
    }
}
