using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public record SalesRow(int Key, long Quantity, decimal Face, decimal Revenue, decimal Cost, decimal EarnedCommission = 0, decimal CustomerCommission = 0);
public record StockRow(int ProductId, string Carrier, int Face, long In, long Out, long Quantity,
    decimal Value, long Threshold, DateOnly? Oldest, bool CarrierActive);
public record Totals(long Quantity, decimal Face, decimal Revenue, decimal Cost, decimal EarnedCommission = 0, decimal CustomerCommission = 0)
{
    public decimal Profit => Money.Round(Revenue - Cost);
    public decimal FinalProfit => Money.Round(Profit + EarnedCommission - CustomerCommission);
    public decimal Discount => Face == 0 ? 0 : (Face - Revenue) / Face * 100;
    public static Totals From(IEnumerable<SalesRow> rows) => new(rows.Sum(x => x.Quantity), rows.Sum(x => x.Face),
        Money.Round(rows.Sum(x => x.Revenue)), Money.Round(rows.Sum(x => x.Cost)),
        Money.Round(rows.Sum(x => x.EarnedCommission)), Money.Round(rows.Sum(x => x.CustomerCommission)));
}
public record ReportLine(string Name, Totals Current, Totals Previous, Totals LastYear);
public record ReportData(DateOnly From, DateOnly To, int? Company, string Group, bool Cost, bool Profit,
    Totals Current, Totals Previous, Totals LastYear, List<ReportLine> Rows, decimal StockValue, long StockQuantity);
public record Chart(string Title, string[] Labels, decimal[] Values, decimal[]? Secondary = null)
{
    public string Unit { get; init; } = "đ";
}
public record DashboardData(int? Company, DateOnly From, DateOnly To, Totals Period, Totals Today, Totals Month,
    bool Cost, bool Profit, long Quantity, decimal StockValue, List<StockRow> Stock, List<Chart> Charts,
    List<(string Name, decimal Face)> Customers, List<RecentRow> Recent)
{
    public string Type { get; init; } = "all";
    public List<BusinessStock> ElectronicStock { get; init; } = [];
    public bool CostIncomplete { get; init; }
    public bool SalesCost { get; init; }
    public bool CommissionAvailable { get; init; }
    public bool CommissionIncomplete { get; init; }
    public decimal ProjectedCommission { get; init; }
    public decimal ClosedCommission { get; init; }
    public decimal ProfitAfterCommission => Money.Round(Period.FinalProfit - ProjectedCommission - ClosedCommission);
}
public record RecentRow(int Id, string Number, DocumentKind Kind, DateOnly Date, string Company, bool Electronic = false);

public record DiscountActivity(int Id, string Number, DocumentKind Kind, DateOnly Date,
    int CompanyId, string Company, int? PartnerId, string Partner, decimal Amount, bool Separate);
public record DiscountSummary(string Company, string Partner, decimal Deducted, decimal Separate)
{
    public decimal Total => Deducted + Separate;
    public decimal ToPay => Math.Max(Separate, 0);
    public decimal Offset => Math.Max(-Separate, 0);
}
public record DiscountReport(DateOnly Month, int? CompanyId, int? PartnerId, List<Company> Companies,
    List<Partner> Partners, List<DiscountSummary> Rows, List<DiscountActivity> Activity);

public class Analytics(CardDb db)
{
    public Task<List<DiscountActivity>> DiscountActivities(int[] scope, DateOnly month, int? partner, DateOnly? end = null)
    {
        var next = end?.AddDays(1) ?? month.AddMonths(1);
        return db.Documents.AsNoTracking()
            .Where(d => scope.Contains(d.CompanyId) && d.ConfirmedAt != null && d.Date >= month && d.Date < next &&
                d.PartnerId != null && (partner == null || d.PartnerId == partner) &&
                (d.Kind == DocumentKind.Sale || d.Kind == DocumentKind.CustomerReturn ||
                    d.Kind == DocumentKind.Reversal && d.Original != null &&
                        (d.Original.Kind == DocumentKind.Sale || d.Original.Kind == DocumentKind.CustomerReturn)))
            .OrderByDescending(d => d.Date).ThenByDescending(d => d.Id)
            .Select(d => new
            {
                Document = d,
                SaleId = d.Kind == DocumentKind.Sale ? d.Id :
                    d.Original!.Kind == DocumentKind.Sale ? d.OriginalId : d.Original.OriginalId,
                Sign = d.Kind == DocumentKind.CustomerReturn ||
                    d.Kind == DocumentKind.Reversal && d.Original!.Kind == DocumentKind.Sale ? -1 : 1
            })
            .Select(x => new DiscountActivity(x.Document.Id, x.Document.Number, x.Document.Kind, x.Document.Date,
                x.Document.CompanyId, x.Document.Company.Name, x.Document.PartnerId, x.Document.Partner!.Name,
                x.Sign * x.Document.Lines.Sum(l => l.Quantity * (decimal)l.Face - l.Amount),
                db.DiscountReconciliations.Any(r => r.DocumentId == x.SaleId)))
            .ToListAsync();
    }

    public IQueryable<Movement> Sales(int[] scope, int? company, DateOnly from, DateOnly to)
    {
        var query = db.Movements.AsNoTracking().Where(x => scope.Contains(x.Document.CompanyId) &&
            x.Document.ConfirmedAt != null && x.SaleSign != 0 && x.Document.Date >= from && x.Document.Date <= to);
        return company is > 0 ? query : query.Where(x => !x.Internal);
    }

    public async Task<List<SalesRow>> SalesGroup(int[] scope, int? company, DateOnly from, DateOnly to, string group, DateOnly? anchor = null)
    {
        var query = Sales(scope, company, from, to);
        var week = new DateOnly(2000, 1, 3);
        var origin = anchor ?? from;
        var grouped = group switch
        {
            "company" => query.GroupBy(x => x.Document.CompanyId),
            "carrier" => query.GroupBy(x => x.CarrierId),
            "product" => query.GroupBy(x => x.ProductId),
            "partner" => query.GroupBy(x => x.SalePartnerId ?? 0),
            "supplier" => query.GroupBy(x => x.Root.PartnerId ?? 0),
            "day" => query.GroupBy(x => x.Document.Date.Year * 10000 + x.Document.Date.Month * 100 + x.Document.Date.Day),
            "week" => query.GroupBy(x => EF.Functions.DateDiffWeek(week, x.Document.Date.AddDays(-1))),
            "month" => query.GroupBy(x => x.Document.Date.Year * 12 + x.Document.Date.Month - 1),
            "quarter" => query.GroupBy(x => x.Document.Date.Year * 4 + (x.Document.Date.Month - 1) / 3),
            "year" => query.GroupBy(x => x.Document.Date.Year),
            _ => query.GroupBy(x => x.SaleSign * 0)
        };
        var consolidated = company is not > 0;
        var result = await grouped.Select(g => new SalesRow(g.Key, g.Sum(x => x.Quantity * x.SaleSign),
            g.Sum(x => x.Quantity * (decimal)x.Face * x.SaleSign),
            g.Sum(x => x.Quantity * x.TransactionUnit * x.SaleSign),
            g.Sum(x => x.Quantity * (consolidated ? x.OriginalUnitCost : x.PriorUnitCost) * x.SaleSign),
            g.Sum(x => x.Quantity * (consolidated ? x.OriginalCommissionUnit : x.CommissionUnit) * x.SaleSign),
            g.Sum(x => x.Quantity * x.CommissionExpenseUnit * x.SaleSign))).ToListAsync();
        return group == "day" ? result.Select(x => x with
        {
            Key = new DateOnly(x.Key / 10000, x.Key / 100 % 100, x.Key % 100).DayNumber - origin.DayNumber
        }).ToList() : result;
    }

    public IQueryable<CardRange> Stock(int[] scope, int? carrier, int? product, int? supplier, int? lot)
    {
        var q = db.Ranges.AsNoTracking().Where(x => x.OwnerId != null && scope.Contains(x.OwnerId.Value));
        if (carrier is > 0) q = q.Where(x => x.CarrierId == carrier);
        if (product is > 0) q = q.Where(x => x.ProductId == product);
        if (supplier is > 0) q = q.Where(x => x.Root.PartnerId == supplier);
        if (lot is > 0) q = q.Where(x => x.RootId == lot);
        return q;
    }

    public async Task<List<StockRow>> Inventory(int[] scope, int? company, int? carrier = null, int? product = null,
        int? supplier = null, int? lot = null, DateOnly? asOf = null, bool activeOnly = false, bool originalBasis = false)
    {
        var consolidated = originalBasis || company is not > 0;
        var flow = db.Movements.AsNoTracking().Where(x => x.Document.ConfirmedAt != null);
        if (asOf.HasValue) flow = flow.Where(x => x.Document.Date <= asOf.Value);
        if (carrier is > 0) flow = flow.Where(x => x.CarrierId == carrier);
        if (product is > 0) flow = flow.Where(x => x.ProductId == product);
        if (supplier is > 0) flow = flow.Where(x => x.Root.PartnerId == supplier);
        if (lot is > 0) flow = flow.Where(x => x.RootId == lot);
        var movement = await flow.Select(x => new
        {
            x.ProductId, x.Quantity, x.OriginalUnitCost, x.FromStockUnit, x.ToStockUnit,
            Incoming = x.ToId.HasValue && scope.Contains(x.ToId.Value),
            Outgoing = x.FromId.HasValue && scope.Contains(x.FromId.Value)
        }).Where(x => x.Incoming != x.Outgoing).GroupBy(x => x.ProductId).Select(g => new
        {
            Id = g.Key,
            In = g.Sum(x => x.Incoming ? x.Quantity : 0),
            Out = g.Sum(x => x.Outgoing ? x.Quantity : 0),
            Value = g.Sum(x => x.Incoming ? x.Quantity * (consolidated ? x.OriginalUnitCost : x.ToStockUnit)
                : -x.Quantity * (consolidated ? x.OriginalUnitCost : x.FromStockUnit))
        }).ToDictionaryAsync(x => x.Id);
        var old = asOf.HasValue ? new Dictionary<int, DateOnly>() : await Stock(scope, carrier, product, supplier, lot)
            .GroupBy(x => x.ProductId).Select(g => new { Id = g.Key, Old = g.Min(x => x.Received) }).ToDictionaryAsync(x => x.Id, x => x.Old);
        var products = db.Products.AsNoTracking().Include(x => x.Carrier).AsQueryable();
        if (activeOnly) products = products.Where(x => x.Carrier.Active);
        if (carrier is > 0) products = products.Where(x => x.CarrierId == carrier);
        if (product is > 0) products = products.Where(x => x.Id == product);
        var defaultThreshold = company is > 0 ? await db.Settings.Where(x => x.CompanyId == company)
            .Select(x => (long?)x.DefaultLowStock).SingleOrDefaultAsync() ?? 20 : 20;
        var catalog = await products.OrderBy(x => x.Carrier.SortOrder).ThenBy(x => x.Carrier.Name).ThenBy(x => x.Face).ToListAsync();
        return catalog.Where(x => movement.ContainsKey(x.Id) || supplier is not > 0 && lot is not > 0).Select(x =>
        {
            var totals = movement.GetValueOrDefault(x.Id);
            var incoming = totals?.In ?? 0;
            var outgoing = totals?.Out ?? 0;
            return new StockRow(x.Id, x.Carrier.Name, x.Face, incoming, outgoing, incoming - outgoing,
                Money.Round(totals?.Value ?? 0), x.LowStock == 0 ? defaultThreshold : x.LowStock,
                old.TryGetValue(x.Id, out var date) ? date : null, x.Carrier.Active);
        }).ToList();
    }

    public async Task<Dictionary<int, string>> Labels(string group) => group switch
    {
        "company" => await db.Companies.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name),
        "carrier" => await db.Carriers.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name),
        "product" => await db.Products.AsNoTracking().Include(x => x.Carrier).ToDictionaryAsync(x => x.Id,
            x => $"{x.Carrier.Name} {DocumentExport.N(x.Face)} đ"),
        "partner" or "supplier" => await db.Partners.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name),
        _ => []
    };

    public static string TimeLabel(string group, int key, DateOnly from) => group switch
    {
        "day" => from.AddDays(key).ToString("dd/MM/yyyy"),
        "week" => $"Tuần từ {new DateOnly(2000, 1, 3).AddDays(key * 7):dd/MM/yyyy}",
        "month" => $"{key % 12 + 1:D2}/{key / 12}",
        "quarter" => $"Quý {key % 4 + 1}/{key / 4}",
        "year" => key.ToString(),
        _ => "Tổng cộng"
    };

    public async Task<Chart> Flow(int[] scope, DateOnly from, DateOnly to)
    {
        var rows = await db.Movements.AsNoTracking().Where(x => x.Document.ConfirmedAt != null && x.Document.Date >= from && x.Document.Date <= to)
            .Select(x => new { x.Document.Date, x.Quantity, Incoming = x.ToId.HasValue && scope.Contains(x.ToId.Value),
                Outgoing = x.FromId.HasValue && scope.Contains(x.FromId.Value) })
            .Where(x => x.Incoming != x.Outgoing)
            .GroupBy(x => x.Date).Select(g => new { Date = g.Key, In = g.Sum(x => x.Incoming ? x.Quantity : 0),
                Out = g.Sum(x => x.Outgoing ? x.Quantity : 0) }).ToDictionaryAsync(x => x.Date);
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(from.AddDays).ToArray();
        return new("Số lượng nhập và xuất", days.Select(x => x.ToString("dd/MM")).ToArray(),
            days.Select(x => (decimal)(rows.GetValueOrDefault(x)?.In ?? 0)).ToArray(),
            days.Select(x => (decimal)(rows.GetValueOrDefault(x)?.Out ?? 0)).ToArray()) { Unit = "thẻ" };
    }
}


