using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class ProductCatalogChecks
{
    private static void Check(bool valid, string label) { if (!valid) throw new InvalidOperationException(label); Console.WriteLine("PASS catalog: " + label); }
    private static async Task Reject(Func<Task> work, string label) { try { await work(); } catch (BusinessException) { Check(true, label); return; } throw new InvalidOperationException(label); }
    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope(); var provider = scope.ServiceProvider;
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.Name, "catalog-check"), new Claim(ClaimTypes.Role, Perm.Admin)], "tests")) };
        var db = provider.GetRequiredService<CardDb>(); var catalog = provider.GetRequiredService<ProductCatalog>(); var cards = provider.GetRequiredService<ElectronicCards>();
        var company = await db.Companies.OrderBy(x => x.Id).Select(x => x.Id).FirstAsync();
        var companyCount = await db.Companies.CountAsync();
        var network = new Carrier { Name = "Mạng kiểm thử danh mục" }; db.Carriers.Add(network); await db.SaveChangesAsync();
        await catalog.Save(new CatalogProductInput { Type = "topup", CarrierId = network.Id, Code = "CAT-TOP", Name = "Topup dùng chung" });
        var aliases = await db.ElectronicProducts.Where(x => x.Code == "CAT-TOP").OrderBy(x => x.Id).ToListAsync();
        var key = aliases.First().CatalogKey; var ids = aliases.Select(x => x.Id).ToArray();
        Check(aliases.Count == companyCount && aliases.All(x => x.CatalogKey == key && x.ScopeCompanyId == null), "one shared electronic definition has separate company records");
        Check((await catalog.Read("all", null, "all", "CAT-TOP", null)).Rows.Count == 1, "shared product appears once in the full-width catalog");
        await catalog.Save(new CatalogProductInput { Key = "e:" + key, Type = "topup", CarrierId = network.Id, Code = "CAT-TOP", Name = "Topup giới hạn", ScopeCompanyId = company });
        aliases = await db.ElectronicProducts.Where(x => x.CatalogKey == key).ToListAsync();
        Check(aliases.All(x => ids.Contains(x.Id)) && aliases.Count(x => x.Active) == 1 && aliases.Single(x => x.Active).CompanyId == company,
            "scope edit preserves product IDs and disables usage outside the selected company");
        await Reject(() => catalog.Save(new CatalogProductInput { Type = "topup", CarrierId = network.Id, ScopeCompanyId = company, Code = "CAT-OTHER" }), "duplicate product identity is rejected");
        await catalog.Save(new CatalogProductInput { Type = "paper", CarrierId = network.Id, Face = "100000", Code = "CAT-PAPER", Name = "Thẻ giấy dùng chung" });
        Check((await catalog.Read("paper", network.Id, "active", null, null)).Rows.Single().Code == "CAT-PAPER", "type, carrier and status filters select the correct product");
        var paper = await db.Products.SingleAsync(x => x.Code == "CAT-PAPER");
        var restricted = new Partner { Code = "CAT-E-ONLY", Name = "Chỉ điện tử", Kind = PartnerKind.Both, CardScope = PartnerCardScope.Electronic };
        var paperOnly = new Partner { Code = "CAT-P-ONLY", Name = "Chỉ thẻ giấy", Kind = PartnerKind.Both, CardScope = PartnerCardScope.Paper };
        var master = new Partner { Code = "CAT-BOTH", Name = "Hai phân hệ", Kind = PartnerKind.Both, CardScope = PartnerCardScope.Both };
        db.Partners.AddRange(restricted, paperOnly, master); await db.SaveChangesAsync();
        await Reject(() => provider.GetRequiredService<Ledger>().Save(new DocumentInput { CompanyId = company, Kind = DocumentKind.Receipt, PartnerId = restricted.Id, Date = Ledger.Today,
            Rows = JsonSerializer.Serialize(new[] { new LineInput(paper.Id, "850001", "850002", 0) }, Ledger.Json) }, true), "electronic-only partner cannot be used by a paper receipt");
        var supplier = new ElectronicPartner { CompanyId = company, SharedPartnerId = paperOnly.Id, Code = "CAT-S", Name = "Đại lý", Kind = PartnerKind.Supplier, AllowDebt = true };
        var customer = new ElectronicPartner { CompanyId = company, SharedPartnerId = master.Id, Code = "CAT-C", Name = "Khách hàng", Kind = PartnerKind.Customer, AllowDebt = true };
        db.ElectronicPartners.AddRange(supplier, customer); await db.SaveChangesAsync();
        var topup = await db.ElectronicProducts.SingleAsync(x => x.CatalogKey == key && x.CompanyId == company);
        await Reject(() => cards.SaveDocument(new ElectronicDocumentInput { CompanyId = company, PartnerId = supplier.Id, Date = Ledger.Today,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(topup.Id, 0, 100000m, 0) }, Ledger.Json) }, true), "paper-only partner cannot create an electronic receipt");
        await catalog.Save(new CatalogProductInput { Type = "pincode", CarrierId = network.Id, ScopeCompanyId = company, Face = "50000", Code = "CAT-PIN", Name = "Pincode doanh số", TrackStock = false });
        var pin = await db.ElectronicProducts.SingleAsync(x => x.Code == "CAT-PIN");
        ElectronicDocumentInput Sale(decimal? cost) => new() { CompanyId = company, PartnerId = customer.Id, Date = Ledger.Today, Outgoing = true,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(pin.Id, 2, 0, 0, cost) }, Ledger.Json) };
        var unknownId = await cards.SaveDocument(Sale(null), true);
        var unknown = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == unknownId);
        Check(!unknown.Lines.Single().CostKnown && !await db.ElectronicAllocations.AnyAsync(x => x.SaleId == unknown.Lines.Single().Id), "sales-only Pincode posts without inventory and preserves unknown cost explicitly");
        var report = await provider.GetRequiredService<BusinessReports>().Read(new BusinessFilter { Company = company, Type = "pincode", Product = "electronic:" + pin.Id });
        Check(report.Facts.Sum(x => x.Revenue) == 100000m && report.CostIncomplete && !report.Profit, "unknown cost never becomes a fabricated zero-cost profit");
        await cards.CancelDocument(unknownId, Convert.ToBase64String(unknown.Version), "Hủy kiểm thử");
        var knownId = await cards.SaveDocument(Sale(90000m), true);
        var known = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == knownId);
        report = await provider.GetRequiredService<BusinessReports>().Read(new BusinessFilter { Company = company, Type = "pincode", Product = "electronic:" + pin.Id });
        Check(report.Profit && report.Facts.Sum(x => x.Gross) == 10000m, "sales-only Pincode uses actual supplied COGS");
        await cards.Return(known.Lines.Single().Id, Ledger.Today, 1, 0, "Trả một thẻ", Guid.NewGuid());
        report = await provider.GetRequiredService<BusinessReports>().Read(new BusinessFilter { Company = company, Type = "pincode", Product = "electronic:" + pin.Id });
        Check(report.Facts.Sum(x => x.Revenue) == 50000m && report.Facts.Sum(x => x.Cost) == 45000m && report.Stock.Count == 0, "sales-only return reverses actual revenue/COGS without creating stock");
        await Reject(() => catalog.Save(new CatalogProductInput { Key = "e:" + pin.CatalogKey, Type = "pincode", ScopeCompanyId = company, CarrierId = network.Id, Face = "50000", Code = "CAT-PIN", TrackStock = true }), "inventory mode cannot change after transactions exist");
        var secondCompany = await db.Companies.Where(x => x.Id != company).Select(x => x.Id).FirstAsync();
        var firstAccount = await db.ElectronicPartners.SingleAsync(x => x.Id == customer.Id); firstAccount.Kind = PartnerKind.Both;
        await db.SaveChangesAsync();
        await cards.LinkPartner(secondCompany, master.Id);
        var secondAccount = await db.ElectronicPartners.SingleAsync(x => x.CompanyId == secondCompany && x.SharedPartnerId == master.Id);
        var initialCustomer = await cards.Balance(company, customer.Id, true);
        await cards.Fund(new ElectronicFundInput { Company = company, PartnerId = customer.Id, Outgoing = true, Kind = ElectronicFundKind.Deposit, Amount = 1000m, Date = Ledger.Today, RequestKey = Guid.NewGuid() });
        await cards.Fund(new ElectronicFundInput { Company = secondCompany, PartnerId = secondAccount.Id, Outgoing = true, Kind = ElectronicFundKind.Deposit, Amount = 2000m, Date = Ledger.Today, RequestKey = Guid.NewGuid() });
        Check(await cards.Balance(company, customer.Id, true) == initialCustomer + 1000m && await cards.Balance(secondCompany, secondAccount.Id, true) == 2000m,
            "same shared customer has different independent balances at each company");
        await cards.Fund(new ElectronicFundInput { Company = company, PartnerId = customer.Id, Outgoing = false, Kind = ElectronicFundKind.Deposit, Amount = 3000m, Date = Ledger.Today, RequestKey = Guid.NewGuid() });
        await cards.Fund(new ElectronicFundInput { Company = secondCompany, PartnerId = secondAccount.Id, Outgoing = false, Kind = ElectronicFundKind.Deposit, Amount = 4000m, Date = Ledger.Today, RequestKey = Guid.NewGuid() });
        Check(await cards.Balance(company, customer.Id, false) == 3000m && await cards.Balance(secondCompany, secondAccount.Id, false) == 4000m &&
            await cards.Balance(company, customer.Id, true) == initialCustomer + 1000m,
            "same shared supplier has independent company balances and never mixes customer money");
        await Reject(() => cards.LinkPartner(secondCompany, master.Id), "company account setup cannot create a duplicate balance account");
        await cards.LinkPartners([company, secondCompany], master.Id);
        Check(await db.ElectronicPartners.CountAsync(x => x.SharedPartnerId == master.Id) == 2 &&
            await cards.Balance(company, customer.Id, false) == 3000m && await cards.Balance(secondCompany, secondAccount.Id, false) == 4000m,
            "all-company setup preserves existing accounts and independent balances");
        var batchPartner = new Partner { Code = "CAT-BATCH", Name = "Batch partner", Kind = PartnerKind.Both, CardScope = PartnerCardScope.Both };
        db.Partners.Add(batchPartner); await db.SaveChangesAsync();
        await cards.LinkPartners([company, secondCompany], batchPartner.Id);
        await cards.LinkPartners([company, secondCompany], batchPartner.Id);
        Check(await db.ElectronicPartners.CountAsync(x => x.SharedPartnerId == batchPartner.Id) == 2,
            "all-company setup creates separate accounts and repeated requests cannot duplicate them");
        var batchIds = await db.ElectronicPartners.Where(x => x.SharedPartnerId == batchPartner.Id).Select(x => x.Id).ToArrayAsync();
        await cards.SetPartnerCompanies(batchPartner.Id, [company]);
        Check(await db.ElectronicPartners.CountAsync(x => x.SharedPartnerId == batchPartner.Id && x.Active) == 1,
            "checkbox company selection disables only unused deselected accounts");
        await cards.SetPartnerCompanies(batchPartner.Id, [company, secondCompany]);
        Check(await db.ElectronicPartners.CountAsync(x => x.SharedPartnerId == batchPartner.Id && x.Active && batchIds.Contains(x.Id)) == 2,
            "reselecting companies preserves existing electronic account IDs");
        await Reject(() => cards.SetPartnerCompanies(master.Id, [company]), "checkbox changes cannot remove a company with financial activity");
        Check(await cards.Balance(secondCompany, secondAccount.Id, false) == 4000m && secondAccount.Active,
            "rejected company deselection preserves supplier balance and account status");
        using var fundsController = ActivatorUtilities.CreateInstance<NhatTanCard.Controllers.ElectronicCardsController>(provider);
        var oneDay = await fundsController.Funds(company, null, from: Ledger.Today, to: Ledger.Today) as Microsoft.AspNetCore.Mvc.ViewResult;
        var oneDayModel = oneDay?.Model as ElectronicPage;
        var oneDayReport = await cards.Report(company, Ledger.Today, Ledger.Today.AddDays(1));
        Check(oneDayModel != null && oneDayModel.From == Ledger.Today && oneDayModel.To == Ledger.Today.AddDays(1) &&
            oneDayModel.Funds.All(x => x.Date == Ledger.Today) && oneDayModel.Report.Balances.Sum(x => x.Deposits) == oneDayReport.Balances.Sum(x => x.Deposits),
            "fund date range includes both selected dates and uses the same range for balance calculations");
        Check(await fundsController.Funds(company, null, from: Ledger.Today, to: Ledger.Today.AddDays(-1)) is Microsoft.AspNetCore.Mvc.BadRequestObjectResult,
            "fund filters reject reversed date ranges");
        await Reject(() => cards.LinkPartner(secondCompany, paperOnly.Id), "paper-only partner cannot enable an electronic company account");
    }
}
