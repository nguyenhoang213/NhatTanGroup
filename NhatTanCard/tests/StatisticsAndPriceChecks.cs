using System.Security.Claims;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Controllers;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class StatisticsAndPriceChecks
{
    sealed class FixtureUrls : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new();
        public string? Action(Microsoft.AspNetCore.Mvc.Routing.UrlActionContext context) => "/ElectronicCards/Prices";
        public string? Content(string? path) => path;
        public bool IsLocalUrl(string? url) => true;
        public string? Link(string? route, object? values) => "/";
        public string? RouteUrl(Microsoft.AspNetCore.Mvc.Routing.UrlRouteContext context) => "/";
    }
    static void Check(bool value, string label) { if (!value) throw new Exception(label); Console.WriteLine("PASS statistics/prices: " + label); }
    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope(); var sp = scope.ServiceProvider;
        var context = new DefaultHttpContext { RequestServices = sp, User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.Name, "statistics-checks"), new Claim(ClaimTypes.Role, Perm.Admin)], "tests")) };
        sp.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        var db = sp.GetRequiredService<CardDb>();
        var company = await db.Companies.SingleAsync(x => x.Name == "Amendment company");
        var reports = ActivatorUtilities.CreateInstance<ReportsController>(sp); reports.ControllerContext = new ControllerContext { HttpContext = context };
        async Task<PartnerStatistics> Read(string type, bool outgoing) => (PartnerStatistics)((ViewResult)await reports.Statistics(new StatisticsFilter {
            Company = company.Id, Type = type, Outgoing = outgoing, From = Ledger.Today, To = Ledger.Today })).Model!;
        var sale = await Read("topup", true); var purchase = await Read("topup", false); var paper = await Read("paper", true);
        Check(sale.Facts.Sum(x => x.Nominal) == 150000 && sale.Facts.Sum(x => x.Amount) == 145500 && purchase.Facts.Sum(x => x.Nominal) == 200000 && purchase.Facts.Sum(x => x.Amount) == 188000,
            "Topup statistics exclude cancelled and superseded lines and separate purchases from sales");
        Check(paper.Facts.Sum(x => x.Quantity) == 3 && paper.Facts.Sum(x => x.Amount) == 291000,
            "paper statistics report the revised customer sale exactly once");
        var documents = ActivatorUtilities.CreateInstance<DocumentsController>(sp);
        documents.ControllerContext = new ControllerContext { HttpContext = context };
        var paperCustomer = paper.Facts.First().PartnerId;
        var filteredSales = (List<DocumentListRow>)((ViewResult)await documents.Index(DocumentKind.Sale, company.Id, status: "confirmed", partner: paperCustomer,
            from: Ledger.Today, to: Ledger.Today, sort: "face_desc")).Model!;
        Check(filteredSales.Count == 1 && filteredSales[0].Face == 300000m && filteredSales[0].Confirmed,
            "document list combines company, partner, confirmed status and inclusive date filters");
        var draftRows = (List<DocumentListRow>)((ViewResult)await documents.Index(DocumentKind.Sale, company.Id, status: "draft")).Model!;
        Check(draftRows.Count == 0, "draft filter excludes confirmed paper documents");
        var sortedSales = (List<DocumentListRow>)((ViewResult)await documents.Index(DocumentKind.Sale, sort: "face_desc")).Model!;
        Check(sortedSales.Select(x => x.Face).Distinct().Count() > 1 && sortedSales.Select(x => x.Face).SequenceEqual(sortedSales.OrderByDescending(x => x.Face).Select(x => x.Face)),
            "document nominal sorting applies before pagination");
        Check(await documents.Index(from: Ledger.Today, to: Ledger.Today.AddDays(-1)) is BadRequestObjectResult,
            "document list rejects reversed date ranges");
        async Task<DashboardData> Dashboard(string type) => (DashboardData)((ViewResult)await reports.Index(company.Id, Ledger.Today, Ledger.Today, type)).Model!;
        var dashboard = await Dashboard("all");
        var paperDashboard = await Dashboard("paper");
        var topupDashboard = await Dashboard("topup");
        var pinDashboard = await Dashboard("pincode");
        Check(dashboard.Period.Face == 450000m && dashboard.Period.Revenue == 436500m &&
            paperDashboard.Period.Face == 300000m && topupDashboard.Period.Face == 150000m && pinDashboard.Period.Face == 0,
            "dashboard totals combine paper and electronic sales once and respect product type filters");
        Check(topupDashboard.Stock.Count == 0 && topupDashboard.Quantity == 0 &&
            topupDashboard.ElectronicStock.Sum(x => x.Nominal) == 50000m && topupDashboard.Recent.Count > 0 && topupDashboard.Recent.All(x => x.Electronic),
            "Topup dashboard shows remaining nominal separately from card counts and routes electronic recent vouchers correctly");
        Check(dashboard.Profit && dashboard.ProjectedCommission + dashboard.ClosedCommission == 1455m &&
            dashboard.Period.Profit == 10500m && dashboard.ProfitAfterCommission == 9045m,
            $"dashboard profit deducts projected and closed commission once from gross profit (visible={dashboard.Profit}, fees={dashboard.ProjectedCommission + dashboard.ClosedCommission}, gross={dashboard.Period.Profit}, net={dashboard.ProfitAfterCommission})");
        var electronicFlow = topupDashboard.Charts.Single(x => x.Title == "Nhập – xuất Topup và Pincode");
        Check(electronicFlow.Unit == "đ" && electronicFlow.Values.Sum() == 200000m && electronicFlow.Secondary!.Sum() == 150000m &&
            !paperDashboard.Charts.Any(x => x.Title == electronicFlow.Title),
            "electronic import/export chart uses nominal money, revised postings and current product scope");
        var digitalViewer = new CardUser { UserName = "dashboard-digital-viewer" };
        db.Users.Add(digitalViewer);
        db.Grants.Add(new Grant { UserId = digitalViewer.Id, CompanyId = company.Id, Permission = "electronic.view" });
        await db.SaveChangesAsync();
        await using (var viewerScope = services.CreateAsyncScope())
        {
            var viewerServices = viewerScope.ServiceProvider;
            var viewerContext = new DefaultHttpContext { RequestServices = viewerServices, User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, digitalViewer.Id), new Claim(ClaimTypes.Name, digitalViewer.UserName)], "tests")) };
            viewerServices.GetRequiredService<IHttpContextAccessor>().HttpContext = viewerContext;
            var viewerReports = ActivatorUtilities.CreateInstance<ReportsController>(viewerServices);
            viewerReports.ControllerContext = new ControllerContext { HttpContext = viewerContext };
            var restrictedDashboard = (DashboardData)((ViewResult)await viewerReports.Index(company.Id, Ledger.Today, Ledger.Today)).Model!;
            Check(restrictedDashboard.Period.Face == 150000m && restrictedDashboard.Period.Revenue == 145500m && restrictedDashboard.Stock.Count == 0 &&
                restrictedDashboard.Recent.All(x => x.Electronic) && !restrictedDashboard.Profit,
                "electronic-only viewers get a populated dashboard without paper data or commission-derived profit");
        }
        sp.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
        var file = (FileContentResult)await reports.StatisticsExcel(new StatisticsFilter { Company = company.Id, Type = "topup", Outgoing = true, From = Ledger.Today, To = Ledger.Today });
        using var book = new XLWorkbook(new MemoryStream(file.FileContents));
        Check(book.Worksheets.Count == 3 && book.Worksheet(1).Cell(2, 8).GetValue<decimal>() == 145500 && book.Worksheet(2).Cell(3, 6).GetValue<decimal>() == 145500,
            "statistics Excel has matching numeric summary and daily matrix worksheets");
        var dateHeader = book.Worksheet(2).Cell(1, 5);
        Check(dateHeader.DataType == XLDataType.DateTime && dateHeader.GetDateTime().Date == Ledger.Today.ToDateTime(TimeOnly.MinValue) &&
            dateHeader.Style.NumberFormat.Format == "dd/MM/yyyy" && book.Worksheet(2).Cell(3, 6).Style.NumberFormat.Format == "#,##0.####",
            "saved statistics Excel preserves date headers while formatting amounts as numbers");
        var emptyRangeFile = (FileContentResult)await reports.StatisticsExcel(new StatisticsFilter { Company = company.Id, Type = "topup", Outgoing = true,
            From = new DateOnly(2025, 12, 31), To = new DateOnly(2026, 1, 2) });
        using var emptyRangeBook = new XLWorkbook(new MemoryStream(emptyRangeFile.FileContents));
        Check(Enumerable.Range(0, 3).All(i => {
            var cell = emptyRangeBook.Worksheet(2).Cell(1, 5 + 2 * i);
            return cell.GetDateTime().Date == new DateTime(2025, 12, 31).AddDays(i) && cell.Style.NumberFormat.Format == "dd/MM/yyyy";
        }), "empty statistics export preserves consecutive dates across a year boundary");
        var supplier = await db.ElectronicPartners.SingleAsync(x => x.CompanyId == company.Id && x.Code == "A-S");
        var product = await db.ElectronicProducts.FirstAsync(x => x.CompanyId == company.Id && x.Kind == ElectronicProductKind.TopupPrepaid);
        var prices = ActivatorUtilities.CreateInstance<ElectronicCardsController>(sp); prices.ControllerContext = new ControllerContext { HttpContext = context };
        // Url generation is not needed to validate the returned JSON in these isolated fixture checks.
        prices.Url = new FixtureUrls();
        var from = Ledger.Today;
        var rows = JsonSerializer.Serialize(new[] { new ElectronicPriceEdit(product.Id, 5.55m, null) }, Ledger.Json);
        Check(await prices.PriceGrid(company.Id, supplier.Id, false, from, null, from, rows) is JsonResult, "bulk electronic pricing accepts a valid supplier/product configuration");
        var rate = await db.ElectronicRates.SingleAsync(x => x.CompanyId == company.Id && x.ProductId == product.Id);
        rows = JsonSerializer.Serialize(new[] { new ElectronicPriceEdit(product.Id, 6m, rate.Id, 5.55m) }, Ledger.Json);
        Check(await prices.PriceGrid(company.Id, supplier.Id, false, from, null, from, rows) is JsonResult &&
            await db.ElectronicRates.CountAsync(x => x.CompanyId == company.Id && x.ProductId == product.Id) == 1 && rate.Rate == 6m,
            "same-date price edits respect the unique key and save the new rate with an audit");
        Check(await prices.PriceGrid(company.Id, supplier.Id, false, from, null, from, rows) is BadRequestObjectResult,
            "bulk pricing rejects a stale rate instead of overwriting a concurrent change");
        var foreign = await db.ElectronicProducts.FirstAsync(x => x.CompanyId != company.Id);
        rows = JsonSerializer.Serialize(new[] { new ElectronicPriceEdit(product.Id, 7m, rate.Id, 6m), new ElectronicPriceEdit(foreign.Id, 1m, null) }, Ledger.Json);
        Check(await prices.PriceGrid(company.Id, supplier.Id, false, from, null, from, rows) is BadRequestObjectResult && rate.Rate == 6m,
            "cross-company product injection rejects the entire pricing batch");
    }
}
