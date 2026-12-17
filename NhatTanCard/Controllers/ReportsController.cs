using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;

namespace NhatTanCard.Controllers;

[Authorize]
public partial class ReportsController(CardDb db, Access access, Analytics analytics, BusinessReports business) : Controller
{
    public static readonly Dictionary<string, string> Groups = new()
    {
        ["day"] = "Ngày", ["week"] = "Tuần", ["month"] = "Tháng", ["quarter"] = "Quý", ["year"] = "Năm",
        ["company"] = "Công ty", ["carrier"] = "Nhà mạng", ["product"] = "Nhà mạng và mệnh giá",
        ["partner"] = "Khách hàng", ["supplier"] = "Nguồn nhập"
    };

    public async Task<IActionResult> Index(int? company, DateOnly? from, DateOnly? to, string type = "all")
    {
        if (type is not ("all" or "paper" or "topup" or "pincode")) return BadRequest("Loại sản phẩm không hợp lệ.");
        var accessible = await access.Companies();
        if (company is > 0 && !accessible.Contains(company.Value)) return Forbid();
        var period = Period(from, to, 365);
        var includePaper = type is "all" or "paper";
        var reportScope = includePaper ? (await access.Companies("report")).Where(x => company is not > 0 || x == company).ToArray() : [];
        var stockScope = includePaper ? (await access.Companies("stock")).Where(x => company is not > 0 || x == company).ToArray() : [];
        var digitalScope = type != "paper" ? (await access.Companies("electronic.view")).Where(x => company is not > 0 || x == company).ToArray() : [];
        var reportOn = reportScope.Length + digitalScope.Length > 0;
        var report = reportOn ? await business.Read(new NhatTanCard.ViewModels.BusinessFilter {
            Company = company, From = period.Start, To = period.End, Type = type }) : new NhatTanCard.ViewModels.BusinessReport();
        var today = Ledger.Today;
        var monthStart = today.AddDays(1 - today.Day);
        Totals Total(IEnumerable<NhatTanCard.ViewModels.BusinessFact> rows) => Totals.From(rows.Select(x => new SalesRow(0, 0, x.OutNominal, x.Revenue, x.Cost, x.EarnedCommission, x.CustomerCommission)));
        var charts = report.Charts.ToList();
        var stock = stockScope.Length > 0 ? await analytics.Inventory(stockScope, company, asOf: period.End == today ? null : period.End) : [];
        if (stockScope.Length > 0)
            charts.Insert(Math.Min(2, charts.Count), (await analytics.Flow(stockScope, period.Start, period.End)) with { Title = "Nhập – xuất thẻ giấy", Unit = "thẻ" });
        if (digitalScope.Length > 0)
        {
            var days = Enumerable.Range(0, period.End.DayNumber - period.Start.DayNumber + 1).Select(period.Start.AddDays).ToArray();
            var electronicByDay = report.Facts.Where(x => x.Type is "topup" or "pincode").GroupBy(x => x.Date)
                .ToDictionary(g => g.Key, g => (Incoming: g.Sum(x => x.InNominal), Outgoing: g.Sum(x => x.OutNominal)));
            charts.Insert(Math.Min(stockScope.Length > 0 ? 3 : 2, charts.Count), new Chart("Nhập – xuất Topup và Pincode",
                days.Select(x => x.ToString("dd/MM")).ToArray(), days.Select(x => electronicByDay.GetValueOrDefault(x).Incoming).ToArray(),
                days.Select(x => electronicByDay.GetValueOrDefault(x).Outgoing).ToArray()));
        }
        var digitalStock = report.Stock.Where(x => x.Type is "topup" or "pincode").ToList();
        var costs = await access.Companies("cost");
        var stockCost = stockScope.All(costs.Contains) && !report.CostIncomplete && (stockScope.Length + digitalScope.Length > 0);
        var profit = reportOn && report.Profit && report.Commissions && !report.CommissionAllocationIncomplete;

        var customerTotals = new Dictionary<string, (string Name, decimal Face)>();
        void Customer(string key, string name, decimal nominal)
        {
            var previous = customerTotals.GetValueOrDefault(key);
            customerTotals[key] = (name, previous.Face + nominal);
        }
        if (reportScope.Length > 0)
        {
            var names = await analytics.Labels("partner");
            foreach (var row in await analytics.SalesGroup(reportScope, company, period.Start, period.End, "partner"))
                if (row.Key > 0) Customer("partner:" + row.Key, names.GetValueOrDefault(row.Key, "Đối tác"), row.Face);
        }
        if (digitalScope.Length > 0)
        {
            var sales = db.ElectronicTrades.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId) && x.Outgoing && x.Posted && !x.Voided &&
                x.Date >= period.Start && x.Date <= period.End && (type == "all" || (x.Product.Kind == ElectronicProductKind.Pincode) == (type == "pincode")));
            var rows = await sales.Select(x => new { x.PartnerId, x.CompanyId, x.Partner.SharedPartnerId, x.Partner.Name, x.Nominal }).ToListAsync();
            foreach (var row in rows) Customer(row.SharedPartnerId.HasValue ? "partner:" + row.SharedPartnerId : $"electronic:{row.CompanyId}:{row.PartnerId}", row.Name, row.Nominal);
            var returns = await db.ElectronicReturns.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId) && !x.Voided && x.Original.Posted && !x.Original.Voided &&
                x.Date >= period.Start && x.Date <= period.End && (type == "all" || (x.Original.Product.Kind == ElectronicProductKind.Pincode) == (type == "pincode")))
                .Select(x => new { x.Original.PartnerId, x.CompanyId, x.Original.Partner.SharedPartnerId, x.Original.Partner.Name, x.Nominal }).ToListAsync();
            foreach (var row in returns) Customer(row.SharedPartnerId.HasValue ? "partner:" + row.SharedPartnerId : $"electronic:{row.CompanyId}:{row.PartnerId}", row.Name, -row.Nominal);
        }
        var top = customerTotals.Values.Where(x => x.Face > 0).OrderByDescending(x => x.Face).Take(5).ToList();
        var recent = new List<RecentRow>();
        if (includePaper)
        {
            var receiptScope = await access.Companies("receipt.view");
            var saleScope = await access.Companies("sale.view");
            var transferScope = await access.Companies("transfer");
            var adjustScope = await access.Companies("adjust");
            recent = await db.Documents.AsNoTracking().Where(x => x.ConfirmedAt != null && x.Date >= period.Start && x.Date <= period.End &&
                (company == null || company == 0 || x.CompanyId == company) &&
                (x.Kind == DocumentKind.Receipt ? receiptScope.Contains(x.CompanyId) : x.Kind == DocumentKind.Sale ? saleScope.Contains(x.CompanyId) :
                    x.Kind == DocumentKind.TransferOut || x.Kind == DocumentKind.TransferIn ? transferScope.Contains(x.CompanyId) : adjustScope.Contains(x.CompanyId)))
                .OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).Take(7)
                .Select(x => new RecentRow(x.Id, x.Number, x.Kind, x.Date, x.Company.Name, false)).ToListAsync();
        }
        if (digitalScope.Length > 0)
        {
            recent.AddRange(await db.ElectronicDocuments.AsNoTracking().Where(x => digitalScope.Contains(x.CompanyId) && x.Status == ElectronicDocumentStatus.Posted &&
                x.Date >= period.Start && x.Date <= period.End && (type == "all" || x.Lines.Any(l => (l.Product.Kind == ElectronicProductKind.Pincode) == (type == "pincode"))))
                .OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).Take(7)
                .Select(x => new RecentRow(x.Id, x.Number, x.Outgoing ? DocumentKind.Sale : DocumentKind.Receipt, x.Date, x.Company.Name, true)).ToListAsync());
        }
        ViewBag.ReportAvailable = reportOn;
        ViewBag.StockAvailable = stockScope.Length + digitalScope.Length > 0;
        ViewBag.PaperStockAvailable = stockScope.Length > 0;
        ViewBag.ElectronicAvailable = digitalScope.Length > 0;
        ViewBag.Companies = await Options(accessible);
        return View(new DashboardData(company, period.Start, period.End, Total(report.Facts), Total(report.Facts.Where(x => x.Date == today)),
            Total(report.Facts.Where(x => x.Date >= monthStart)), stockCost, profit,
            stock.Sum(x => x.Quantity) + digitalStock.Sum(x => x.Quantity ?? 0), stock.Sum(x => x.Value) + digitalStock.Sum(x => x.Value), stock, charts, top,
            recent.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).Take(7).ToList()) {
                Type = type, ElectronicStock = digitalStock, CostIncomplete = report.CostIncomplete,
                CommissionIncomplete = report.CommissionAllocationIncomplete,
                SalesCost = report.Cost, CommissionAvailable = report.Commissions,
                ProjectedCommission = report.Facts.Sum(x => x.Projected), ClosedCommission = report.Facts.Sum(x => x.Closed) });
    }
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Sales(int? company, DateOnly? from, DateOnly? to, string group = "day")
    {
        if (!await access.Any("report")) return Forbid();
        var scope = await access.Scope("report", company);
        var (start, end) = Period(from, to, 1826);
        if (string.IsNullOrEmpty(group) || !Groups.ContainsKey(group)) group = "day";
        var length = end.DayNumber - start.DayNumber + 1;
        var pStart = start.AddDays(-length);
        var pEnd = start.AddDays(-1);
        var yStart = start.AddYears(-1);
        var yEnd = end.AddYears(-1);
        var current = await analytics.SalesGroup(scope, company, start, end, group);
        var prior = await analytics.SalesGroup(scope, company, pStart, pEnd, group);
        var last = await analytics.SalesGroup(scope, company, yStart, yEnd, group);
        var labels = await analytics.Labels(group);
        var previousDelta = GroupOffset(group, start, pStart);
        var yearDelta = GroupOffset(group, start, yStart);
        var cur = current.ToDictionary(x => x.Key);
        var pre = prior.ToDictionary(x => x.Key + previousDelta);
        var year = last.ToDictionary(x => x.Key + yearDelta);
        var keys = cur.Keys.Concat(pre.Keys).Concat(year.Keys).Distinct()
            .Where(x => labels.Count > 0 || group is "company" or "carrier" or "product" or "partner" or "supplier" ||
                InPeriod(group, x, start, end)).Order().ToList();
        var rows = keys.Select(key => new ReportLine(labels.GetValueOrDefault(key,
            group is "partner" or "supplier" ? "Giao dịch nội bộ / khác" : Analytics.TimeLabel(group, key, start)),
            Sum(cur.GetValueOrDefault(key)), Sum(pre.GetValueOrDefault(key)), Sum(year.GetValueOrDefault(key)))).ToList();
        var canCost = scope.Length > 0 && scope.All((await access.Companies("cost")).Contains);
        var canProfit = scope.Length > 0 && scope.All((await access.Companies("profit")).Contains);
        var stock = await analytics.Inventory(scope, company, asOf: end);
        var all = await analytics.SalesGroup(scope, company, new DateOnly(end.Year, 1, 1), end, "");
        ViewBag.YearToDate = Totals.From(all).Face;
        var discountActivity = await analytics.DiscountActivities(scope, start, null, end);
        ViewBag.DiscountSummary = discountActivity.GroupBy(x => (x.Company, x.Partner))
            .Select(g => new DiscountSummary(g.Key.Company, g.Key.Partner, g.Where(x => !x.Separate).Sum(x => x.Amount),
                g.Where(x => x.Separate).Sum(x => x.Amount))).OrderBy(x => x.Company).ThenBy(x => x.Partner).ToList();
        var report = new ReportData(start, end, company, group, canCost, canProfit, Totals.From(current), Totals.From(prior),
            Totals.From(last), rows, stock.Sum(x => x.Value), stock.Sum(x => x.Quantity));
        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest") return PartialView("_SalesResults", report);

        ViewBag.Companies = await Options(scope: await access.Companies("report"));
        return View(report);
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Discounts(string? month, int? company, int? partner)
    {
        if (!await access.Any("report")) return Forbid();
        var scope = await access.Scope("report", company);
        var today = Ledger.Today;
        var first = new DateOnly(today.Year, today.Month, 1);
        if (DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var selected) &&
            selected <= first) first = selected;

        var activity = await analytics.DiscountActivities(scope, first, partner is > 0 ? partner : null);
        var rows = activity.GroupBy(x => (x.CompanyId, x.Company, x.PartnerId, x.Partner))
            .Select(g => new DiscountSummary(g.Key.Company, g.Key.Partner, g.Where(x => !x.Separate).Sum(x => x.Amount),
                g.Where(x => x.Separate).Sum(x => x.Amount)))
            .OrderBy(x => x.Company).ThenBy(x => x.Partner).ToList();
        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            return PartialView("_DiscountResults", new DiscountReport(first, company, partner, [], [], rows, activity));

        var companies = await Options(await access.Companies("report"));
        var partners = await db.Partners.AsNoTracking().Where(x => (x.Kind & PartnerKind.Customer) != 0)
            .OrderBy(x => x.Name).ToListAsync();
        return View(new DiscountReport(first, company, partner, companies, partners, rows, activity));
    }

    private Task<List<Company>> Options(int[] scope) =>
        db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();

    private async Task<Chart> ChartFor(string title, string group, List<SalesRow> rows)
    {
        var names = await analytics.Labels(group);
        var ordered = rows.OrderByDescending(x => Math.Abs(x.Face)).Take(12).ToArray();
        return new(title, ordered.Select(x => names.GetValueOrDefault(x.Key, "Khác")).ToArray(), ordered.Select(x => x.Face).ToArray());
    }

    private static Totals Sum(SalesRow? row) => Totals.From(row == null ? [] : [row]);

    private static (DateOnly Start, DateOnly End) Period(DateOnly? from, DateOnly? to, int max)
    {
        var today = Ledger.Today;
        var end = to ?? today;
        if (end > today) end = today;
        if (end.Year < 2005) end = new(2005, 1, 1);
        var start = from ?? new(end.Year, end.Month, 1);
        if (start > end) start = end;
        if (end.DayNumber - start.DayNumber >= max) start = end.AddDays(1 - max);
        if (start.Year < 2005) start = new(2005, 1, 1);
        return (start, end);
    }

    private static int GroupOffset(string group, DateOnly current, DateOnly past) => group is "week" or "month" or "quarter" or "year"
        ? TimeKey(group, current) - TimeKey(group, past) : 0;

    private static bool InPeriod(string group, int key, DateOnly from, DateOnly to) =>
        group == "day" ? key >= 0 && key <= to.DayNumber - from.DayNumber : key >= TimeKey(group, from) && key <= TimeKey(group, to);

    private static int TimeKey(string group, DateOnly date) => group switch
    {
        "week" => (date.DayNumber - new DateOnly(2000, 1, 3).DayNumber) / 7,
        "month" => date.Year * 12 + date.Month - 1,
        "quarter" => date.Year * 4 + (date.Month - 1) / 3,
        _ => date.Year
    };
}



