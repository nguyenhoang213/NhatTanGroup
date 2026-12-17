using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

// Read-only smoke checks against the existing localhost DB. No migrations or fixture writes.
internal static class LocalDatabaseChecks
{
    private static void Check(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
        Console.WriteLine("PASS localhost: " + message);
    }

    public static async Task Run(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider; var db = services.GetRequiredService<CardDb>();
        Check(db.Database.GetDbConnection().DataSource == "localhost" && db.Database.GetDbConnection().Database == "NhatTanCard_DB", "existing localhost/NhatTanCard_DB only");
        Check(await db.Database.CanConnectAsync(), "Windows-authenticated SQL connection");
        Check(!(await db.Database.GetPendingMigrationsAsync()).Any(), "database schema matches all migrations");
        services.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext {
            RequestServices = services, User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "localhost-read-check"),
                new Claim(ClaimTypes.Role, Perm.Admin)], "read-only-check")) };
        var companies = await db.Companies.AsNoTracking().Select(x => x.Id).ToArrayAsync();
        var before = (await db.Documents.CountAsync(), await db.Movements.CountAsync(), await db.Ranges.CountAsync(), await db.ElectronicDocuments.CountAsync());
        var reports = services.GetRequiredService<BusinessReports>();
        var first = Ledger.Today.AddYears(-1);
        foreach (var type in new[] { "all", "paper", "electronic", "topup", "pincode" })
        {
            var report = await reports.Read(new BusinessFilter { From = first, To = Ledger.Today, Type = type });
            Check(report.Facts.All(x => companies.Contains(x.CompanyId)), type + " report executes real SQL within company scope");
        }
        var partner = await db.Partners.AsNoTracking().Select(x => (int?)x.Id).FirstOrDefaultAsync();
        var product = await db.Products.AsNoTracking().Select(x => (int?)x.Id).FirstOrDefaultAsync();
        foreach (var company in companies)
        {
            _ = await reports.Read(new BusinessFilter { Company = company, From = first, To = Ledger.Today, Supplier = partner, Customer = partner,
                Product = product.HasValue ? "paper:" + product : null });
            Check(true, "supplier/customer/product filters execute SQL for company " + company);
            _ = await services.GetRequiredService<ElectronicCards>().Report(company, first, Ledger.Today.AddDays(1));
            _ = await services.GetRequiredService<ElectronicCommissions>().Summary([company], first, Ledger.Today);
            _ = await services.GetRequiredService<ElectronicCommissions>().Finance([company], first, Ledger.Today);
            Check(true, "electronic stock, wallets and commissions execute SQL for company " + company);
        }
        var analytics = services.GetRequiredService<Analytics>();
        var documents = ActivatorUtilities.CreateInstance<NhatTanCard.Controllers.DocumentsController>(services);
        documents.ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = services.GetRequiredService<IHttpContextAccessor>().HttpContext! };
        foreach (var sort in new[] { "date_desc", "date_asc", "face_desc", "face_asc", "number_asc", "number_desc" })
            Check(await documents.Index(status: "confirmed", from: first, to: Ledger.Today, sort: sort) is Microsoft.AspNetCore.Mvc.ViewResult,
                "document filters and sort execute SQL: " + sort);
        foreach (var group in NhatTanCard.Controllers.ReportsController.Groups.Keys)
            _ = await analytics.SalesGroup(companies, null, first, Ledger.Today, group);
        Check(true, "all existing paper report groupings execute SQL");
        var fundController = ActivatorUtilities.CreateInstance<NhatTanCard.Controllers.ElectronicCardsController>(services);
        fundController.ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = services.GetRequiredService<IHttpContextAccessor>().HttpContext! };
        foreach (var outgoing in new[] { false, true })
        foreach (var page in new[] { 1, 2 })
        {
            var result = (Microsoft.AspNetCore.Mvc.ViewResult)await fundController.Funds(null, null, page, outgoing, from: first, to: Ledger.Today);
            var history = (ElectronicPage)result.Model!;
            Check(history.BalanceEvents.All(x => x.BalanceBefore + x.EffectiveAmount == x.BalanceAfter), $"wallet opening/change/closing executes SQL: outgoing={outgoing}, page={page}");
            if (page == 1) Check(history.BalanceEvents.GroupBy(x => new { x.CompanyId, x.PartnerId }).All(g =>
                g.First().BalanceAfter == history.Report.Balances.Single(x => x.CompanyId == g.Key.CompanyId && x.PartnerId == g.Key.PartnerId && x.Outgoing == outgoing).Closing),
                "wallet event closing matches independently calculated account closing: outgoing=" + outgoing);
        }
        Check(!await db.ElectronicTrades.AnyAsync(x => x.DocumentId <= 0), "electronic details have document headers");
        Check(db.ChangeTracker.Entries().All(x => x.State is EntityState.Unchanged or EntityState.Detached), "smoke check has no pending writes");
        Check(before == (await db.Documents.CountAsync(), await db.Movements.CountAsync(), await db.Ranges.CountAsync(), await db.ElectronicDocuments.CountAsync()),
            "paper/electronic document and inventory counts unchanged");
        if (Environment.GetEnvironmentVariable("NHATTANCARD_CAPTURE_UI") == "1") await LocalUiChecks.Run(services);
    }
}
