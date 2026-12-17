using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public sealed class BusinessReports(CardDb db, Access access, Analytics analytics, ElectronicCards electronic, ElectronicCommissions commissions)
{
    public async Task<BusinessReport> Read(BusinessFilter filter)
    {
        var from = filter.From ?? new DateOnly(Ledger.Today.Year, Ledger.Today.Month, 1);
        var to = filter.To ?? Ledger.Today;
        ElectronicCommissions.CheckPeriod(from, to);
        if (filter.Type is not ("all" or "paper" or "topup" or "pincode" or "electronic")) throw new BusinessException("Loại sản phẩm không hợp lệ.");
        filter.From = from; filter.To = to;
        if (filter.Focus is not (null or "" or "profit")) throw new BusinessException("Nội dung báo cáo không hợp lệ.");
        int[] paperScope = [], digitalScope = [];
        // A selected company may be authorized in only one module.
        var any = (await access.Companies("report")).Union(await access.Companies("electronic.view")).ToArray();
        if (filter.Company is > 0 && !any.Contains(filter.Company.Value)) throw new UnauthorizedAccessException();
        paperScope = (await access.Companies("report")).Where(x => filter.Company is not > 0 || x == filter.Company).ToArray();
        digitalScope = (await access.Companies("electronic.view")).Where(x => filter.Company is not > 0 || x == filter.Company).ToArray();
        if (filter.Type == "paper") digitalScope = [];
        if (filter.Type is "electronic" or "topup" or "pincode") paperScope = [];
        if (paperScope.Length + digitalScope.Length == 0) throw new UnauthorizedAccessException();
        var all = paperScope.Union(digitalScope).ToArray();
        var companyNames = await db.Companies.AsNoTracking().Where(x => all.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        var costScope = await access.Companies("cost"); var profitScope = await access.Companies("profit");
        var commissionScope = await access.Companies("commission.view");
        var exportScope = await access.Companies("electronic.export");
        var result = new BusinessReport { Filter = filter, Companies = await db.Companies.AsNoTracking().Where(x => any.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync(),
            Partners = await db.Partners.AsNoTracking().OrderBy(x => x.Name).ToListAsync(),
            Carriers = await db.Carriers.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync(),
            Cost = paperScope.All(costScope.Contains), Profit = paperScope.All(profitScope.Contains),
            Commissions = digitalScope.All(commissionScope.Contains), Export = digitalScope.All(exportScope.Contains) };
        var paperProducts = await db.Products.AsNoTracking().Include(x => x.Carrier).OrderBy(x => x.Carrier.Name).ThenBy(x => x.Face).ToListAsync();
        if (paperScope.Length > 0) result.Products.AddRange(paperProducts.Select(x => ("paper:" + x.Id, x.Carrier.Name + " · " + DocumentExport.N(x.Face) + " đ")));
        var digitalProducts = await db.ElectronicProducts.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId)).OrderBy(x => x.Carrier).ThenBy(x => x.Face).ToListAsync();
        result.Products.AddRange(digitalProducts.Select(x => ("electronic:" + x.Id, x.Label)));
        var paperProductId = ParseProduct(filter.Product, "paper"); var digitalProductId = ParseProduct(filter.Product, "electronic");
        if (!string.IsNullOrWhiteSpace(filter.Product) && paperProductId == null && digitalProductId == null) throw new BusinessException("Sản phẩm không hợp lệ.");
        if (digitalProductId.HasValue) paperScope = [];
        if (paperProductId.HasValue) digitalScope = [];
        result.Cost = paperScope.All(costScope.Contains);
        result.Profit = paperScope.All(profitScope.Contains);
        result.Commissions = digitalScope.All(commissionScope.Contains);
        result.Export = digitalScope.All(exportScope.Contains);
        if (paperScope.Length > 0)
        {
            var sales = analytics.Sales(paperScope, filter.Company, from, to);
            if (filter.Supplier is > 0) sales = sales.Where(x => x.Root.PartnerId == filter.Supplier);
            if (filter.Customer is > 0) sales = sales.Where(x => x.SalePartnerId == filter.Customer);
            if (filter.Carrier is > 0) sales = sales.Where(x => x.CarrierId == filter.Carrier);
            if (paperProductId.HasValue) sales = sales.Where(x => x.ProductId == paperProductId);
            var rows = await sales.Select(x => new { x.Document.Date, x.Document.CompanyId, x.ProductId, x.CarrierId,
                Carrier = x.Product.Carrier.Name, x.Face, Nominal = x.Quantity * (decimal)x.Face * x.SaleSign,
                Revenue = x.Quantity * x.TransactionUnit * x.SaleSign,
                Cost = x.Quantity * (filter.Company > 0 ? x.PriorUnitCost : x.OriginalUnitCost) * x.SaleSign,
                Earned = x.Quantity * (filter.Company > 0 ? x.CommissionUnit : x.OriginalCommissionUnit) * x.SaleSign,
                CustomerCommission = x.Quantity * x.CommissionExpenseUnit * x.SaleSign }).ToListAsync();
            result.Facts.AddRange(rows.Select(x => new BusinessFact(x.Date, x.CompanyId, companyNames[x.CompanyId], "paper", "paper:" + x.ProductId,
                x.Carrier + " · " + DocumentExport.N(x.Face) + " đ", x.CarrierId, x.Carrier, 0, x.Nominal, 0, x.Revenue, x.Cost,
                EarnedCommission: x.Earned, CustomerCommission: x.CustomerCommission)));
            var incoming = db.Documents.AsNoTracking().Where(x => paperScope.Contains(x.CompanyId) && x.ConfirmedAt != null && x.Date >= from && x.Date <= to &&
                (x.Kind == DocumentKind.Receipt || x.Kind == DocumentKind.SupplierReturn || x.Kind == DocumentKind.Reversal &&
                    (x.Original!.Kind == DocumentKind.Receipt || x.Original.Kind == DocumentKind.SupplierReturn)));
            var receipts = db.Lines.AsNoTracking().Join(incoming, line => line.DocumentId, document => document.Id,
                (line, document) => new { Document = document, Line = line });
            if (filter.Supplier is > 0) receipts = receipts.Where(x => (x.Document.Kind == DocumentKind.Receipt ? x.Document.PartnerId : x.Document.Original!.PartnerId) == filter.Supplier);
            if (filter.Carrier is > 0) receipts = receipts.Where(x => x.Line.Product.CarrierId == filter.Carrier);
            if (paperProductId.HasValue) receipts = receipts.Where(x => x.Line.ProductId == paperProductId);
            var purchaseRows = await receipts.Select(x => new { x.Document.Date, x.Document.CompanyId, x.Line.ProductId, x.Line.Product.CarrierId,
                Carrier = x.Line.Product.Carrier.Name, x.Line.Face, Nominal = x.Line.Quantity * (decimal)x.Line.Face, x.Line.Amount,
                Sign = x.Document.Kind == DocumentKind.SupplierReturn || x.Document.Kind == DocumentKind.Reversal && x.Document.Original != null && x.Document.Original.Kind == DocumentKind.Receipt ? -1 : 1 }).ToListAsync();
            result.Facts.AddRange(purchaseRows.Select(x => new BusinessFact(x.Date, x.CompanyId, companyNames[x.CompanyId], "paper", "paper:" + x.ProductId,
                x.Carrier + " · " + DocumentExport.N(x.Face) + " đ", x.CarrierId, x.Carrier, x.Nominal * x.Sign, 0, x.Amount * x.Sign, 0, 0)));
            foreach (var company in paperScope.Intersect(await access.Companies("stock")))
            {
                var inventory = await analytics.Inventory([company], company, filter.Carrier, paperProductId, filter.Supplier, asOf: to, originalBasis: filter.Company is not > 0);
                result.Stock.AddRange(inventory.Select(x => new BusinessStock(company, companyNames[company], "paper", "paper:" + x.ProductId,
                    x.Carrier + " · " + DocumentExport.N(x.Face) + " đ", x.Quantity, x.Quantity * (decimal)x.Face, x.Value)));
            }
        }
        if (digitalScope.Length > 0)
        {
            var products = digitalProducts.Where(x => digitalScope.Contains(x.CompanyId) && (filter.Type != "topup" || x.Kind != ElectronicProductKind.Pincode) &&
                (filter.Type != "pincode" || x.Kind == ElectronicProductKind.Pincode) && (!digitalProductId.HasValue || x.Id == digitalProductId) &&
                (filter.Carrier is not > 0 || x.CarrierId == filter.Carrier)).ToDictionary(x => x.Id);
            var ids = products.Keys.ToArray();
            var purchases = db.ElectronicTrades.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId) && ids.Contains(x.ProductId) && !x.Outgoing &&
                x.Posted && !x.Voided && x.Date >= from && x.Date <= to);
            if (filter.Supplier is > 0) purchases = purchases.Where(x => x.Partner.SharedPartnerId == filter.Supplier);
            var purchaseRows = await purchases.Select(x => new { x.Date, x.CompanyId, x.ProductId, x.Nominal, x.Cost }).ToListAsync();
            result.Facts.AddRange(purchaseRows.Select(x => Fact(x.Date, x.CompanyId, companyNames[x.CompanyId], products[x.ProductId], x.Nominal, 0, x.Cost, 0, 0)));
            var allocations = db.ElectronicAllocations.AsNoTracking().Where(x => digitalScope.Contains(x.Sale.CompanyId) && ids.Contains(x.Sale.ProductId) &&
                x.Sale.Posted && !x.Sale.Voided && x.Sale.Date >= from && x.Sale.Date <= to);
            if (filter.Supplier is > 0) allocations = allocations.Where(x => x.Purchase.Partner.SharedPartnerId == filter.Supplier);
            if (filter.Customer is > 0) allocations = allocations.Where(x => x.Sale.Partner.SharedPartnerId == filter.Customer);
            var saleRows = await allocations.Select(x => new { x.Sale.Date, x.Sale.CompanyId, x.Sale.ProductId, x.Quantity, x.Cost, x.Sale.Nominal, x.Sale.Revenue }).ToListAsync();
            result.Facts.AddRange(saleRows.Select(x => { var product = products[x.ProductId]; var nominal = x.Quantity * (product.Kind == ElectronicProductKind.Pincode ? product.Face : 1m);
                return Fact(x.Date, x.CompanyId, companyNames[x.CompanyId], product, 0, nominal, 0, x.Revenue * nominal / x.Nominal, x.Cost); }));
            if (filter.Supplier is not > 0)
            {
                var untracked = db.ElectronicTrades.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId) && ids.Contains(x.ProductId) && x.Outgoing && x.Posted && !x.Voided && !x.Product.TrackStock && !db.ElectronicAllocations.Any(a => a.SaleId == x.Id) && x.Date >= from && x.Date <= to);
                if (filter.Customer is > 0) untracked = untracked.Where(x => x.Partner.SharedPartnerId == filter.Customer);
                foreach (var sale in await untracked.ToListAsync())
                    result.Facts.Add(Fact(sale.Date, sale.CompanyId, companyNames[sale.CompanyId], products[sale.ProductId], 0, sale.Nominal, 0, sale.Revenue, sale.Cost) with { CostKnown = sale.CostKnown });
                var untrackedReturns = db.ElectronicReturns.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId) && ids.Contains(x.Original.ProductId) && !x.Voided && !x.Original.Voided && !x.Original.Product.TrackStock && !db.ElectronicAllocations.Any(a => a.SaleId == x.OriginalId) && x.Date >= from && x.Date <= to);
                if (filter.Customer is > 0) untrackedReturns = untrackedReturns.Where(x => x.Original.Partner.SharedPartnerId == filter.Customer);
                foreach (var returned in await untrackedReturns.Include(x => x.Original).ToListAsync())
                    result.Facts.Add(Fact(returned.Date, returned.CompanyId, companyNames[returned.CompanyId], products[returned.Original.ProductId], 0, -returned.Nominal, 0, -returned.Amount, -returned.Cost) with { CostKnown = returned.Original.CostKnown });
            }
            var returns = db.ElectronicAllocationReturns.AsNoTracking().Where(x => digitalScope.Contains(x.Return.CompanyId) && ids.Contains(x.Return.Original.ProductId) &&
                !x.Return.Voided && !x.Return.Original.Voided && x.Return.Date >= from && x.Return.Date <= to);
            if (filter.Supplier is > 0) returns = returns.Where(x => x.Allocation.Purchase.Partner.SharedPartnerId == filter.Supplier);
            if (filter.Customer is > 0) returns = returns.Where(x => x.Return.Original.Partner.SharedPartnerId == filter.Customer);
            var returnRows = await returns.Select(x => new { x.Return.Date, x.Return.CompanyId, x.Return.Original.ProductId, x.Quantity, x.Cost, x.Return.Nominal, x.Return.Amount }).ToListAsync();
            result.Facts.AddRange(returnRows.Select(x => { var product = products[x.ProductId]; var nominal = x.Quantity * (product.Kind == ElectronicProductKind.Pincode ? product.Face : 1m);
                return Fact(x.Date, x.CompanyId, companyNames[x.CompanyId], product, 0, -nominal, 0, -x.Amount * nominal / x.Nominal, -x.Cost); }));
            foreach (var company in digitalScope)
            {
                var report = await electronic.Report(company, from, to.AddDays(1));
                var matchedStock = report.Stock.Where(x => products.ContainsKey(x.ProductId));
                // Source-specific remaining inventory is calculated from purchase lots, not inferred from period purchases.
                if (filter.Supplier is > 0)
                {
                    var lots = await db.ElectronicTrades.AsNoTracking().Where(x => x.CompanyId == company && ids.Contains(x.ProductId) && !x.Outgoing && x.Posted && !x.Voided && x.Product.TrackStock &&
                        x.Date <= to && x.Partner.SharedPartnerId == filter.Supplier).ToListAsync();
                    var lotIds = lots.Select(x => x.Id).ToArray();
                    var usedByLot = await db.ElectronicAllocations.Where(x => lotIds.Contains(x.PurchaseId) && x.Sale.Posted && !x.Sale.Voided && x.Sale.Date <= to)
                        .GroupBy(x => x.PurchaseId).Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Cost = g.Sum(x => x.Cost) }).ToDictionaryAsync(x => x.Id);
                    var restoredByLot = await db.ElectronicAllocationReturns.Where(x => lotIds.Contains(x.Allocation.PurchaseId) && !x.Return.Voided && !x.Allocation.Sale.Voided && x.Return.Date <= to)
                        .GroupBy(x => x.Allocation.PurchaseId).Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Cost = g.Sum(x => x.Cost) }).ToDictionaryAsync(x => x.Id);
                    foreach (var lot in lots)
                    {
                        var used = usedByLot.GetValueOrDefault(lot.Id); var restored = restoredByLot.GetValueOrDefault(lot.Id);
                        var product = products[lot.ProductId]; var count = (used?.Quantity ?? 0) - (restored?.Quantity ?? 0);
                        result.Stock.Add(new BusinessStock(company, companyNames[company], product.Kind == ElectronicProductKind.Pincode ? "pincode" : "topup", "electronic:" + product.Id,
                            product.Label, product.Kind == ElectronicProductKind.Pincode ? lot.Quantity - count : null,
                            lot.Nominal - count * (product.Kind == ElectronicProductKind.Pincode ? product.Face : 1m), lot.Cost - (used?.Cost ?? 0) + (restored?.Cost ?? 0)));
                    }
                }
                else result.Stock.AddRange(matchedStock.Select(x => new BusinessStock(company, companyNames[company], x.Kind == ElectronicProductKind.Pincode ? "pincode" : "topup",
                    "electronic:" + x.ProductId, x.Product, x.Kind == ElectronicProductKind.Pincode ? x.Quantity : null, x.Nominal, x.Cost)));
                var partnerIds = await db.ElectronicPartners.Where(x => x.CompanyId == company &&
                    ((!filter.Customer.HasValue && !filter.Supplier.HasValue) || x.SharedPartnerId == filter.Customer || x.SharedPartnerId == filter.Supplier)).Select(x => x.Id).ToArrayAsync();
                result.Balances.AddRange(report.Balances.Where(x => partnerIds.Contains(x.PartnerId)).Select(x => x with { CompanyId = company, Company = companyNames[company] }));
            }
            if (result.Commissions)
            {
                var finance = await commissions.Finance(digitalScope, from, to);
                var tradeIds = finance.Rows.Where(x => x.TradeId.HasValue).Select(x => x.TradeId!.Value).Distinct().ToArray();
                var feeTrades = await db.ElectronicTrades.AsNoTracking().Include(x => x.Product).Include(x => x.Partner).Where(x => tradeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
                var feeCustomers = await db.ElectronicPartners.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId)).ToDictionaryAsync(x => x.Id);
                var supplierAmounts = await db.ElectronicAllocations.AsNoTracking().Where(x => filter.Supplier.HasValue && tradeIds.Contains(x.SaleId) && x.Purchase.Partner.SharedPartnerId == filter.Supplier)
                    .GroupBy(x => x.SaleId).Select(g => new { Id = g.Key, Units = g.Sum(x => x.Quantity) }).ToDictionaryAsync(x => x.Id, x => x.Units);
                foreach (var fee in finance.Rows)
                {
                    if (filter.Customer is > 0 && feeCustomers.GetValueOrDefault(fee.CustomerId)?.SharedPartnerId != filter.Customer) continue;
                    if (fee.TradeId.HasValue && feeTrades.TryGetValue(fee.TradeId.Value, out var trade))
                    {
                        if (!products.ContainsKey(trade.ProductId)) continue;
                        decimal factor = 1;
                        if (filter.Supplier is > 0)
                        {
                            var supplierUnits = supplierAmounts.GetValueOrDefault(trade.Id);
                            factor = supplierUnits / (trade.Product.Kind == ElectronicProductKind.Pincode ? (decimal)trade.Quantity : trade.Nominal);
                        }
                        result.Facts.Add(Fact(fee.Date, fee.CompanyId, companyNames[fee.CompanyId], trade.Product, 0, 0, 0, 0, 0) with { Projected = fee.Projected * factor, Closed = fee.Closed * factor });
                    }
                    else if (filter.Product == null && filter.Carrier is not > 0 && filter.Supplier is not > 0 && filter.Type is "all" or "electronic")
                        result.Facts.Add(new BusinessFact(fee.Date, fee.CompanyId, companyNames[fee.CompanyId], "electronic", "commission", "Thưởng/điều chỉnh chung", null, "Chưa phân bổ", 0, 0, 0, 0, 0, fee.Projected, fee.Closed));
                    else if (fee.Projected != 0 || fee.Closed != 0) result.CommissionAllocationIncomplete = true;
                }
                if (filter.Supplier is not > 0 && string.IsNullOrEmpty(filter.Product) && filter.Carrier is not > 0 && filter.Type is "all" or "electronic")
                {
                    result.PaymentStatistics = true;
                    var settlements = db.CommissionSettlements.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId));
                    if (filter.Customer is > 0) settlements = settlements.Where(x => x.Customer.SharedPartnerId == filter.Customer);
                    var idsForPayments = settlements.Select(x => x.Id);
                    result.Paid = await db.CommissionPayments.Where(x => idsForPayments.Contains(x.SettlementId) && x.Date >= from && x.Date <= to).SumAsync(x => x.Amount);
                    var accrued = await settlements.Where(x => x.To <= to).SumAsync(x => x.Automatic + x.Adjustment);
                    var payableIds = settlements.Where(x => x.To <= to).Select(x => x.Id);
                    result.Remaining = Math.Max(0, accrued - await db.CommissionPayments.Where(x => payableIds.Contains(x.SettlementId) && x.Date <= to).SumAsync(x => x.Amount));
                }
            }
        }
        if (filter.Focus == "profit" && !result.Profit) throw new UnauthorizedAccessException();
        result.CostIncomplete = result.Facts.Any(x => !x.CostKnown);
        if (result.CostIncomplete) { result.Cost = false; result.Profit = false; }
        Charts(result);
        return result;
    }

    private static int? ParseProduct(string? text, string prefix) => text?.StartsWith(prefix + ":", StringComparison.Ordinal) == true && int.TryParse(text[(prefix.Length + 1)..], out var id) && id > 0 ? id : null;
    private static BusinessFact Fact(DateOnly date, int company, string name, ElectronicProduct product, decimal incoming, decimal outgoing, decimal purchase, decimal revenue, decimal cost) =>
        new(date, company, name, product.Kind == ElectronicProductKind.Pincode ? "pincode" : "topup", "electronic:" + product.Id, product.Label,
            product.CarrierId, product.Carrier, incoming, outgoing, purchase, revenue, cost);

    private static void Charts(BusinessReport report)
    {
        var days = report.Facts.GroupBy(x => x.Date).OrderBy(x => x.Key).ToList();
        report.Charts.Add(new Chart("Doanh số theo thời gian", days.Select(x => x.Key.ToString("dd/MM/yyyy")).ToArray(), days.Select(x => x.Sum(r => r.OutNominal)).ToArray()));
        var companies = report.Facts.GroupBy(x => x.Company).OrderByDescending(x => x.Sum(r => r.OutNominal)).ToList();
        report.Charts.Add(new Chart("Doanh số giữa các công ty", companies.Select(x => x.Key).ToArray(), companies.Select(x => x.Sum(r => r.OutNominal)).ToArray()));
        var carriers = report.Facts.GroupBy(x => x.Carrier).OrderByDescending(x => x.Sum(r => r.OutNominal)).ToList();
        report.Charts.Add(new Chart("Doanh số theo nhà mạng", carriers.Select(x => x.Key).ToArray(), carriers.Select(x => x.Sum(r => r.OutNominal)).ToArray()));
        var types = report.Facts.GroupBy(x => x.Type).Where(x => x.Key != "electronic").ToList();
        var total = types.Sum(x => x.Sum(r => r.OutNominal));
        report.Charts.Add(new Chart("Tỷ trọng thẻ giấy, Topup và Pincode (%)", types.Select(x => x.Key == "paper" ? "Thẻ giấy" : x.Key == "topup" ? "Topup" : "Pincode").ToArray(),
            types.Select(x => total == 0 ? 0 : x.Sum(r => r.OutNominal) / total * 100).ToArray()) { Unit = "%" });
        if (report.Profit) {
            var final = report.Commissions && !report.CommissionAllocationIncomplete;
            report.Charts.Add(new Chart(final ? "Lợi nhuận cuối theo thời gian" : "Lợi nhuận gộp theo thời gian", days.Select(x => x.Key.ToString("dd/MM/yyyy")).ToArray(), days.Select(x => x.Sum(r => final ? r.AfterCommission : r.Gross)).ToArray()));
        }
    }
}
