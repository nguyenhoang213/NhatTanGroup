using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Controllers;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

// Render actual controllers/Razor against localhost using a read-only test principal.
// Does not create a login, cookie, user, server, or business record in the running application.
internal static class LocalUiChecks
{
    public static async Task Run(IServiceProvider services)
    {
        var descriptors = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToList();
        async Task Render<T>(string name, string action, string path, Func<T, Task<IActionResult>> run) where T : Controller
        {
            var controllerName = typeof(T).Name.Replace("Controller", "");
            var descriptor = descriptors.Single(x => x.ControllerName == controllerName && x.ActionName == action);
            var context = new DefaultHttpContext { RequestServices = services, User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.Name, "Kiểm tra giao diện localhost"), new Claim(ClaimTypes.Role, Perm.Admin)], "local-read-only")) };
            var parts = path.Split('?', 2); context.Request.Path = parts[0];
            if (parts.Length == 2) context.Request.QueryString = new QueryString("?" + parts[1]);
            context.Request.Scheme = "http"; context.Request.Host = new HostString("127.0.0.1", 5081);
            context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(descriptor), "read-only-render"));
            context.Response.Body = new MemoryStream();
            services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
            using var controller = ActivatorUtilities.CreateInstance<T>(services);
            controller.ControllerContext = new ControllerContext { HttpContext = context, ActionDescriptor = descriptor, RouteData = new RouteData() };
            controller.RouteData.Values["controller"] = controllerName; controller.RouteData.Values["action"] = action;
            var result = await run(controller);
            if (result is not ViewResult view) throw new InvalidOperationException($"Expected real view at {path}, got {result.GetType().Name}");
            await view.ExecuteResultAsync(controller.ControllerContext);
            context.Response.Body.Position = 0;
            var html = await new StreamReader(context.Response.Body).ReadToEndAsync();
            if (action != "Export" && (!html.Contains("nav-group") || !html.Contains("main class=\"content\""))) throw new InvalidOperationException("Missing rendered sidebar/content.");
            await UiSnapshots.SaveHtml(name, html);
            Console.WriteLine("PASS localhost UI: " + path);
        }
        await Render<ReportsController>("local-dashboard", "Index", "/Reports", c => c.Index(null, null, null));
        await Render<ElectronicCardsController>("local-electronic", "Index", "/ElectronicCards", c => c.Index(new ElectronicFilter()));
        await Render<ElectronicCardsController>("local-adjustments", "Adjustments", "/ElectronicCards/Adjustments", c => c.Adjustments(new ElectronicFilter()));
        await Render<ElectronicCardsController>("local-funds", "Funds", "/ElectronicCards/Funds", c => c.Funds(null, null));
        await Render<ElectronicCardsController>("local-funds-customer", "Funds", "/ElectronicCards/Funds?outgoing=true", c => c.Funds(null, null, 1, true));
        await Render<ElectronicCardsController>("local-electronic-prices", "Prices", "/ElectronicCards/Prices", c => c.Prices(null, null));
        await Render<ElectronicCardsController>("local-electronic-editor", "Edit", "/ElectronicCards/Edit?company=1&outgoing=true", c => c.Edit(company: 1, outgoing: true));
        await Render<ElectronicCardsController>("local-electronic-direct", "Direct", "/ElectronicCards/Direct?company=1", c => c.Direct(company: 1));
        await Render<ReportsController>("local-paper-report", "Sales", "/Reports/Sales", c => c.Sales(null, null, null));
        await Render<ReportsController>("local-electronic-report", "Business", "/Reports/Business?type=electronic", c => c.Business(new BusinessFilter { Type = "electronic" }, null));
        await Render<ReportsController>("local-profit", "Business", "/Reports/Business?focus=profit", c => c.Business(new BusinessFilter { Focus = "profit" }, null));
        await Render<CatalogController>("local-products", "Products", "/Catalog/Products", c => c.Products(null));
        await Render<CatalogController>("local-partners", "Partners", "/Catalog/Partners", c => c.Partners(null));
        await Render<DocumentsController>("local-paper-sale-editor", "Edit", "/Documents/Edit?kind=Sale&company=1", c => c.Edit(kind: NhatTanCard.Models.DocumentKind.Sale, company: 1));
        await Render<CatalogController>("local-accounts", "Accounts", "/Catalog/Accounts?section=accounts", c => c.Accounts(null, "accounts"));
        await Render<CatalogController>("local-permissions", "Accounts", "/Catalog/Accounts?section=permissions", c => c.Accounts(null, "permissions"));
        await Render<CommissionsController>("local-commission", "Index", "/Commissions?tab=policy", c => c.Index(null, null, null, "policy"));
        foreach (var type in new[] { "paper", "pincode", "topup" })
        foreach (var outgoing in new[] { false, true })
            await Render<ReportsController>($"local-statistics-{type}-{(outgoing ? "out" : "in")}", "Statistics", $"/Reports/Statistics?type={type}&outgoing={outgoing}",
                c => c.Statistics(new StatisticsFilter { Type = type, Outgoing = outgoing }));
        var handoverId = await services.GetRequiredService<CardDb>().Documents.AsNoTracking()
            .Where(x => x.Kind == DocumentKind.Sale && x.ConfirmedAt != null).OrderByDescending(x => x.Id)
            .Select(x => (int?)x.Id).FirstOrDefaultAsync();
        if (handoverId.HasValue)
        {
            await Render<DocumentsController>("local-handover", "Export", $"/Documents/Export/{handoverId}?format=print&handover=true",
                c => c.Export(handoverId.Value, "print", true));
            await Render<DocumentsController>("local-paper-posted-edit", "Edit", $"/Documents/Edit/{handoverId}", c => c.Edit(handoverId.Value));
            var db = services.GetRequiredService<CardDb>();
            var document = await db.Documents.AsNoTracking().Include(x => x.Lines).SingleAsync(x => x.Id == handoverId.Value);
            var results = await services.GetRequiredService<SaleStock>().Check(document.CompanyId, document.Date,
                document.Lines.Select(x => new LineInput(x.ProductId, x.Start, x.End, x.Rate)).ToArray(), document.Id);
            if (results.Sum(x => x.Valid) != document.Lines.Sum(x => x.Quantity)) throw new Exception("Posted sale serial check did not recognize current own serials.");
            Console.WriteLine("PASS localhost: posted paper sale serial check translates to SQL and recognizes its current serials");
        }
        var directId = await services.GetRequiredService<CardDb>().ElectronicDocuments.AsNoTracking().Where(x => x.DirectGroupKey != null && x.Status == ElectronicDocumentStatus.Posted).Select(x => (int?)x.Id).FirstOrDefaultAsync();
        if (directId.HasValue) await Render<ElectronicCardsController>("local-direct-posted-edit", "Direct", $"/ElectronicCards/Direct?id={directId}", c => c.Direct(id:directId.Value));
    }
}
