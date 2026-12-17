using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

internal static class ElectronicRedesignChecks
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
        Console.WriteLine("PASS redesign: " + message);
    }
    private static async Task Reject(Func<Task> operation, string message)
    {
        try { await operation(); }
        catch (BusinessException) { Check(true, message); return; }
        throw new InvalidOperationException("Invalid operation accepted: " + message);
    }
    private static void Actor(IServiceProvider provider, string? restricted = null)
    {
        var claims = new List<Claim> { new(ClaimTypes.Name, restricted ?? "redesign-admin") };
        if (restricted == null) claims.Add(new Claim(ClaimTypes.Role, Perm.Admin));
        else claims.Add(new Claim(ClaimTypes.NameIdentifier, restricted));
        provider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "tests")) };
    }

    public static async Task Run(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider; Actor(provider);
        var db = provider.GetRequiredService<CardDb>(); var cards = provider.GetRequiredService<ElectronicCards>();
        var commissions = provider.GetRequiredService<ElectronicCommissions>();
        var c1 = new Company { Name = "Kiểm thử điện tử nhiều dòng" }; var c2 = new Company { Name = "Công ty cách ly" };
        db.Companies.AddRange(c1, c2);
        var supplierMaster = new Partner { Code = "REDESIGN-S", Name = "Nhà cung cấp dùng chung", Kind = PartnerKind.Supplier };
        var customerMaster = new Partner { Code = "REDESIGN-C", Name = "Khách hàng dùng chung", Kind = PartnerKind.Customer };
        db.Partners.AddRange(supplierMaster, customerMaster); await db.SaveChangesAsync();
        var supplier = new ElectronicPartner { CompanyId = c1.Id, Code = supplierMaster.Code, Name = supplierMaster.Name, Kind = supplierMaster.Kind, SharedPartnerId = supplierMaster.Id };
        var customer = new ElectronicPartner { CompanyId = c1.Id, Code = customerMaster.Code, Name = customerMaster.Name, Kind = customerMaster.Kind, SharedPartnerId = customerMaster.Id };
        var otherSupplier = new ElectronicPartner { CompanyId = c2.Id, Code = supplierMaster.Code, Name = supplierMaster.Name, Kind = supplierMaster.Kind, SharedPartnerId = supplierMaster.Id };
        var pin = new ElectronicProduct { CompanyId = c1.Id, Carrier = "Viettel", CarrierId = 1, Kind = ElectronicProductKind.Pincode, Face = 100000 };
        var topup = new ElectronicProduct { CompanyId = c1.Id, Carrier = "Viettel", CarrierId = 1, Kind = ElectronicProductKind.TopupPrepaid };
        var otherProduct = new ElectronicProduct { CompanyId = c2.Id, Carrier = "Viettel", CarrierId = 1, Kind = ElectronicProductKind.TopupPrepaid };
        db.ElectronicPartners.AddRange(supplier, customer, otherSupplier); db.ElectronicProducts.AddRange(pin, topup, otherProduct); await db.SaveChangesAsync();
        var from = new DateOnly(Ledger.Today.Year, Ledger.Today.Month, 1);
        foreach (var direction in new[] { false, true })
        foreach (var product in new[] { pin, topup })
            db.ElectronicRates.Add(new ElectronicRate { CompanyId = c1.Id, PartnerId = direction ? customer.Id : supplier.Id,
                ProductId = product.Id, Outgoing = direction, EffectiveFrom = from,
                Rate = product.Id == pin.Id ? direction ? 1 : 2 : direction ? 2.62m : 2.64m });
        await db.SaveChangesAsync();
        foreach (var direction in new[] { false, true })
            await cards.Fund(new ElectronicFundInput { Company = c1.Id, PartnerId = direction ? customer.Id : supplier.Id,
                Outgoing = direction, Kind = ElectronicFundKind.Opening, Date = from, Amount = 10000000m, RequestKey = Guid.NewGuid() });
        ElectronicDocumentInput Input(bool outgoing, params ElectronicLineInput[] lines) => new() { CompanyId = c1.Id,
            PartnerId = outgoing ? customer.Id : supplier.Id, Outgoing = outgoing, Date = from, Rows = JsonSerializer.Serialize(lines, Ledger.Json) };
        async Task<ElectronicDocument> Load(int id) => await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == id);
        var incomplete = new ElectronicDocumentInput { CompanyId = c1.Id, Outgoing = false, Date = from, Rows = "[]", Note = "Nháp chờ bổ sung" };
        var incompleteId = await cards.SaveDocument(incomplete, false); var incompleteDocument = await Load(incompleteId);
        Check(incompleteDocument.PartnerId == null && incompleteDocument.DraftRows == "[]" && incompleteDocument.Lines.Count == 0,
            "blank electronic draft requires only an authorized company and preserves missing partner/products");
        await Reject(() => cards.ConfirmDocument(incompleteId, Convert.ToBase64String(incompleteDocument.Version)), "incomplete electronic draft cannot post or change balances");
        incomplete.Id = incompleteId; incomplete.Version = Convert.ToBase64String(incompleteDocument.Version); incomplete.PartnerId = supplier.Id;
        incomplete.Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(pin.Id, 0, 0, null) }, Ledger.Json);
        await cards.SaveDocument(incomplete, false); incompleteDocument = await Load(incompleteId);
        Check(incompleteDocument.PartnerId == supplier.Id && ElectronicCards.ReadLines(incompleteDocument.DraftRows!).Single().Quantity == 0 &&
            await cards.Balance(c1.Id, supplier.Id, false) == 10000000m, "partial draft preserves selected product and blank quantity/rate without affecting funds");
        var wrongDraft = new ElectronicDocumentInput { CompanyId = c1.Id, Date = from, Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(otherProduct.Id, 0, 0, null) }, Ledger.Json) };
        await Reject(() => cards.SaveDocument(wrongDraft, false), "partial drafts still reject products from another company");
        await cards.CancelDocument(incompleteId, Convert.ToBase64String(incompleteDocument.Version), "Hủy nháp kiểm thử");
        var draftInput = Input(false, new ElectronicLineInput(pin.Id, 3, 0, null), new(topup.Id, 0, 1000000m, null));
        var draftId = await cards.SaveDocument(draftInput, false);
        var draft = await Load(draftId);
        Check(draft.Lines.Count == 2 && draft.Status == ElectronicDocumentStatus.Draft && draft.Lines.All(x => !x.Posted), "multi-product draft stores rows without posting");
        Check(await cards.Balance(c1.Id, supplier.Id, false) == 10000000m && (await cards.Report(c1.Id, from, from.AddMonths(1))).Purchases == 0,
            "draft has no effect on wallet, purchases or inventory");
        draftInput.Id = draftId; draftInput.Version = "invalid";
        await Reject(() => cards.SaveDocument(draftInput, false), "stale draft version rejected");
        draft = await Load(draftId); draftInput.Version = Convert.ToBase64String(draft.Version);
        draftInput.Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(pin.Id, 5, 0, null), new(topup.Id, 0, 1000000m, null) }, Ledger.Json);
        await cards.SaveDocument(draftInput, false); draft = await Load(draftId);
        Check(draft.Lines.Sum(x => x.Cost) == 1463600m && await db.ElectronicDocumentChanges.CountAsync(x => x.DocumentId == draftId) == 2,
            "draft edit recalculates totals and preserves before/after audit");
        await cards.ConfirmDocument(draftId, Convert.ToBase64String(draft.Version));
        Check(await cards.Balance(c1.Id, supplier.Id, false) == 8536400m, "posting deducts the supplier wallet once");
        await Reject(() => cards.ConfirmDocument(draftId, Convert.ToBase64String(draft.Version)), "same document cannot be posted twice");
        var second = await cards.SaveDocument(Input(false, new ElectronicLineInput(pin.Id, 5, 0, 5)), true);
        var saleInput = Input(true, new ElectronicLineInput(pin.Id, 3, 0, null), new(pin.Id, 4, 0, null), new(topup.Id, 0, 400000m, null));
        var saleId = await cards.SaveDocument(saleInput, true); var sale = await Load(saleId);
        Check(sale.Lines.Sum(x => x.Cost) == 1069440m && sale.Lines.Sum(x => x.Revenue) == 1082520m,
            "repeated Pincode rows reserve shared FIFO lots atomically; Topup uses nominal value without serials");
        var stock = (await cards.Report(c1.Id, from, from.AddMonths(1))).Stock;
        Check(stock.Single(x => x.ProductId == pin.Id).Quantity == 3 && stock.Single(x => x.ProductId == topup.Id).Nominal == 600000m,
            "stock quantity and remaining Topup acquisition basis stay separate");
        var count = await db.ElectronicDocuments.CountAsync();
        await Reject(() => cards.SaveDocument(Input(true, new ElectronicLineInput(pin.Id, 2, 0, null), new(pin.Id, 2, 0, null)), true), "multi-line oversell rolls back the entire document");
        Check(await db.ElectronicDocuments.CountAsync() == count, "rejected document leaves no header or partial posting");
        var unfundedMaster = new Partner { Code = "REDESIGN-NO-FUNDS", Name = "Khách trả trước chưa nạp", Kind = PartnerKind.Customer };
        db.Partners.Add(unfundedMaster); await db.SaveChangesAsync();
        var unfunded = new ElectronicPartner { CompanyId = c1.Id, SharedPartnerId = unfundedMaster.Id, Code = unfundedMaster.Code, Name = unfundedMaster.Name, Kind = PartnerKind.Customer };
        db.ElectronicPartners.Add(unfunded); await db.SaveChangesAsync();
        var noFunds = Input(true, new ElectronicLineInput(pin.Id, 1, 0, 1)); noFunds.PartnerId = unfunded.Id;
        await Reject(() => cards.SaveDocument(noFunds, true), "prepaid customer cannot post a sale without funds");
        unfunded = await db.ElectronicPartners.SingleAsync(x => x.Id == unfunded.Id); unfunded.AllowDebt = true; await db.SaveChangesAsync();
        var onCredit = await cards.SaveDocument(noFunds, true);
        Check(await cards.Balance(c1.Id, unfunded.Id, true) == -99000m, "explicit debt policy permits an isolated customer debt balance");
        var creditDocument = await Load(onCredit); await cards.CancelDocument(onCredit, Convert.ToBase64String(creditDocument.Version), "Hủy thử công nợ");
        var wrongPartner = Input(false, new ElectronicLineInput(pin.Id, 1, 0, null)); wrongPartner.PartnerId = otherSupplier.Id;
        await Reject(() => cards.SaveDocument(wrongPartner, true), "cross-company partner rejected on multi-line document");
        await Reject(() => cards.SaveDocument(Input(false, new ElectronicLineInput(otherProduct.Id, 0, 1000, 0)), true), "cross-company product rejected");
        await Reject(() => cards.Fund(new ElectronicFundInput { Company = c1.Id, PartnerId = customer.Id, Outgoing = true,
            Date = from, Kind = ElectronicFundKind.Refund, Amount = 20000000m, RequestKey = Guid.NewGuid() }), "refund cannot overdraw a prepaid wallet");
        await Reject(() => cards.Fund(new ElectronicFundInput { Company = c1.Id, PartnerId = customer.Id, Outgoing = true,
            Date = from, Kind = ElectronicFundKind.Adjustment, Amount = 100m, RequestKey = Guid.NewGuid() }), "manual wallet adjustment requires a reason");
        var returned = await cards.Return(sale.Lines.First(x => x.ProductId == pin.Id).Id, from, 1, 0, "Trả một Pincode", Guid.NewGuid());
        var returnEntity = await db.ElectronicReturns.SingleAsync(x => x.Id == returned);
        Check(returnEntity.Amount == 99000m && returnEntity.Cost == 98000m, "partial return reverses the original sale price and actual lot cost");
        var report = await cards.Report(c1.Id, from, from.AddMonths(1));
        Check(report.Revenue == 983520m && report.Cost == 971440m && report.Stock.Single(x => x.ProductId == pin.Id).Quantity == 4,
            "returns reduce revenue/COGS and restore inventory");
        var resoldId = await cards.SaveDocument(Input(true, new ElectronicLineInput(pin.Id, 4, 0, null)), true);
        await Reject(() => cards.CancelReturn(returned, Convert.ToBase64String(returnEntity.Version), "Hoàn tác"), "cannot reverse a return after restored stock was sold again");
        var resold = await Load(resoldId); await cards.CancelDocument(resoldId, Convert.ToBase64String(resold.Version), "Hủy xuất lại");
        returnEntity = await db.ElectronicReturns.SingleAsync(x => x.Id == returned);
        await cards.CancelReturn(returned, Convert.ToBase64String(returnEntity.Version), "Hoàn tác trả hàng");
        sale = await Load(saleId); await cards.CancelDocument(saleId, Convert.ToBase64String(sale.Version), "Hủy phiếu thử");
        draft = await Load(draftId); await cards.CancelDocument(draftId, Convert.ToBase64String(draft.Version), "Hủy nhập thử");
        Check((await cards.Report(c1.Id, from, from.AddMonths(1))).Stock.Single(x => x.ProductId == pin.Id).Quantity == 5,
            "canceling a posted multi-line receipt after reversing sales leaves other lots intact");
        await CommissionChecks(provider, c1.Id, supplier.Id, customer.Id, topup.Id, from);
        var manualCustomer = new ElectronicPartner { CompanyId = c2.Id, SharedPartnerId = customerMaster.Id, Code = customerMaster.Code, Name = customerMaster.Name, Kind = PartnerKind.Customer };
        db.ElectronicPartners.Add(manualCustomer); await db.SaveChangesAsync();
        await commissions.Adjust(c2.Id, manualCustomer.Id, from, from, 100m, "Thưởng thủ công không có doanh số", Guid.NewGuid());
        var manualPeriod = await commissions.Close(c2.Id, manualCustomer.Id, from, from, Guid.NewGuid());
        var manualClosed = await db.CommissionSettlements.SingleAsync(x => x.Id == manualPeriod);
        await commissions.Pay(manualPeriod, 50m, CommissionPaymentMode.CustomerBalance, from, null, null, Guid.NewGuid(), Convert.ToBase64String(manualClosed.Version));
        var manualFinance = await commissions.Finance([c2.Id], from, Ledger.Today);
        Check(manualClosed.Automatic == 0 && manualClosed.Adjustment == 100m && manualFinance.Rows.Sum(x => x.Closed) == 100m && manualFinance.Remaining == 50m,
            "manual reward without sales accrues once and remains separate between companies");
        var business = await provider.GetRequiredService<BusinessReports>().Read(new BusinessFilter { Company = c2.Id, From = from, To = Ledger.Today, Type = "all" });
        Check(business.Facts.Sum(x => x.AfterCommission) == -100m && business.Paid == 50m,
            "combined report recognizes unallocated manual commission expense once, independently of payout");
        await PermissionChecks(services, c1.Id, c2.Id, supplier.Id, pin.Id, from);
        Actor(provider);
        await StockChronologyChecks(provider);
    }

    private static async Task StockChronologyChecks(IServiceProvider provider)
    {
        var db = provider.GetRequiredService<CardDb>(); var cards = provider.GetRequiredService<ElectronicCards>();
        var company = new Company { Name = "Kiểm thử tồn theo ngày" }; db.Companies.Add(company); await db.SaveChangesAsync();
        var supplier = new ElectronicPartner { CompanyId = company.Id, Code = "DATE-S", Name = "Nhà cung cấp", Kind = PartnerKind.Supplier, AllowDebt = true };
        var customer = new ElectronicPartner { CompanyId = company.Id, Code = "DATE-C", Name = "Khách hàng", Kind = PartnerKind.Customer, AllowDebt = true };
        var product = new ElectronicProduct { CompanyId = company.Id, Carrier = "Viettel", CarrierId = 1, Kind = ElectronicProductKind.Pincode, Face = 100000 };
        db.AddRange(supplier, customer, product); await db.SaveChangesAsync();
        var start = Ledger.Today.AddDays(-4);
        ElectronicDocumentInput Input(bool outgoing, int day, long quantity) => new() { CompanyId = company.Id, Date = start.AddDays(day),
            Outgoing = outgoing, PartnerId = outgoing ? customer.Id : supplier.Id,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(product.Id, quantity, 0, 0) }, Ledger.Json) };
        await cards.SaveDocument(Input(false, 0, 10), true);
        var saleId = await cards.SaveDocument(Input(true, 1, 10), true);
        var sale = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == saleId);
        var lineId = sale.Lines.Single().Id;
        var firstReturn = await cards.Return(lineId, start.AddDays(3), 5, 0, "Hoàn lần đầu", Guid.NewGuid());
        await Reject(() => cards.SaveDocument(Input(true, 2, 5), true), "backdated sale cannot consume stock returned on a later date");
        await cards.SaveDocument(Input(true, 3, 5), true);
        await cards.Return(lineId, start.AddDays(4), 5, 0, "Hoàn lần sau", Guid.NewGuid());
        var returned = await db.ElectronicReturns.SingleAsync(x => x.Id == firstReturn);
        await Reject(() => cards.CancelReturn(firstReturn, Convert.ToBase64String(returned.Version), "Hủy hoàn lần đầu"),
            "cancel return checks historical inventory even when a later return leaves positive current stock");
    }

    private static async Task CommissionChecks(IServiceProvider provider, int company, int supplier, int customer, int product, DateOnly from)
    {
        var db = provider.GetRequiredService<CardDb>(); var cards = provider.GetRequiredService<ElectronicCards>(); var commissions = provider.GetRequiredService<ElectronicCommissions>();
        var tiers = JsonSerializer.Serialize(new[] { new CommissionTier(0, 1), new CommissionTier(1000000m, 2) }, Ledger.Json);
        var tiered = new CommissionPolicy { Id = 100, CompanyId = company, Mode = CommissionMode.Tiered, Basis = CommissionBasis.Nominal, Period = CommissionPeriod.Monthly, From = from, Tiers = tiers };
        Check(ElectronicCommissions.Reward(1500000m, tiered) == 30000m, "whole-base tier uses the achieved rate once");
        tiered.Progressive = true;
        Check(ElectronicCommissions.Reward(1500000m, tiered) == 20000m, "marginal tiers calculate each bracket independently");
        var revenueCalculation = ElectronicCommissions.Calculate([new CommissionSource(1, company, customer, product, 1, from, 1000000m, 975000m, "R", "Topup")],
            [new CommissionPolicy { Id = 99, CompanyId = company, From = from, Basis = CommissionBasis.Revenue, Mode = CommissionMode.Fixed, Rate = 1m }]);
        Check(revenueCalculation.Automatic == 9750m, "revenue-based reward uses actual sale revenue after invoice discount");
        var example = ElectronicCommissions.Calculate([new CommissionSource(1, company, customer, product, 1, from, 16000000m, 15000000m, "EX", "Topup")],
            [new CommissionPolicy { Id = 98, CompanyId = company, From = from, Basis = CommissionBasis.Revenue, Mode = CommissionMode.Fixed, Rate = 2m }]);
        Check(example.Automatic == 300000m && new CommissionPolicyInput().Basis == CommissionBasis.Revenue,
            "customer example: two percent of 15 million actual sales is 300000; new policies default to revenue");
        var globalId = await commissions.SavePolicy(new CommissionPolicyInput { CompanyId = company, Name = "Chung", From = from, Rate = 0.1m, Basis = CommissionBasis.Nominal });
        var specificId = await commissions.SavePolicy(new CommissionPolicyInput { CompanyId = company, Name = "Riêng khách/sản phẩm", From = from,
            CustomerId = customer, ProductId = product, Rate = 0.2m, Basis = CommissionBasis.Nominal });
        await Reject(() => commissions.SavePolicy(new CommissionPolicyInput { CompanyId = company, Name = "Trùng", From = from,
            CustomerId = customer, ProductId = product, Rate = 0.3m }), "conflicting policy scope and dates rejected");
        await cards.Fund(new ElectronicFundInput { Company = company, PartnerId = supplier, Date = from, Kind = ElectronicFundKind.Deposit, Amount = 20000000m, RequestKey = Guid.NewGuid() });
        ElectronicDocumentInput Input(bool outgoing, DateOnly date, decimal value, decimal? rate = null) => new() { CompanyId = company,
            PartnerId = outgoing ? customer : supplier, Outgoing = outgoing, Date = date,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(product, 0, value, rate) }, Ledger.Json) };
        await cards.SaveDocument(Input(false, from, 2000000m), true);
        var saleId = await cards.SaveDocument(Input(true, from, 1000000m, 2.5m), true);
        var calculation = ElectronicCommissions.Calculate(await commissions.Sources([company], from, from, customer), await db.CommissionPolicies.AsNoTracking().Where(x => x.CompanyId == company).ToListAsync());
        Check(calculation.Automatic == 2000m, "customer/product policy wins; policies do not stack");
        await commissions.Adjust(company, customer, from, from, 50m, "Thưởng bổ sung", Guid.NewGuid());
        var settlementId = await commissions.Close(company, customer, from, from, Guid.NewGuid());
        var settlement = await db.CommissionSettlements.SingleAsync(x => x.Id == settlementId);
        Check(settlement.Automatic == 2000m && settlement.Adjustment == 50m && settlement.Revenue == 975000m,
            "close snapshots actual revenue, selected policy and manual bonus independently of invoice discount");
        await Reject(() => commissions.Close(company, customer, from, from, Guid.NewGuid()), "same or overlapping period cannot close twice");
        var before = await cards.Balance(company, customer, true);
        var financeBefore = await commissions.Finance([company], from, Ledger.Today);
        var paymentKey = Guid.NewGuid();
        var firstPayment = await commissions.Pay(settlementId, 500m, CommissionPaymentMode.CustomerBalance, from, "", null, paymentKey, Convert.ToBase64String(settlement.Version));
        var paid = await db.CommissionPayments.Include(x => x.Fund).SingleAsync(x => x.Id == firstPayment);
        Check(paid.Fund?.Kind == ElectronicFundKind.Commission && await cards.Balance(company, customer, true) == before + 500m,
            "balance payout creates one linked wallet voucher");
        settlement = await db.CommissionSettlements.SingleAsync(x => x.Id == settlementId);
        await Reject(() => commissions.Pay(settlementId, 500m, CommissionPaymentMode.CustomerBalance, from, null, null, paymentKey,
            Convert.ToBase64String(settlement.Version)), "payment request cannot be replayed");
        settlement = await db.CommissionSettlements.SingleAsync(x => x.Id == settlementId);
        await commissions.Pay(settlementId, 1550m, CommissionPaymentMode.Bank, from, "BANK-1", null, Guid.NewGuid(), Convert.ToBase64String(settlement.Version));
        settlement = await db.CommissionSettlements.SingleAsync(x => x.Id == settlementId);
        await Reject(() => commissions.Pay(settlementId, 1m, CommissionPaymentMode.Cash, from, null, null, Guid.NewGuid(), Convert.ToBase64String(settlement.Version)),
            "cannot pay above the settlement's remaining liability");
        var financeAfter = await commissions.Finance([company], from, Ledger.Today);
        Check(financeBefore.Rows.Sum(x => x.Projected + x.Closed) == financeAfter.Rows.Sum(x => x.Projected + x.Closed) && financeAfter.Paid == 2050m,
            "cash/balance payouts never deduct commission expense a second time");
        var policy = await db.CommissionPolicies.SingleAsync(x => x.Id == specificId);
        var policyCount = await db.CommissionPolicies.CountAsync();
        var savedSnapshot = settlement.PolicySnapshot;
        var editedId = await commissions.SavePolicy(new CommissionPolicyInput { Id = specificId, Version = Convert.ToBase64String(policy.Version),
            CompanyId = company, CustomerId = customer, ProductIds = [product], Name = "Giá mới", From = from, Rate = 0.3m, Basis = CommissionBasis.Nominal });
        Check(editedId == specificId && await db.CommissionPolicies.CountAsync() == policyCount &&
            (await db.CommissionPolicies.SingleAsync(x => x.Id == specificId)).Rate == 0.3m,
            "editing a policy updates the same policy without creating another overlapping row");
        await Reject(() => commissions.SavePolicy(new CommissionPolicyInput { Id = specificId, Version = "AQ==", CompanyId = company,
            CustomerId = customer, ProductIds = [product], Name = "Stale", From = from, Rate = 0.4m }), "policy edits reject a mismatched version");
        Check((await db.CommissionSettlements.SingleAsync(x => x.Id == settlementId)).PolicySnapshot == savedSnapshot,
            "editing a policy preserves the policy snapshot of a paid settlement");
        Check((await commissions.Summary([company], from, from)).Single(x => x.CustomerId == customer).Automatic == 2000m,
            "closed commission remains unchanged when policies change");
        var sale = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == saleId);
        var returned = await cards.Return(sale.Lines.Single().Id, Ledger.Today, 0, 200000m, "Giảm sau chốt", Guid.NewGuid());
        var adjustment = await db.CommissionAdjustments.Where(x => x.SourceSettlementId == settlementId).SumAsync(x => x.Amount);
        Check(adjustment == -400m && await db.CommissionPayments.Where(x => x.SettlementId == settlementId).SumAsync(x => x.Amount) == 2050m,
            "return after close creates a separate correction using the saved policy, without rewriting paid history");
        await commissions.Synchronize(company, customer);
        Check(await db.CommissionAdjustments.CountAsync(x => x.SourceSettlementId == settlementId) == 1, "repeated synchronization does not duplicate corrections");
        var returnRow = await db.ElectronicReturns.SingleAsync(x => x.Id == returned);
        await cards.CancelReturn(returned, Convert.ToBase64String(returnRow.Version), "Hủy giảm sau chốt");
        Check(await db.CommissionAdjustments.Where(x => x.SourceSettlementId == settlementId).SumAsync(x => x.Amount) == 0,
            "reversing the return creates an offsetting correction instead of editing prior corrections");
        sale = await db.ElectronicDocuments.SingleAsync(x => x.Id == saleId);
        await cards.CancelDocument(saleId, Convert.ToBase64String(sale.Version), "Hủy xuất sau chốt");
        Check(await db.CommissionAdjustments.Where(x => x.SourceSettlementId == settlementId).SumAsync(x => x.Amount) == -2000m,
            "canceling a settled sale preserves snapshot and carries the automatic fee reduction forward");
        if (Ledger.Today > from)
        {
            var next = from.AddDays(1); await cards.SaveDocument(Input(true, next, 1000000m), true);
            var nextSettlementId = await commissions.Close(company, customer, next, Ledger.Today, Guid.NewGuid());
            var nextSettlement = await db.CommissionSettlements.SingleAsync(x => x.Id == nextSettlementId);
            Check(nextSettlement.Automatic == 3000m && nextSettlement.Adjustment == -2000m,
                "next period consumes prior corrections once and retains its own policy rate");
            if (Ledger.Today > next)
            {
                var partial = (await commissions.Summary([company], next.AddDays(1), Ledger.Today)).Single(x => x.CustomerId == customer);
                Check(partial.Partial && partial.Nominal == 0 && partial.Automatic == 0,
                    "custom range cutting a closed period does not repeat the full closed-period turnover");
            }
        }
        var four = Enumerable.Range(1, 4).Select(x => new CommissionSource(x, company, customer, product, 1, from, 1m, 1m, "R", "Rounding")).ToList();
        var rounding = ElectronicCommissions.Calculate(four, [new CommissionPolicy { Id = 999, CompanyId = company, From = from, Mode = CommissionMode.Fixed, Rate = 0.5m, Basis = CommissionBasis.Nominal }]);
        Check(rounding.Automatic == 0.02m && rounding.Lines.All(x => x.Commission >= 0), "cent allocation has no negative residual on tiny transactions");
    }

    private static async Task PermissionChecks(IServiceProvider services, int company, int otherCompany, int supplier, int product, DateOnly date)
    {
        const string user = "redesign-limited";
        await using (var seed = services.CreateAsyncScope())
        {
            var db = seed.ServiceProvider.GetRequiredService<CardDb>();
            db.Users.Add(new CardUser { Id = user, UserName = user });
            foreach (var permission in new[] { "electronic.view", "electronic.edit", "commission.view" }) db.Grants.Add(new Grant { UserId = user, CompanyId = company, Permission = permission });
            await db.SaveChangesAsync();
        }
        await using var limited = services.CreateAsyncScope(); var provider = limited.ServiceProvider; Actor(provider, user);
        var cards = provider.GetRequiredService<ElectronicCards>();
        var input = new ElectronicDocumentInput { CompanyId = company, PartnerId = supplier, Date = date,
            Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(product, 1, 0, null) }, Ledger.Json) };
        var draft = await cards.SaveDocument(input, false);
        try { await cards.ConfirmDocument(draft, ""); throw new InvalidOperationException("Posting without grant accepted."); }
        catch (UnauthorizedAccessException) { Check(true, "draft edit permission does not grant posting"); }
        input.RequestKey = Guid.NewGuid(); input.Rows = JsonSerializer.Serialize(new[] { new ElectronicLineInput(product, 1, 0, 99m) }, Ledger.Json);
        try { await cards.SaveDocument(input, false); throw new InvalidOperationException("Rate override without grant accepted."); }
        catch (UnauthorizedAccessException) { Check(true, "manual rate override requires separate permission"); }
        try { await cards.Report(otherCompany, date, date.AddDays(1)); throw new InvalidOperationException("Company escape accepted."); }
        catch (UnauthorizedAccessException) { Check(true, "company isolation preserved across redesigned module"); }
        try { await provider.GetRequiredService<ElectronicCommissions>().Close(company, 1, date, date, Guid.NewGuid()); throw new InvalidOperationException("Commission close without grant accepted."); }
        catch (UnauthorizedAccessException) { Check(true, "commission view does not grant close or payment"); }
    }
}
