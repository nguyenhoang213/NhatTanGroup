using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;

namespace NhatTanCard.Controllers;

[Authorize]
public class ReportsController(CardDb db, Access access, Analytics analytics) : Controller
{
    public static readonly Dictionary<string, string> Groups = new()
    {
        ["day"] = "Ngày", ["week"] = "Tuần", ["month"] = "Tháng", ["quarter"] = "Quý", ["year"] = "Năm",
        ["company"] = "Công ty", ["carrier"] = "Nhà mạng", ["product"] = "Nhà mạng và mệnh giá",
        ["partner"] = "Khách hàng", ["supplier"] = "Nguồn nhập"
    };

    public async Task<IActionResult> Index(int? company, DateOnly? from, DateOnly? to)
    {
        var period = Period(from, to, 365);
        var reportScope = (await access.Companies("report")).Where(x => company is not > 0 || x == company).ToArray();
        var stockScope = (await access.Companies("stock")).Where(x => company is not > 0 || x == company).ToArray();
        var costs = await access.Companies("cost");

        var profit = reportScope.Length > 0 && reportScope.All((await access.Companies("profit")).Contains);
        var stockCost = stockScope.Length > 0 && stockScope.All(costs.Contains);
        var today = Ledger.Today;
        var todayRows = period.Start <= today && today <= period.End
            ? await analytics.SalesGroup(reportScope, company, today, today, "") : [];
        var monthStart = today.AddDays(1 - today.Day);
        var monthRows = period.End >= monthStart ? await analytics.SalesGroup(reportScope, company,
            period.Start > monthStart ? period.Start : monthStart, period.End, "") : [];
        var periodRows = await analytics.SalesGroup(reportScope, company, period.Start, period.End, "day");
        var charts = new List<Chart>();
        if (reportScope.Length > 0)
        {
            var days = Enumerable.Range(0, period.End.DayNumber - period.Start.DayNumber + 1).Select(period.Start.AddDays).ToArray();
            var labels = days.Select(x => x.ToString("dd/MM")).ToArray();
            var byDay = periodRows.ToDictionary(x => x.Key);
            charts.Add(new("Doanh số theo thời gian", labels, days.Select((_, i) => byDay.GetValueOrDefault(i)?.Face ?? 0).ToArray()));
            var byCompany = await analytics.SalesGroup(reportScope, company, period.Start, period.End, "company");
            charts.Add(await ChartFor("Doanh số theo công ty", "company", byCompany));
            charts.Add(await ChartFor("Cơ cấu theo nhà mạng", "carrier", await analytics.SalesGroup(reportScope, company, period.Start, period.End, "carrier")));
            charts.Add(await ChartFor("Doanh số theo mệnh giá", "product", await analytics.SalesGroup(reportScope, company, period.Start, period.End, "product")));
            if (profit)
                charts.Add(new("Lợi nhuận theo thời gian", labels, days.Select((_, i) =>
                    byDay.TryGetValue(i, out var row) ? Money.Round(row.Revenue - row.Cost) : 0).ToArray()));
        }
        var stock = new List<StockRow>();
        if (stockScope.Length > 0)
        {
            charts.Insert(Math.Min(2, charts.Count), await analytics.Flow(stockScope, period.Start, period.End));
            stock = await analytics.Inventory(stockScope, company, asOf: period.End == today ? null : period.End);
        }
        var customers = await analytics.SalesGroup(reportScope, company, period.Start, period.End, "partner");
        var names = await analytics.Labels("partner");
        var top = customers.Where(x => x.Key > 0 && x.Face > 0).OrderByDescending(x => x.Face).Take(5)
            .Select(x => (names.GetValueOrDefault(x.Key, "Đối tác"), x.Face)).ToList();
        var receiptScope = await access.Companies("receipt.view");
        var saleScope = await access.Companies("sale.view");
        var transferScope = await access.Companies("transfer");
        var adjustScope = await access.Companies("adjust");
        var recent = await db.Documents.AsNoTracking().Where(x => x.ConfirmedAt != null && x.Date >= period.Start && x.Date <= period.End &&
            (company == null || company == 0 || x.CompanyId == company) &&
            (x.Kind == DocumentKind.Receipt ? receiptScope.Contains(x.CompanyId) : x.Kind == DocumentKind.Sale ? saleScope.Contains(x.CompanyId) :
                x.Kind == DocumentKind.TransferOut || x.Kind == DocumentKind.TransferIn ? transferScope.Contains(x.CompanyId) :
                adjustScope.Contains(x.CompanyId))).OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).Take(7)
            .Select(x => new RecentRow(x.Id, x.Number, x.Kind, x.Date, x.Company.Name)).ToListAsync();
        ViewBag.ReportAvailable = reportScope.Length > 0;
        ViewBag.StockAvailable = stockScope.Length > 0;
        ViewBag.Companies = await Options(await access.Companies());
        return View(new DashboardData(company, period.Start, period.End, Totals.From(periodRows), Totals.From(todayRows),
            Totals.From(monthRows), stockCost, profit, stock.Sum(x => x.Quantity), stock.Sum(x => x.Value), stock, charts, top, recent));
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



