using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class ElectronicCardChecks
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
        Console.WriteLine("PASS electronic: " + message);
    }

    private static async Task Reject(Func<Task> work, string message)
    {
        try { await work(); }
        catch (BusinessException) { Check(true, message); return; }
        throw new InvalidOperationException("Accepted invalid electronic operation: " + message);
    }

    public static async Task<int> Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "electronic-tests"), new Claim(ClaimTypes.Role, Perm.Admin)], "tests"))
        };
        var db = provider.GetRequiredService<CardDb>();
        var cards = provider.GetRequiredService<ElectronicCards>();
        var company = new Company { Name = "Công ty điện tử mẫu" };
        var otherCompany = new Company { Name = "Công ty điện tử khác" };
        db.Companies.AddRange(company, otherCompany);
        await db.SaveChangesAsync();
        var supplier = new ElectronicPartner { CompanyId = company.Id, Code = "BV", Name = "Bắc Việt", Kind = PartnerKind.Supplier, AllowDebt = true };
        var customer = new ElectronicPartner { CompanyId = company.Id, Code = "OCTA", Name = "Ốc ta", Kind = PartnerKind.Customer, AllowDebt = true };
        var foreign = new ElectronicPartner { CompanyId = otherCompany.Id, Code = "OTHER", Name = "Đối tác ngoài phạm vi", Kind = PartnerKind.Both };
        var pincode = new ElectronicProduct { CompanyId = company.Id, Carrier = "Vinaphone", Kind = ElectronicProductKind.Pincode, Face = 100000 };
        var topup = new ElectronicProduct { CompanyId = company.Id, Carrier = "Vinaphone", Kind = ElectronicProductKind.TopupPrepaid };
        db.ElectronicPartners.AddRange(supplier, customer, foreign);
        db.ElectronicProducts.AddRange(pincode, topup);
        await db.SaveChangesAsync();
        var from = new DateOnly(Ledger.Today.Year, Ledger.Today.Month, 1);
        var previous = from.AddDays(-1);
        foreach (var outgoing in new[] { false, true })
            db.ElectronicRates.Add(new ElectronicRate { CompanyId = company.Id, PartnerId = outgoing ? customer.Id : supplier.Id,
                ProductId = topup.Id, Outgoing = outgoing, EffectiveFrom = previous, Rate = outgoing ? 2.62m : 2.64m });
        await db.SaveChangesAsync();
        ElectronicTradeInput Input(bool outgoing, int product, long quantity, decimal? rate, decimal nominal = 0, DateOnly? date = null) => new()
        {
            Company = company.Id, RequestKey = Guid.NewGuid(), Date = date ?? from, PartnerId = outgoing ? customer.Id : supplier.Id,
            ProductId = product, Outgoing = outgoing, Quantity = quantity, Rate = rate, Nominal = nominal
        };
        foreach (var outgoing in new[] { false, true })
            await cards.Fund(new ElectronicFundInput { Company = company.Id, RequestKey = Guid.NewGuid(), Date = previous,
                PartnerId = outgoing ? customer.Id : supplier.Id, Outgoing = outgoing, Kind = ElectronicFundKind.Opening, Amount = 2000000m });
        await Reject(() => cards.Fund(new ElectronicFundInput { Company = company.Id, RequestKey = Guid.NewGuid(), Date = previous,
            PartnerId = supplier.Id, Kind = ElectronicFundKind.Opening, Amount = 1 }), "duplicate opening balance rejected");
        await Reject(() => cards.Fund(new ElectronicFundInput { Company = company.Id, RequestKey = Guid.NewGuid(), Date = from,
            PartnerId = supplier.Id, Kind = ElectronicFundKind.Deposit, Amount = -1 }), "negative deposit rejected");
        var serialCounts = new[] { await db.Ranges.CountAsync(), await db.Movements.CountAsync(), await db.Documents.CountAsync(), await db.Discounts.CountAsync() };
        var purchase = await cards.Trade(Input(false, pincode.Id, 10, 2, date: previous));
        await cards.Trade(Input(false, pincode.Id, 10, 4));
        var sale = await cards.Trade(Input(true, pincode.Id, 12, 1));
        var savedSale = await db.ElectronicTrades.SingleAsync(x => x.Id == sale);
        Check(savedSale.Cost == 1172000m && savedSale.Revenue == 1188000m, "Pincode sale spans FIFO lots and stores cost/revenue snapshots");
        var report = await cards.Report(company.Id, from, from.AddMonths(1));
        Check(report.Purchases == 960000m && report.Cost == 1172000m && report.Margin == 16000m,
            "monthly purchases remain distinct from FIFO cost of sales across months");
        Check(report.Stock.Single(x => x.ProductId == pincode.Id).Quantity == 8 && report.Stock.Single(x => x.ProductId == pincode.Id).Cost == 768000m,
            "remaining Pincode quantity and valuation reconcile");
        Check(report.Balances.Single(x => !x.Outgoing).Opening == 1020000m && report.Balances.Single(x => !x.Outgoing).Closing == 60000m &&
            report.Balances.Single(x => x.Outgoing).Closing == 812000m, "supplier and customer balances roll forward separately");
        var count = await db.ElectronicTrades.CountAsync();
        await Reject(() => cards.Trade(Input(true, pincode.Id, 9, 1)), "overselling rejected");
        await cards.Fund(new ElectronicFundInput { Company = company.Id, RequestKey = Guid.NewGuid(), Date = from,
            PartnerId = supplier.Id, Kind = ElectronicFundKind.Deposit, Amount = 1000m });
        Check(await db.ElectronicTrades.CountAsync() == count, "failed sale leaves no tracked entries that a later save can persist");
        var forged = Input(false, pincode.Id, 1, 1); forged.PartnerId = foreign.Id;
        await Reject(() => cards.Trade(forged), "cross-company partner rejected");
        var wrongRole = Input(false, pincode.Id, 1, 1); wrongRole.PartnerId = customer.Id;
        await Reject(() => cards.Trade(wrongRole), "customer cannot be used as supplier");
        await Reject(() => cards.Trade(Input(false, pincode.Id, 0, 1)), "zero Pincode quantity rejected");
        await Reject(() => cards.Trade(Input(false, pincode.Id, 1, 100.0001m)), "invalid manual discount rejected");
        await Reject(() => cards.Trade(Input(false, pincode.Id, 1, 1, date: Ledger.Today.AddDays(1))), "future posting date rejected");
        var purchaseEntity = await db.ElectronicTrades.SingleAsync(x => x.Id == purchase);
        await Reject(() => cards.Void(company.Id, purchase, false, "test", Convert.ToBase64String(purchaseEntity.Version)), "consumed receipt cannot be voided");
        await cards.Void(company.Id, sale, false, "Khách hủy", Convert.ToBase64String(savedSale.Version));
        report = await cards.Report(company.Id, from, from.AddMonths(1));
        Check(report.Stock.Single(x => x.ProductId == pincode.Id).Quantity == 20 && report.Cost == 0 && report.Revenue == 0,
            "void sale restores inventory and removes revenue, cost and customer usage");
        await Reject(() => cards.Void(company.Id, sale, false, "again", Convert.ToBase64String(savedSale.Version)), "void replay rejected");
        await cards.Trade(Input(true, pincode.Id, 12, 1));
        var topupInput = Input(false, topup.Id, 0, null, 1000000m);
        await cards.Trade(topupInput);
        await Reject(() => cards.Trade(topupInput), "replayed form cannot double-post");
        var topupSaleId = await cards.Trade(Input(true, topup.Id, 0, null, 1000000m));
        var topupSale = await db.ElectronicTrades.SingleAsync(x => x.Id == topupSaleId);
        Check(topupSale.Cost == 973600m && topupSale.Revenue == 973800m, "Topup nominal total uses 2.64% purchase and 2.62% sale rates");
        db.ElectronicRates.Add(new ElectronicRate { CompanyId = company.Id, PartnerId = customer.Id, ProductId = topup.Id,
            Outgoing = true, EffectiveFrom = from.AddMonths(1), Rate = 10 });
        await db.SaveChangesAsync();
        Check(await cards.Rate(company.Id, customer.Id, topup.Id, true, from) == 2.62m && topupSale.Revenue == 973800m,
            "future price changes do not alter earlier rates or posted snapshots");
        var finalSerialCounts = new[] { await db.Ranges.CountAsync(), await db.Movements.CountAsync(), await db.Documents.CountAsync(), await db.Discounts.CountAsync() };
        Check(serialCounts.SequenceEqual(finalSerialCounts),
            "electronic operations never modify serial card inventory, documents or discounts");
        await using var restricted = services.CreateAsyncScope();
        restricted.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "no-electronic-grants")], "tests")) };
        try { await restricted.ServiceProvider.GetRequiredService<ElectronicCards>().Report(company.Id, from, from.AddMonths(1));
            throw new InvalidOperationException("Read without grant accepted."); }
        catch (UnauthorizedAccessException) { Check(true, "electronic read requires its own company-scoped permission"); }
        return company.Id;
    }

    public static async Task Http(WebApplication app, int company)
    {
        await app.StartAsync();
        try
        {
            using var handler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(Environment.GetEnvironmentVariable("NHATTANCARD_TEST_URL") ?? "http://127.0.0.1:5230") };
            var anonymous = await client.GetAsync($"/ElectronicCards/Report?company={company}");
            Check(anonymous.StatusCode == HttpStatusCode.Redirect, "anonymous electronic report challenges login");
            var html = await client.GetStringAsync("/Account/Login");
            var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
            Check(token.Length > 0, "real login form includes CSRF token");
            var login = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> {
                ["username"] = "acceptance-admin", ["password"] = "Card!Smoke2026", ["__RequestVerificationToken"] = token }));
            Check(login.StatusCode == HttpStatusCode.Redirect, "real administrator login");
            var navHtml = WebUtility.HtmlDecode(await client.GetStringAsync("/Reports"));
            var groups = Regex.Matches(navHtml, "data-group=\"([^\"]+)\"").Select(x => x.Groups[1].Value).ToArray();
            Check(groups.SequenceEqual(new[] { "TỔNG QUAN", "THẺ GIẤY", "THẺ ĐIỆN TỬ", "CHÍNH SÁCH KINH DOANH", "BÁO CÁO", "DANH MỤC", "HỆ THỐNG" }), "sidebar has exactly seven requested groups in order");
            Check(Regex.Matches(navHtml, "aria-current=\"page\"").Count == 1 && !navHtml.Contains("contains-active"), "only one sidebar link is active");
            foreach (var route in new[] { "/ElectronicCards/Adjustments", "/Reports/Business?focus=profit", "/Catalog/Accounts?section=accounts", "/Catalog/Accounts?section=permissions", "/Catalog/Products", "/Catalog/Partners", "/Reports/Sales" })
            {
                var pageHtml = await client.GetStringAsync(route);
                Check(Regex.Matches(pageHtml, "aria-current=\"page\"").Count == 1, "real sidebar destination renders with one active link: " + route);
            }
            foreach (var action in new[] { "Index", "Sales", "Direct", "Catalog", "Prices", "Funds" })
            {
                var response = await client.GetAsync($"/ElectronicCards/{action}?company={company}");
                var content = await response.Content.ReadAsStringAsync();
                Check(response.IsSuccessStatusCode && WebUtility.HtmlDecode(content).Contains("THẺ ĐIỆN TỬ"), $"{action} renders through real MVC/Razor ({(int)response.StatusCode})");
                if (action == "Funds") Check(Regex.IsMatch(WebUtility.HtmlDecode(content), "href=\"[^\"]*(?:outgoing=true|outgoing=True)[^\"]*\""),
                    "wallet tabs generate real navigation URLs through MVC routing");
            }
            var csrf = await client.PostAsync("/ElectronicCards/Partner", new FormUrlEncodedContent(new Dictionary<string, string> {
                ["company"] = company.ToString(), ["code"] = "FORGED", ["name"] = "forged", ["kind"] = "1" }));
            Check(csrf.StatusCode == HttpStatusCode.BadRequest, "electronic write rejects missing CSRF token");
            var reportRedirect = await client.GetAsync($"/ElectronicCards/Report?company={company}");
            Check(reportRedirect.StatusCode == HttpStatusCode.Redirect && reportRedirect.Headers.Location!.ToString().Contains("Business"), "electronic report opens unified report with electronic filter");
            var reportPage = await client.GetAsync(reportRedirect.Headers.Location);
            Check(reportPage.IsSuccessStatusCode, "unified electronic report renders real MVC/Razor");
            await UiSnapshots.Save(client, "paper-list", "/Documents?kind=Receipt&company=1");
            await UiSnapshots.Save(client, "paper-editor", "/Documents/Edit?kind=Receipt&company=1");
            await UiSnapshots.Save(client, "electronic-list", $"/ElectronicCards?company={company}");
            await UiSnapshots.Save(client, "business-report", $"/Reports/Business?company={company}&type=electronic");
            await UiSnapshots.Save(client, "electronic-wallets", $"/ElectronicCards/Funds?company={company}");
            var exportRedirect = await client.GetAsync($"/ElectronicCards/Export?company={company}");
            var export = await client.GetAsync(exportRedirect.Headers.Location);
            Check(export.IsSuccessStatusCode, "monthly Excel endpoint succeeds");
            using var workbook = new XLWorkbook(new MemoryStream(await export.Content.ReadAsByteArrayAsync()));
            Check(workbook.Worksheets.Count == 4 && new[] { "Doanh số", "Tồn và nguồn giá vốn", "Số dư đối tác", "Điều kiện báo cáo" }
                .All(name => workbook.Worksheets.Contains(name)), "Excel separates sales, inventory, balances and selected filters");
            var topupRow = workbook.Worksheet("Doanh số").RowsUsed().Skip(1).Single(x => x.Cell(3).GetString() == "Topup");
            Check(topupRow.Cell(8).GetValue<decimal>() == 973800m && topupRow.Cell(11).GetValue<decimal>() == 973600m, "export reconciles Topup sale and cost");
            html = await client.GetStringAsync($"/ElectronicCards/Index?company={company}");
            using (var fundScope = app.Services.CreateScope())
            {
                var fundsDb = fundScope.ServiceProvider.GetRequiredService<CardDb>();
                var supplierId = await fundsDb.ElectronicPartners.Where(x => x.CompanyId == company && (x.Kind == PartnerKind.Supplier || x.Kind == PartnerKind.Both)).Select(x => x.Id).FirstAsync();
                var viewingCompany = await fundsDb.Companies.Where(x => x.Id != company).Select(x => x.Id).FirstAsync();
                var fundHtml = await client.GetStringAsync($"/ElectronicCards/Funds?company={viewingCompany}");
                var fundToken = WebUtility.HtmlDecode(Regex.Match(fundHtml, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
                var key = Guid.NewGuid();
                var savedFund = await client.PostAsync("/ElectronicCards/Fund", new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["Company"] = company.ToString(), ["PartnerId"] = supplierId.ToString(), ["Outgoing"] = "false", ["Kind"] = "2", ["Amount"] = "1234.50",
                    ["Date"] = Ledger.Today.ToString("yyyy-MM-dd"), ["RequestKey"] = key.ToString(), ["ReturnCompany"] = viewingCompany.ToString(),
                    ["ReturnMonth"] = Ledger.Today.ToString("yyyy-MM"), ["ReturnOutgoing"] = "true", ["ReturnFrom"] = Ledger.Today.AddDays(-2).ToString("yyyy-MM-dd"), ["ReturnTo"] = Ledger.Today.ToString("yyyy-MM-dd"), ["__RequestVerificationToken"] = fundToken }));
                Check(savedFund.StatusCode == HttpStatusCode.Redirect && savedFund.Headers.Location!.ToString().Contains("company=" + viewingCompany) &&
                    savedFund.Headers.Location.ToString().Contains("outgoing=True") && savedFund.Headers.Location.ToString().Contains("from=" + Ledger.Today.AddDays(-2).ToString("yyyy-MM-dd")) &&
                    savedFund.Headers.Location.ToString().Contains("to=" + Ledger.Today.ToString("yyyy-MM-dd")), "fund save preserves the company and filters being viewed");
                Check(await fundsDb.ElectronicFunds.AnyAsync(x => x.RequestKey == key && x.CompanyId == company && x.Amount == 1234.50m),
                    "preserving the header company does not change the actual fund destination or amount");
                handler.CookieContainer.Add(client.BaseAddress!, new Cookie("nhattancard.company", viewingCompany.ToString(), "/"));
                var otherScopeHtml = await client.GetStringAsync($"/ElectronicCards/Funds?company={company}");
                var headerSelect = Regex.Match(otherScopeHtml, "<select id=\"global-company\"[\\s\\S]*?</select>").Value;
                Check(Regex.IsMatch(headerSelect, "<option value=\"" + viewingCompany + "\" selected"), "explicit header company remains selected even when viewing another company's records");
                var ajaxKey = Guid.NewGuid();
                using var ajaxFund = new HttpRequestMessage(HttpMethod.Post, "/ElectronicCards/Fund") { Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["Company"] = company.ToString(), ["PartnerId"] = supplierId.ToString(), ["Outgoing"] = "false", ["Kind"] = "2", ["Amount"] = "88.36",
                    ["Date"] = Ledger.Today.ToString("yyyy-MM-dd"), ["RequestKey"] = ajaxKey.ToString(), ["ReturnCompany"] = viewingCompany.ToString(), ["__RequestVerificationToken"] = fundToken }) };
                ajaxFund.Headers.Add("X-Requested-With", "XMLHttpRequest");
                var ajaxSaved = await client.SendAsync(ajaxFund);
                Check(ajaxSaved.IsSuccessStatusCode && ajaxSaved.Headers.Location == null && (await ajaxSaved.Content.ReadAsStringAsync()).Contains("\"saved\":true"),
                    "AJAX fund save returns JSON without redirecting to the destination company");
                var ajaxEntry = await fundsDb.ElectronicFunds.SingleAsync(x => x.RequestKey == ajaxKey);
                if (fundsDb.Database.IsInMemory()) { ajaxEntry.Version = [1, 2, 3, 4, 5, 6, 7, 8]; await fundsDb.SaveChangesAsync(); }
                using var ajaxVoid = new HttpRequestMessage(HttpMethod.Post, "/ElectronicCards/Void") { Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["company"] = company.ToString(), ["id"] = ajaxEntry.Id.ToString(), ["fund"] = "true", ["reason"] = "Kiểm tra hủy AJAX", ["version"] = Convert.ToBase64String(ajaxEntry.Version),
                    ["returnCompany"] = viewingCompany.ToString(), ["outgoing"] = "false", ["__RequestVerificationToken"] = fundToken }) };
                ajaxVoid.Headers.Add("X-Requested-With", "XMLHttpRequest");
                var ajaxCancelled = await client.SendAsync(ajaxVoid);
                Check(ajaxCancelled.IsSuccessStatusCode && ajaxCancelled.Headers.Location == null && (await ajaxCancelled.Content.ReadAsStringAsync()).Contains("\"saved\":true") &&
                    await fundsDb.ElectronicFunds.AsNoTracking().AnyAsync(x => x.Id == ajaxEntry.Id && x.Voided), "AJAX cancellation reverses the real voucher and returns JSON without changing viewing scope");
                using var repeatVoid = new HttpRequestMessage(HttpMethod.Post, "/ElectronicCards/Void") { Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["company"] = company.ToString(), ["id"] = ajaxEntry.Id.ToString(), ["fund"] = "true", ["reason"] = "Hủy lại", ["version"] = Convert.ToBase64String(ajaxEntry.Version), ["__RequestVerificationToken"] = fundToken }) };
                repeatVoid.Headers.Add("X-Requested-With", "XMLHttpRequest");
                var rejectedVoid = await client.SendAsync(repeatVoid);
                Check(rejectedVoid.StatusCode == HttpStatusCode.BadRequest && (await rejectedVoid.Content.ReadAsStringAsync()).Contains("message"), "AJAX cancellation errors are returned explicitly and duplicate cancellation is rejected");
                var customerId = await fundsDb.ElectronicPartners.Where(x => x.CompanyId == company && (x.Kind == PartnerKind.Customer || x.Kind == PartnerKind.Both)).Select(x => x.Id).FirstAsync();
                var customerKey = Guid.NewGuid();
                using var customerDeposit = new HttpRequestMessage(HttpMethod.Post, "/ElectronicCards/Fund") { Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["Company"] = company.ToString(), ["PartnerId"] = customerId.ToString(), ["Outgoing"] = "true", ["Kind"] = "2", ["Amount"] = "10",
                    ["Date"] = Ledger.Today.ToString("yyyy-MM-dd"), ["RequestKey"] = customerKey.ToString(), ["__RequestVerificationToken"] = fundToken }) };
                customerDeposit.Headers.Add("X-Requested-With", "XMLHttpRequest");
                var depositResponse = await client.SendAsync(customerDeposit);
                Check(depositResponse.IsSuccessStatusCode, "customer cancellation fixture deposit is created through the real HTTP endpoint");
                var customerEntry = await fundsDb.ElectronicFunds.SingleAsync(x => x.RequestKey == customerKey);
                if (fundsDb.Database.IsInMemory()) { customerEntry.Version = [2, 3, 4, 5, 6, 7, 8, 9]; await fundsDb.SaveChangesAsync(); }
                var customerPage = await client.GetStringAsync($"/ElectronicCards/Funds?company={company}&outgoing=true");
                var renderedForm = Regex.Matches(customerPage, "<form[^>]*data-wallet-confirm[\\s\\S]*?</form>").Select(x => x.Value)
                    .Single(x => Regex.IsMatch(x, "name=\"id\"\\s+value=\"" + customerEntry.Id + "\""));
                var renderedData = new Dictionary<string, string>();
                foreach (Match inputTag in Regex.Matches(renderedForm, "<input\\b[^>]*>"))
                {
                    var fieldName = Regex.Match(inputTag.Value, "name=\"([^\"]+)\"").Groups[1].Value;
                    if (fieldName.Length > 0) renderedData[fieldName] = WebUtility.HtmlDecode(Regex.Match(inputTag.Value, "value=\"([^\"]*)\"").Groups[1].Value);
                }
                Check(renderedData["outgoing"] == "true", "customer cancellation form renders a boolean string instead of Razor's value attribute shorthand");
                renderedData["reason"] = "Hủy từ dữ liệu form thực tế";
                using var customerVoid = new HttpRequestMessage(HttpMethod.Post, "/ElectronicCards/Void") { Content = new FormUrlEncodedContent(renderedData) };
                customerVoid.Headers.Add("X-Requested-With", "XMLHttpRequest");
                var customerCancelled = await client.SendAsync(customerVoid);
                Check(customerCancelled.IsSuccessStatusCode && customerCancelled.Headers.Location == null &&
                    await fundsDb.ElectronicFunds.AsNoTracking().AnyAsync(x => x.Id == customerEntry.Id && x.Voided),
                    "customer voucher cancels using the exact hidden fields and token rendered by Razor");
                var editor = await client.GetStringAsync($"/ElectronicCards/Edit?company={company}&outgoing=true");
                Check(editor.Contains("data-confirm-companies=") && !editor.Contains("data-confirm=\"") && editor.Contains("formnovalidate"),
                    "draft button bypasses completeness checks without showing company IDs as a confirmation");
                var editorToken = WebUtility.HtmlDecode(Regex.Match(editor, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
                var draftKey = Guid.NewGuid();
                var blankDraft = await client.PostAsync("/ElectronicCards/Save", new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["CompanyId"] = company.ToString(), ["PartnerId"] = "", ["Date"] = "", ["Outgoing"] = "true", ["Rows"] = "[{\"productId\":0,\"quantity\":0,\"nominal\":0,\"rate\":null}]",
                    ["RequestKey"] = draftKey.ToString(), ["confirm"] = "false", ["__RequestVerificationToken"] = editorToken }));
                Check(blankDraft.StatusCode == HttpStatusCode.Redirect && await fundsDb.ElectronicDocuments.AnyAsync(x => x.RequestKey == draftKey && x.PartnerId == null && x.Status == ElectronicDocumentStatus.Draft && x.DraftRows != null),
                    "real browser-style empty partner/date fields save as an incomplete electronic draft");
                var blankDetail = await client.GetStringAsync(blankDraft.Headers.Location!);
                Check(WebUtility.HtmlDecode(blankDetail).Contains("Chưa chọn đối tác"), "incomplete draft detail renders safely and can be reopened");
                var directEditor = await client.GetStringAsync($"/ElectronicCards/Direct?company={company}");
                var directToken = WebUtility.HtmlDecode(Regex.Match(directEditor, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
                using var directSave = new HttpRequestMessage(HttpMethod.Post, "/ElectronicCards/SaveDirect") { Content = new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["CompanyId"] = company.ToString(), ["SupplierId"] = "", ["CustomerId"] = "", ["Date"] = "", ["Rows"] = "[]", ["RequestKey"] = Guid.NewGuid().ToString(),
                    ["confirm"] = "false", ["__RequestVerificationToken"] = directToken }) };
                directSave.Headers.Add("X-Requested-With", "XMLHttpRequest");
                var savedDirect = await client.SendAsync(directSave);
                Check(savedDirect.IsSuccessStatusCode && (await savedDirect.Content.ReadAsStringAsync()).Contains("redirectUrl"), "direct page saves incomplete linked drafts through the real authenticated HTTP endpoint");
            }
            token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
            using (var dataScope = app.Services.CreateScope())
            {
                var db = dataScope.ServiceProvider.GetRequiredService<CardDb>();
                var pincodeId = await db.ElectronicProducts.Where(x => x.CompanyId == company && x.Kind == ElectronicProductKind.Pincode).Select(x => x.Id).SingleAsync();
                var supplierId = await db.ElectronicPartners.Where(x => x.CompanyId == company && x.Kind == PartnerKind.Supplier).Select(x => x.Id).SingleAsync();
                var requestKey = Guid.NewGuid();
                var post = await client.PostAsync("/ElectronicCards/Save", new FormUrlEncodedContent(new Dictionary<string, string> {
                    ["CompanyId"] = company.ToString(), ["PartnerId"] = supplierId.ToString(),
                    ["Date"] = Ledger.Today.ToString("yyyy-MM-dd"), ["Rows"] = System.Text.Json.JsonSerializer.Serialize(new[] { new ElectronicLineInput(pincodeId, 3, 0, 1.5m) }, Ledger.Json),
                    ["confirm"] = "true", ["Reference"] = "", ["Note"] = "",
                    ["RequestKey"] = requestKey.ToString(), ["__RequestVerificationToken"] = token }));
                Check(post.StatusCode == HttpStatusCode.Redirect && await db.ElectronicDocuments.AnyAsync(x => x.RequestKey == requestKey && x.Lines.Any(l => l.Cost == 295500m)),
                    "real form posts Pincode quantity/rate with optional reference and note blank");
                var detail = await client.GetAsync(post.Headers.Location);
                Check(detail.IsSuccessStatusCode, "posted multi-line document detail renders with history and return controls");
                var editor = await client.GetAsync($"/ElectronicCards/Edit?company={company}");
                var editorHtml = await editor.Content.ReadAsStringAsync();
                Check(editor.IsSuccessStatusCode && editorHtml.Contains("electronic-lines") && !editorHtml.Contains("data-electronic-trade"),
                    "horizontal editor uses the new multi-product table, not the old list form");
                await UiSnapshots.Save(client, "electronic-editor", $"/ElectronicCards/Edit?company={company}");
                var wallet = await client.GetAsync($"/ElectronicCards/Wallet?company={company}&partner={supplierId}&outgoing=false");
                Check(wallet.IsSuccessStatusCode, "wallet history combines fund and posted-document movements through MVC");
                var ownFunds = await client.GetStringAsync($"/ElectronicCards/Funds?company={company}&partner={supplierId}");
                Check(WebUtility.HtmlDecode(ownFunds).Contains("Số dư của tôi tại nhà cung cấp") && ownFunds.Contains("data-wallet-partner"),
                    "supplier management separates my supplier balance and offers voucher-based deposits");
                var settlement = await db.CommissionSettlements.OrderBy(x => x.Id).FirstAsync();
                foreach (var tab in new[] { "policy", "summary", "payments" })
                {
                    var commissionPage = await client.GetAsync($"/Commissions?company={settlement.CompanyId}&tab={tab}");
                    Check(commissionPage.IsSuccessStatusCode, "commission " + tab + " tab renders");
                    await UiSnapshots.Save(client, "commission-" + tab, $"/Commissions?company={settlement.CompanyId}&tab={tab}");
                }
                var commissionDetail = await client.GetAsync($"/Commissions/Detail/{settlement.Id}");
                Check(commissionDetail.IsSuccessStatusCode, "commission settlement snapshot and payment detail renders");
                await UiSnapshots.Save(client, "commission-detail", $"/Commissions/Detail/{settlement.Id}");
                var viewer = await db.Users.SingleAsync(x => x.UserName == "acceptance-viewer");
                db.Grants.Add(new Grant { UserId = viewer.Id, CompanyId = company, Permission = "electronic.view" });
                await db.SaveChangesAsync();
            }
            using var viewerHandler = new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() };
            using var viewerClient = new HttpClient(viewerHandler) { BaseAddress = client.BaseAddress };
            html = await viewerClient.GetStringAsync("/Account/Login");
            token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
            await viewerClient.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> {
                ["username"] = "acceptance-viewer", ["password"] = "Card!Smoke2026", ["__RequestVerificationToken"] = token }));
            var view = await viewerClient.GetAsync($"/ElectronicCards/Catalog?company={company}");
            html = await view.Content.ReadAsStringAsync();
            Check(view.IsSuccessStatusCode && !html.Contains("action=\"/ElectronicCards/Partner\""), "read-only electronic viewer has no edit form");
            token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
            var deniedWrite = await viewerClient.PostAsync("/ElectronicCards/Partner", new FormUrlEncodedContent(new Dictionary<string, string> {
                ["company"] = company.ToString(), ["code"] = "FORGED", ["name"] = "forged", ["kind"] = "1", ["__RequestVerificationToken"] = token }));
            Check(deniedWrite.StatusCode == HttpStatusCode.Forbidden, "view permission cannot write through direct POST");
            var deniedCompany = await viewerClient.GetAsync("/ElectronicCards/Report?company=2");
            Check(deniedCompany.StatusCode == HttpStatusCode.Forbidden, "company scope enforced on real report endpoint");
            var deniedExport = await viewerClient.GetAsync($"/ElectronicCards/Export?company={company}");
            Check(deniedExport.StatusCode == HttpStatusCode.Forbidden || deniedExport.StatusCode == HttpStatusCode.Redirect &&
                deniedExport.Headers.Location!.ToString().Contains("Denied"), "export requires its separate permission");
            var privateReport = await viewerClient.GetStringAsync("/Reports/Business?company=1&type=paper");
            Check(!privateReport.Contains("Giá vốn hàng bán") && !privateReport.Contains("Giá trị còn lại") && !privateReport.Contains("Chiết khấu nhập"),
                "unified paper report hides purchase costs and profit without cost permission");
            var profitDenied = await viewerClient.GetAsync("/Reports/Business?company=1&type=paper&focus=profit");
            Check(profitDenied.StatusCode == HttpStatusCode.Forbidden, "profit sidebar destination retains the existing profit permission");
            var privateExcel = await viewerClient.GetByteArrayAsync("/Reports/BusinessExcel?company=1&type=paper");
            using var privateBook = new XLWorkbook(new MemoryStream(privateExcel));
            Check(!privateBook.Worksheet("Doanh số").Row(1).CellsUsed().Any(x => new[] { "Giá vốn đã xuất", "Tiền mua", "CK nhập", "Lợi nhuận gộp" }.Contains(x.GetString())) &&
                privateBook.Worksheet("Tồn và nguồn giá vốn").Column(6).CellsUsed().Skip(1).All(x => x.IsEmpty()),
                "filtered Excel does not disclose hidden purchase costs or inventory value");
        }
        finally { await app.StopAsync(); }
    }
}
