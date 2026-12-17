using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class PostedEditChecks
{
    static void Check(bool valid, string label) { if (!valid) throw new Exception(label); Console.WriteLine("PASS amendments: " + label); }
    static async Task Reject(Func<Task> action, string label) { try { await action(); } catch (BusinessException) { Check(true, label); return; } throw new Exception(label); }
    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope(); var sp = scope.ServiceProvider;
        sp.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.Name, "posted-edit-checks"), new Claim(ClaimTypes.Role, Perm.Admin)], "tests")) };
        var db = sp.GetRequiredService<CardDb>(); var ledger = sp.GetRequiredService<Ledger>(); var cards = sp.GetRequiredService<ElectronicCards>();
        var company = new Company { Name = "Amendment company" }; var carrier = new Carrier { Name = "Amendment carrier" };
        var partner = new Partner { Name = "Amendment partner", Code = "AMEND", Kind = PartnerKind.Both };
        db.AddRange(company, carrier, partner); await db.SaveChangesAsync();
        var product = new Product { CarrierId = carrier.Id, Face = 100000 }; db.Add(product); await db.SaveChangesAsync();
        var today = Ledger.Today;
        DocumentInput Paper(DocumentKind kind, string end, decimal rate, string start = "0001") => new() {
            Kind = kind, CompanyId = company.Id, PartnerId = partner.Id, Date = today,
            Rows = JsonSerializer.Serialize(new[] { new LineInput(product.Id, start, end, rate) }, Ledger.Json) };
        var receiptId = await ledger.Save(Paper(DocumentKind.Receipt, "0020", 5), true);
        var saleId = await ledger.Save(Paper(DocumentKind.Sale, "0005", 4), true);
        var sale = await db.Documents.SingleAsync(x => x.Id == saleId);
        var originalNumber = sale.Number;
        var ownStock = await sp.GetRequiredService<SaleStock>().Check(company.Id, today, new[] { new LineInput(product.Id, "0001", "0005", 4) }, saleId);
        Check(ownStock.Single().Valid == 5 && ownStock.Single().Invalid == 0, "posted sale stock checker recognizes its own serials during editing");
        var edit = Paper(DocumentKind.Sale, "0003", 3); edit.Id = saleId; edit.PostedEdit = true; edit.Version = Convert.ToBase64String(sale.Version);
        await ledger.Save(edit, true);
        Check(await db.Ranges.Where(x => x.OwnerId == company.Id).SumAsync(x => x.Quantity) == 17 &&
            await db.Movements.Where(x => x.DocumentId == saleId).SumAsync(x => x.Quantity) == 3,
            "editing a posted paper sale restores and reposts exact serial inventory once");
        Check(await db.Movements.IgnoreQueryFilters().AnyAsync(x => x.DocumentId == saleId && x.Superseded && x.Quantity == 5) &&
            await db.Lines.IgnoreQueryFilters().CountAsync(x => x.DocumentId == saleId) == 2 &&
            await db.DocumentChanges.CountAsync(x => x.DocumentId == saleId) == 1 &&
            await db.Documents.Where(x => x.Id == saleId).Select(x => x.Number).SingleAsync() == originalNumber,
            "paper amendment preserves old lines, movements, number and before/after journal");
        var receipt = await db.Documents.SingleAsync(x => x.Id == receiptId);
        var blocked = Paper(DocumentKind.Receipt, "0030", 5); blocked.Id = receiptId; blocked.PostedEdit = true; blocked.Version = Convert.ToBase64String(receipt.Version);
        await Reject(() => ledger.Save(blocked, true), "paper purchase with downstream sales cannot be silently edited");
        var spareId = await ledger.Save(Paper(DocumentKind.Receipt, "1010", 5, "1001"), true);
        var spare = await db.Documents.SingleAsync(x => x.Id == spareId);
        var spareEdit = Paper(DocumentKind.Receipt, "1020", 6, "1001"); spareEdit.Id = spareId; spareEdit.PostedEdit = true; spareEdit.Version = Convert.ToBase64String(spare.Version);
        await ledger.Save(spareEdit, true);
        Check(await db.Ranges.Where(x => x.RootId == spareId).SumAsync(x => x.Quantity) == 20 &&
            await db.Ranges.Where(x => x.RootId == spareId).AllAsync(x => x.UnitCost == 94000m), "unused paper receipt can change quantity and cost without duplicate stock");

        var supplier = new ElectronicPartner { CompanyId = company.Id, Code = "A-S", Name = "Supplier", Kind = PartnerKind.Supplier, AllowDebt = true };
        var customer = new ElectronicPartner { CompanyId = company.Id, Code = "A-C", Name = "Customer", Kind = PartnerKind.Customer, AllowDebt = true };
        var topup = new ElectronicProduct { CompanyId = company.Id, CarrierId = carrier.Id, Carrier = carrier.Name, Kind = ElectronicProductKind.TopupPrepaid };
        var other = new ElectronicProduct { CompanyId = company.Id, CarrierId = carrier.Id, Carrier = carrier.Name, Kind = ElectronicProductKind.TopupPostpaid };
        db.AddRange(supplier, customer, topup, other); await db.SaveChangesAsync();
        var commissions = sp.GetRequiredService<ElectronicCommissions>();
        var month = new DateOnly(today.Year, today.Month, 1);
        await commissions.SavePolicy(new CommissionPolicyInput { CompanyId = company.Id, CustomerId = customer.Id, Name = "Amendment commission",
            From = month, Rate = 1, Basis = CommissionBasis.Revenue, Mode = CommissionMode.Fixed });
        var direct = new ElectronicDirectInput { CompanyId = company.Id, SupplierId = supplier.Id, CustomerId = customer.Id, Date = today,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicDirectLine(topup.Id, 0, 1000000, 5, 4) }, Ledger.Json) };
        var pairId = await cards.SaveDirect(direct, true);
        var settlementId = await commissions.Close(company.Id, customer.Id, month, today, Guid.NewGuid());
        var closedSnapshot = (await db.CommissionSettlements.SingleAsync(x => x.Id == settlementId)).TransactionSnapshot;
        var pairEdit = await cards.LoadDirect(pairId);
        Check(pairEdit.PostedEdit, "posted direct pair opens in amendment mode");
        pairEdit.Rows = JsonSerializer.Serialize(new[] { new ElectronicDirectLine(other.Id, 0, 2000000, 6, 3) }, Ledger.Json);
        await cards.SaveDirect(pairEdit, true);
        Check(await cards.Balance(company.Id, supplier.Id, false) == -1880000 && await cards.Balance(company.Id, customer.Id, true) == -1940000 &&
            await db.ElectronicTrades.CountAsync(x => x.Document.DirectGroupKey == direct.RequestKey) == 2 &&
            await db.ElectronicTrades.IgnoreQueryFilters().CountAsync(x => x.Document.DirectGroupKey == direct.RequestKey) == 4,
            "direct amendment changes product and money on both sides while preserving old financial lines");
        var current = await db.ElectronicTrades.SingleAsync(x => x.DocumentId == pairId);
        Check(current.ProductId == other.Id && current.Cost == 1880000 && await db.ElectronicAllocations.Where(x => x.SaleId == current.Id).SumAsync(x => x.Cost) == 1880000,
            "amended sale uses only the revised paired purchase cost");
        Check(await db.CommissionAdjustments.Where(x => x.SourceSettlementId == settlementId).SumAsync(x => x.Amount) == 9800m &&
            (await db.CommissionSettlements.SingleAsync(x => x.Id == settlementId)).TransactionSnapshot == closedSnapshot,
            "amending a closed commission period creates only the difference and preserves its snapshot");
        var purchaseId = (await cards.LoadDirect(pairId)).PurchaseId;
        await cards.CancelDocument(pairId, Convert.ToBase64String((await db.ElectronicDocuments.SingleAsync(x => x.Id == pairId)).Version), "Test cancellation after edit");
        Check(await cards.Balance(company.Id, supplier.Id, false) == 0 && await cards.Balance(company.Id, customer.Id, true) == 0,
            "cancelling an amended pair refunds only the current revision");
        var purchaseInput = new ElectronicDocumentInput { CompanyId = company.Id, PartnerId = supplier.Id, Date = today,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(topup.Id, 0, 100000, 5) }, Ledger.Json) };
        var standaloneId = await cards.SaveDocument(purchaseInput, true);
        var standalone = await db.ElectronicDocuments.SingleAsync(x => x.Id == standaloneId);
        purchaseInput.Id = standaloneId; purchaseInput.Version = Convert.ToBase64String(standalone.Version); purchaseInput.PostedEdit = true;
        purchaseInput.Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(topup.Id, 0, 200000, 6) }, Ledger.Json);
        await cards.SaveDocument(purchaseInput, true);
        Check(await cards.Balance(company.Id, supplier.Id, false) == -188000 && await db.ElectronicTrades.CountAsync(x => x.DocumentId == standaloneId) == 1,
            "standalone electronic receipt amendment replaces its balance debit once");
        var saleInput = new ElectronicDocumentInput { CompanyId = company.Id, PartnerId = customer.Id, Date = today, Outgoing = true,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(topup.Id, 0, 100000, 4) }, Ledger.Json) };
        var standaloneSaleId = await cards.SaveDocument(saleInput, true);
        var standaloneSale = await db.ElectronicDocuments.SingleAsync(x => x.Id == standaloneSaleId);
        saleInput.Id = standaloneSaleId; saleInput.Version = Convert.ToBase64String(standaloneSale.Version); saleInput.PostedEdit = true;
        saleInput.Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(topup.Id, 0, 150000, 3) }, Ledger.Json);
        await cards.SaveDocument(saleInput, true);
        var revisedSale = await db.ElectronicTrades.SingleAsync(x => x.DocumentId == standaloneSaleId);
        Check(revisedSale.Cost == 141000 && revisedSale.Revenue == 145500 && await cards.Balance(company.Id, customer.Id, true) == -145500,
            "standalone sale amendment reallocates only current FIFO cost and debits the revised sale once");
    }
}
