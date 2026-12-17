using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class ElectronicDirectChecks
{
    static void Check(bool valid, string label) { if (!valid) throw new InvalidOperationException(label); Console.WriteLine("PASS direct: " + label); }
    static async Task Reject(Func<Task> action, string label) { try { await action(); } catch (BusinessException) { Check(true, label); return; } throw new InvalidOperationException(label); }
    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope(); var sp = scope.ServiceProvider;
        sp.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.Name, "direct-tests"), new Claim(ClaimTypes.Role, Perm.Admin)], "tests")) };
        var db = sp.GetRequiredService<CardDb>(); var cards = sp.GetRequiredService<ElectronicCards>(); var commissions = sp.GetRequiredService<ElectronicCommissions>();
        var company = new Company { Name = "Nhật Tân Direct Checks" }; var carrier = new Carrier { Name = "Direct Carrier" };
        db.AddRange(company, carrier); await db.SaveChangesAsync();
        var supplier = new ElectronicPartner { CompanyId = company.Id, Code = "DIRECT-S", Name = "Direct supplier", Kind = PartnerKind.Supplier };
        var customer = new ElectronicPartner { CompanyId = company.Id, Code = "DIRECT-C", Name = "Direct customer", Kind = PartnerKind.Customer };
        var poor = new ElectronicPartner { CompanyId = company.Id, Code = "DIRECT-EMPTY", Name = "No deposit", Kind = PartnerKind.Customer };
        var pin = new ElectronicProduct { CompanyId = company.Id, CarrierId = carrier.Id, Carrier = carrier.Name, Kind = ElectronicProductKind.Pincode, Face = 100000 };
        var topup = new ElectronicProduct { CompanyId = company.Id, CarrierId = carrier.Id, Carrier = carrier.Name, Kind = ElectronicProductKind.TopupPrepaid };
        var untracked = new ElectronicProduct { CompanyId = company.Id, CarrierId = carrier.Id, Carrier = carrier.Name, Kind = ElectronicProductKind.Pincode, Face = 50000, TrackStock = false };
        db.AddRange(supplier, customer, poor, pin, topup, untracked); await db.SaveChangesAsync();
        var date = Ledger.Today; var first = new DateOnly(date.Year, date.Month, 1);
        foreach (var outgoing in new[] { false, true })
        foreach (var product in new[] { pin, topup, untracked })
            db.ElectronicRates.Add(new ElectronicRate { CompanyId = company.Id, PartnerId = outgoing ? customer.Id : supplier.Id, ProductId = product.Id,
                Outgoing = outgoing, EffectiveFrom = first, Rate = product == pin ? outgoing ? 4.8m : 5.5m : product == topup ? outgoing ? 2m : 3m : outgoing ? 5m : 6m });
        await db.SaveChangesAsync();
        foreach (var outgoing in new[] { false, true }) await cards.Fund(new ElectronicFundInput { Company = company.Id, PartnerId = outgoing ? customer.Id : supplier.Id,
            Outgoing = outgoing, Kind = ElectronicFundKind.Deposit, Date = first, Amount = 10000000m, RequestKey = Guid.NewGuid() });
        var oldId = await cards.SaveDocument(new ElectronicDocumentInput { CompanyId = company.Id, PartnerId = supplier.Id, Date = date,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(pin.Id, 10, 0, 10), new ElectronicLineInput(topup.Id, 0, 500000, 10) }, Ledger.Json) }, true);
        var supplierBefore = await cards.Balance(company.Id, supplier.Id, false); var customerBefore = await cards.Balance(company.Id, customer.Id, true);
        var policy = new CommissionPolicyInput { CompanyId = company.Id, CustomerId = customer.Id, Name = "Direct 0.2%", ProductIds = [pin.Id, topup.Id],
            From = first, Rate = 0.2m, Basis = CommissionBasis.Revenue, Mode = CommissionMode.Fixed };
        var policyId = await commissions.SavePolicy(policy);
        await Reject(() => commissions.SavePolicy(new CommissionPolicyInput { CompanyId = company.Id, CustomerId = customer.Id, Name = "Overlap", ProductId = pin.Id, From = first, Rate = 1 }),
            "multi-product policy rejects overlapping individual product policy at the same priority");
        var multi = await db.CommissionPolicies.SingleAsync(x => x.Id == policyId);
        var tier = new CommissionPolicy { Id = 999999, CompanyId = company.Id, ProductIdsJson = JsonSerializer.Serialize(new[] { pin.Id, topup.Id }), From = first,
            Basis = CommissionBasis.Revenue, Mode = CommissionMode.Tiered, Tiers = "[{\"threshold\":0,\"rate\":1},{\"threshold\":1000,\"rate\":2}]" };
        var pooled = ElectronicCommissions.Calculate([
            new CommissionSource(-1, company.Id, customer.Id, pin.Id, carrier.Id, date, 600, 600, "A", "Pin"),
            new CommissionSource(-2, company.Id, customer.Id, topup.Id, carrier.Id, date, 600, 600, "B", "Topup")], [tier]);
        Check(pooled.Automatic == 24m, "sales across selected products share one tier threshold and one policy calculation");
        var draft = new ElectronicDirectInput { CompanyId = company.Id, Date = date, Rows = "[]" };
        var saleId = await cards.SaveDirect(draft, false);
        var edit = await cards.LoadDirect(saleId);
        Check(edit.PurchaseId > 0 && edit.SaleId == saleId && edit.SupplierId == 0 && edit.CustomerId == 0 &&
            await cards.Balance(company.Id, supplier.Id, false) == supplierBefore, "incomplete direct draft creates two linked drafts without moving money");
        edit.SupplierId = supplier.Id; edit.CustomerId = customer.Id;
        edit.Rows = JsonSerializer.Serialize(new[] { new ElectronicDirectLine(pin.Id, 10, 0, null), new ElectronicDirectLine(topup.Id, 0, 500000, null) }, Ledger.Json);
        var preview = await cards.PreviewDirect(edit);
        Check(preview.Purchase == 1430000m && preview.Sale == 1442000m && preview.Profit == 12000m && preview.Commission == 2884m && preview.Net == 9116m,
            "preview uses actual buy/sell discounts and commission on actual revenue");
        await cards.SaveDirect(edit, false); edit = await cards.LoadDirect(saleId);
        await Reject(() => cards.SaveDirect(new ElectronicDirectInput { CompanyId = company.Id, Date = date, RequestKey = edit.RequestKey }, false), "repeated create request cannot create a second pair");
        await cards.ConfirmDocument(saleId, edit.SaleVersion!);
        var sale = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == saleId);
        var purchase = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == edit.PurchaseId);
        Check(sale.Status == ElectronicDocumentStatus.Posted && purchase.Status == ElectronicDocumentStatus.Posted && sale.Lines.Sum(x => x.Cost) == 1430000m &&
            await db.ElectronicAllocations.Where(x => x.Sale.DocumentId == saleId).AllAsync(x => x.Purchase.DocumentId == purchase.Id), "paired sale consumes only its own purchase instead of older FIFO stock");
        Check(!await db.ElectronicAllocations.AnyAsync(x => x.Purchase.DocumentId == oldId) && await cards.Balance(company.Id, supplier.Id, false) == supplierBefore - 1430000m &&
            await cards.Balance(company.Id, customer.Id, true) == customerBefore - 1442000m, "posting debits two independent wallets and leaves old inventory untouched");
        await Reject(() => cards.ConfirmDocument(saleId, Convert.ToBase64String(sale.Version)), "a posted pair cannot be posted again");
        var summary = (await commissions.Summary([company.Id], first, date)).Single(x => x.CustomerId == customer.Id);
        Check(summary.Automatic == 2884m && summary.Lines.Select(x => x.PolicyId).Distinct().Single() == policyId, "paired sales appear once under the saved multi-product commission policy");
        var settlement = await commissions.Close(company.Id, customer.Id, first, date, Guid.NewGuid());
        await cards.CancelDocument(purchase.Id, Convert.ToBase64String(purchase.Version), "Hủy cặp kiểm thử");
        Check(await db.ElectronicDocuments.CountAsync(x => x.DirectGroupKey == edit.RequestKey && x.Status == ElectronicDocumentStatus.Voided) == 2 &&
            await cards.Balance(company.Id, supplier.Id, false) == supplierBefore && await cards.Balance(company.Id, customer.Id, true) == customerBefore,
            "cancelling either side cancels both vouchers and restores both balances");
        Check(await db.CommissionAdjustments.Where(x => x.SourceSettlementId == settlement).SumAsync(x => x.Amount) == -2884m,
            "cancelling a closed commission period creates a correction without rewriting its snapshot");
        await commissions.PolicyActive(policyId, false, Convert.ToBase64String(multi.Version));
        var afterPolicyChange = await cards.PreviewDirect(new ElectronicDirectInput { CompanyId = company.Id, SupplierId = supplier.Id, CustomerId = customer.Id, Date = date, Rows = edit.Rows });
        Check(afterPolicyChange.Commission == 2884m, "preview in a closed period uses the saved policy snapshot even after the live policy changes");
        var stockless = new ElectronicDirectInput { CompanyId = company.Id, SupplierId = supplier.Id, CustomerId = customer.Id, Date = date,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicDirectLine(untracked.Id, 2, 0, null) }, Ledger.Json) };
        var stocklessId = await cards.SaveDirect(stockless, true);
        var stocklessSale = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == stocklessId);
        var line = stocklessSale.Lines.Single();
        Check(line.CostKnown && line.Cost == 94000m && line.Revenue == 95000m, "sales-only Pincode still takes its actual paired purchase cost");
        var report = await sp.GetRequiredService<BusinessReports>().Read(new BusinessFilter { Company = company.Id, Type = "pincode", Product = "electronic:" + untracked.Id, From = first, To = date });
        Check(report.Facts.Sum(x => x.Revenue) == 95000m && report.Facts.Sum(x => x.Cost) == 94000m && report.Stock.Count == 0, "untracked direct Pincode is reported once with correct COGS and no fake stock");
        var returnedId = await cards.Return(line.Id, date, 1, 0, "Trả một thẻ trực tiếp", Guid.NewGuid());
        await Reject(() => cards.CancelDocument(stocklessId, Convert.ToBase64String(stocklessSale.Version), "Không được hủy khi có trả"), "linked returns must be resolved before cancelling a pair");
        var returned = await db.ElectronicReturns.SingleAsync(x => x.Id == returnedId);
        Check(returned.Cost == 47000m && returned.Amount == 47500m, "direct Pincode return reverses the correct paired cost and sale amount");
        await cards.CancelReturn(returnedId, Convert.ToBase64String(returned.Version), "Hủy trả kiểm thử");
        await cards.CancelDocument(stocklessId, Convert.ToBase64String(stocklessSale.Version), "Hủy cặp không tồn");
        var manual = new ElectronicDirectInput { CompanyId = company.Id, SupplierId = supplier.Id, CustomerId = customer.Id, Date = date,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicDirectLine(topup.Id, 0, 100000, 5.5m, 4.8m) }, Ledger.Json) };
        var manualPreview = await cards.PreviewDirect(manual);
        Check(manualPreview.Purchase == 94500m && manualPreview.Sale == 95200m && manualPreview.Profit == 700m,
            "manual buy and sale discounts override their price lists in decimal preview");
        var manualId = await cards.SaveDirect(manual, false);
        var manualDraft = await cards.LoadDirect(manualId);
        var manualRow = ElectronicCards.ReadDirectLines(manualDraft.Rows).Single();
        Check(manualRow.BuyRate == 5.5m && manualRow.SellRate == 4.8m, "both discount overrides survive draft reload");
        await cards.SaveDirect(manualDraft, true);
        var manualSale = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == manualId);
        Check(manualSale.Lines.Single().SellRate == 4.8m && manualSale.Lines.Single().RateOverride && manualSale.Lines.Single().Revenue == 95200m,
            "posting saves the actual edited customer discount and revenue");
        var blocked = new ElectronicDirectInput { CompanyId = company.Id, SupplierId = supplier.Id, CustomerId = poor.Id, Date = date,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicDirectLine(topup.Id, 0, 1000, null) }, Ledger.Json) };
        db.ElectronicRates.Add(new ElectronicRate { CompanyId = company.Id, PartnerId = poor.Id, ProductId = topup.Id, Outgoing = true, EffectiveFrom = first, Rate = 2 }); await db.SaveChangesAsync();
        var beforeCount = await db.ElectronicDocuments.CountAsync();
        var beforeBlockedBalance = await cards.Balance(company.Id, supplier.Id, false);
        await Reject(() => cards.SaveDirect(blocked, true), "missing customer prepaid funds blocks the complete pair");
        Check(await db.ElectronicDocuments.CountAsync() == beforeCount && await cards.Balance(company.Id, supplier.Id, false) == beforeBlockedBalance,
            "failed preflight creates neither voucher and never debits the supplier alone");
    }
}
