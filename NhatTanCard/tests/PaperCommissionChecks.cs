using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class PaperCommissionChecks
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); Console.WriteLine("PASS paper commission: " + message); }
    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope(); var sp = scope.ServiceProvider;
        sp.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.Name, "paper-commission-check"), new Claim(ClaimTypes.Role, Perm.Admin)], "tests")) };
        var db = sp.GetRequiredService<CardDb>(); var ledger = sp.GetRequiredService<Ledger>(); var analytics = sp.GetRequiredService<Analytics>();
        var company = new Company { Name = "Paper commission checks" };
        var partner = new Partner { Name = "Paper supplier/customer", Code = "P-COM", Kind = PartnerKind.Both };
        var carrier = new Carrier { Name = "Paper commission network" };
        db.AddRange(company, partner, carrier); await db.SaveChangesAsync();
        var product = new Product { CarrierId = carrier.Id, Face = 1000000, Code = "P-COM-1000" };
        db.Products.Add(product); await db.SaveChangesAsync();
        var buy = new Discount { CompanyId = company.Id, PartnerId = partner.Id, ProductId = product.Id, BaseRate = 2.41m, Rate = 3.2m };
        var sell = new Discount { CompanyId = company.Id, PartnerId = partner.Id, ProductId = product.Id, Outgoing = true, BaseRate = 2.5m, Rate = 3.4m };
        db.AddRange(buy, sell); await db.SaveChangesAsync();
        DocumentInput Input(DocumentKind kind, string start, string end, int? original = null) => new() {
            Kind = kind, CompanyId = company.Id, PartnerId = partner.Id, Date = Ledger.Today, OriginalId = original,
            Rows = JsonSerializer.Serialize(new[] { new LineInput(product.Id, start, end, null) }, Ledger.Json) };
        Check(await ledger.Rate(company.Id, partner.Id, product.Id, false) == 2.41m, "true discount is used for goods valuation");
        var receiptId = await ledger.Save(Input(DocumentKind.Receipt, "7000000001", "7000000100"), true);
        var receiptLine = await db.Lines.SingleAsync(x => x.DocumentId == receiptId);
        Check(receiptLine.Rate == 2.41m && receiptLine.CompensationRate == 3.2m && receiptLine.Amount == 97590000m && receiptLine.CommissionIncome == 790000m &&
            receiptLine.Amount - receiptLine.CommissionIncome == 96800000m,
            "100 million receipt separates 97.59 million goods, 790000 earned commission and 96.8 million settlement");
        var saleId = await ledger.Save(Input(DocumentKind.Sale, "7000000001", "7000000050"), true);
        var total = Totals.From(await analytics.SalesGroup([company.Id], company.Id, Ledger.Today, Ledger.Today, ""));
        Check(total.Revenue == 48750000m && total.Cost == 48795000m && total.EarnedCommission == 395000m && total.CustomerCommission == 450000m && total.FinalProfit == -100000m,
            "partial sale recognizes source commission on sold cards and deducts customer commission once");
        var report = await sp.GetRequiredService<BusinessReports>().Read(new BusinessFilter { Company = company.Id, Type = "paper", From = Ledger.Today, To = Ledger.Today });
        Check(report.Facts.Sum(x => x.AfterCommission) == total.FinalProfit && report.Facts.Sum(x => x.EarnedCommission) == total.EarnedCommission,
            "unified report agrees with the paper sales report");
        await ledger.Save(Input(DocumentKind.CustomerReturn, "7000000001", "7000000010", saleId), true);
        var returned = Totals.From(await analytics.SalesGroup([company.Id], company.Id, Ledger.Today, Ledger.Today, ""));
        Check(returned.Face == 40000000m && returned.EarnedCommission == 316000m && returned.CustomerCommission == 360000m && returned.FinalProfit == -80000m,
            "customer return reverses both commission components with the original sale rates");
        var supplierReturnId = await ledger.Save(Input(DocumentKind.SupplierReturn, "7000000091", "7000000100", receiptId), true);
        Check((await analytics.Inventory([company.Id], company.Id)).Sum(x => x.Quantity) == 50 &&
            Totals.From(await analytics.SalesGroup([company.Id], company.Id, Ledger.Today, Ledger.Today, "")).FinalProfit == -80000m,
            "supplier return reduces remaining stock without changing commission on cards already sold");
        var reversal = Input(DocumentKind.Reversal, "", "", supplierReturnId);
        var reversalId = await ledger.Save(reversal, true);
        Check((await db.Lines.SingleAsync(x => x.DocumentId == supplierReturnId)).CommissionIncome == -79000m &&
            (await db.Lines.SingleAsync(x => x.DocumentId == reversalId)).CommissionIncome == 79000m,
            "reversing a supplier return restores the commission with the correct sign");
        var otherCompany = new Company { Name = "Paper commission receiving company" };
        db.Companies.Add(otherCompany); await db.SaveChangesAsync();
        var transfer = Input(DocumentKind.TransferOut, "7000000051", "7000000060");
        transfer.ToCompanyId = otherCompany.Id;
        transfer.Rows = JsonSerializer.Serialize(new[] { new LineInput(product.Id, "7000000051", "7000000060", 2.5m) }, Ledger.Json);
        await ledger.Save(transfer, true);
        var otherSale = Input(DocumentKind.Sale, "7000000051", "7000000060"); otherSale.CompanyId = otherCompany.Id;
        otherSale.Rows = transfer.Rows;
        await ledger.Save(otherSale, true);
        var combined = Totals.From(await analytics.SalesGroup([company.Id, otherCompany.Id], null, Ledger.Today, Ledger.Today, ""));
        var individual = Totals.From(await analytics.SalesGroup([company.Id], company.Id, Ledger.Today, Ledger.Today, ""));
        var other = Totals.From(await analytics.SalesGroup([otherCompany.Id], otherCompany.Id, Ledger.Today, Ledger.Today, ""));
        Check(combined.EarnedCommission == 395000m && combined.FinalProfit == individual.FinalProfit + other.FinalProfit && other.EarnedCommission == 0,
            "internal transfer preserves original commission without counting supplier income twice");
        buy.Rate = null; await db.SaveChangesAsync();
        var plainId = await ledger.Save(Input(DocumentKind.Receipt, "7100000001", "7100000010"), true);
        var plain = await db.Lines.SingleAsync(x => x.DocumentId == plainId);
        Check(plain.Rate == 2.41m && plain.CompensationRate == null && plain.CommissionIncome == 0 && plain.Amount == 9759000m,
            "blank compensation uses the true discount and creates no commission");
        buy.Rate = 0; await db.SaveChangesAsync();
        var zeroId = await ledger.Save(Input(DocumentKind.Receipt, "7200000001", "7200000010"), true);
        Check((await db.Lines.SingleAsync(x => x.DocumentId == zeroId)).CompensationRate == 0,
            "explicit zero compensation remains distinct from a blank");
    }
}
