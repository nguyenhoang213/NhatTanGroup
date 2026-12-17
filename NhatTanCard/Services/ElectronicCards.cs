using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public sealed partial class ElectronicCards(CardDb db, Access access, ILedgerLock ledgerLock, ElectronicCommissions commissions)
{
    public const decimal MaxAmount = 1_000_000_000_000_000m;

    public async Task Require(int company, bool edit = false)
    {
        if (company <= 0 || !await access.Has("electronic.view", company) ||
            edit && !await access.Has("electronic.edit", company)) throw new UnauthorizedAccessException();
        if (!await db.Companies.AnyAsync(x => x.Id == company)) throw new BusinessException("Công ty không tồn tại.");
    }

    public static decimal Net(decimal nominal, decimal rate)
    {
        if (nominal <= 0 || nominal > MaxAmount || !Money.ValidRate(rate))
            throw new BusinessException("Giá trị hoặc chiết khấu không hợp lệ.");
        return Money.Round(nominal * (1 - rate / 100));
    }

    public Task LinkPartner(int company, int sharedPartnerId) => LinkPartners([company], sharedPartnerId, false);

    public async Task LinkPartners(int[] companies, int sharedPartnerId, bool keepExisting = true)
    {
        companies = companies.Distinct().ToArray();
        if (companies.Length == 0) throw new BusinessException("Chọn công ty được phép thiết lập.");
        foreach (var company in companies) await Require(company, true);
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        var shared = await db.Partners.SingleOrDefaultAsync(x => x.Id == sharedPartnerId)
            ?? throw new BusinessException("Chọn đối tác từ danh mục dùng chung.");
        if ((shared.CardScope & PartnerCardScope.Electronic) == 0) throw new BusinessException("Đối tác chưa được bật cho thẻ điện tử.");
        foreach (var company in companies)
        {
            var existing = await db.ElectronicPartners.SingleOrDefaultAsync(x => x.CompanyId == company && x.SharedPartnerId == shared.Id);
            if (existing != null && keepExisting) continue;
            if (existing != null || await db.ElectronicPartners.AnyAsync(x => x.CompanyId == company && x.Code == shared.Code))
                throw new BusinessException("Đối tác đã có tài khoản tại công ty này. Kiểm tra danh sách hoặc bật lại trạng thái.");
            db.ElectronicPartners.Add(new ElectronicPartner { CompanyId = company, SharedPartnerId = shared.Id, Code = shared.Code, Name = shared.Name, Kind = shared.Kind });
            access.Log("Thiết lập tài khoản điện tử cho đối tác " + shared.Code, company);
        }
        await db.SaveChangesAsync(); await transaction.CommitAsync();
    }

    public async Task SetPartnerCompanies(int sharedPartnerId, int[] selected)
    {
        selected = selected.Distinct().ToArray();
        foreach (var company in selected) await Require(company, true);
        var allowed = (await access.Companies("electronic.view")).Intersect(await access.Companies("electronic.edit")).ToArray();
        await using var transaction = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync() : null;
        await ledgerLock.Acquire();
        var shared = await db.Partners.SingleAsync(x => x.Id == sharedPartnerId);
        if ((shared.CardScope & PartnerCardScope.Electronic) == 0) throw new BusinessException("Đối tác chưa được bật cho thẻ điện tử.");
        var accounts = await db.ElectronicPartners.Where(x => x.SharedPartnerId == sharedPartnerId && allowed.Contains(x.CompanyId)).ToListAsync();
        foreach (var account in accounts.Where(x => x.Active && !selected.Contains(x.CompanyId)))
        {
            if (await db.ElectronicDocuments.AnyAsync(x => x.PartnerId == account.Id) ||
                await db.ElectronicTrades.AnyAsync(x => x.PartnerId == account.Id) ||
                await db.ElectronicFunds.AnyAsync(x => x.PartnerId == account.Id) ||
                await db.ElectronicRates.AnyAsync(x => x.PartnerId == account.Id) ||
                await db.CommissionPolicies.AnyAsync(x => x.CustomerId == account.Id) ||
                await db.CommissionSettlements.AnyAsync(x => x.CustomerId == account.Id) ||
                await db.CommissionAdjustments.AnyAsync(x => x.CustomerId == account.Id))
                throw new BusinessException("Không thể bỏ công ty đã có giao dịch, số dư hoặc chính sách điện tử của đối tác. Giữ lựa chọn công ty này.");
        }
        foreach (var account in accounts.Where(x => x.Active && !selected.Contains(x.CompanyId)))
        {
            account.Active = false;
            access.Log("Ngừng tài khoản điện tử đối tác " + shared.Code, account.CompanyId);
        }
        foreach (var company in selected)
        {
            var account = accounts.SingleOrDefault(x => x.CompanyId == company);
            if (account?.Active == true) continue;
            if (account == null)
            {
                if (await db.ElectronicPartners.AnyAsync(x => x.CompanyId == company && x.Code == shared.Code))
                    throw new BusinessException("Mã đối tác đã có tài khoản điện tử tại công ty được chọn.");
                db.ElectronicPartners.Add(new ElectronicPartner { CompanyId = company, SharedPartnerId = shared.Id, Code = shared.Code, Name = shared.Name, Kind = shared.Kind });
            }
            else account.Active = true;
            access.Log("Thiết lập tài khoản điện tử đối tác " + shared.Code, company);
        }
        await db.SaveChangesAsync();
        if (transaction != null) await transaction.CommitAsync();
    }

    public async Task<decimal> Rate(int company, int partner, int product, bool outgoing, DateOnly date)
    {
        await Require(company);
        var rate = await db.ElectronicRates.AsNoTracking().Where(x => x.CompanyId == company &&
            x.PartnerId == partner && x.ProductId == product && x.Outgoing == outgoing && x.Active && x.EffectiveFrom <= date && (x.EffectiveTo == null || x.EffectiveTo >= date))
            .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.Id).Select(x => (decimal?)x.Rate).FirstOrDefaultAsync();
        return rate ?? throw new BusinessException($"Chưa có chiết khấu {(outgoing ? "bán" : "nhập")} hiệu lực vào ngày giao dịch.");
    }

    private static void CheckDate(DateOnly date)
    {
        if (date < new DateOnly(2000, 1, 1) || date > Ledger.Today)
            throw new BusinessException("Ngày ghi sổ phải từ 01/01/2000 đến hôm nay.");
    }

    private async Task CheckPartner(int company, int id, bool outgoing, bool trading = false)
    {
        var kind = outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
        if (!await db.ElectronicPartners.AnyAsync(x => x.CompanyId == company && x.Id == id && x.Active && (x.Kind & kind) == kind))
            throw new BusinessException("Đối tác thẻ điện tử không hợp lệ hoặc đã ngừng hoạt động.");
        if (trading && await db.ElectronicPartners.AnyAsync(x => x.Id == id && x.SharedPartner != null && (x.SharedPartner.CardScope & PartnerCardScope.Electronic) == 0))
            throw new BusinessException("Đối tác chưa được bật cho thẻ điện tử.");
    }

    private async Task CheckOpeningDate(int company, int partner, bool outgoing, DateOnly date)
    {
        if (await db.ElectronicFunds.AnyAsync(x => x.CompanyId == company && x.PartnerId == partner &&
            x.Outgoing == outgoing && x.Kind == ElectronicFundKind.Opening && !x.Voided && x.Date > date))
            throw new BusinessException("Ngày ghi sổ không được trước ngày khởi tạo số dư của đối tác.");
    }

    public async Task<int> Trade(ElectronicTradeInput input)
    {
        var documentId = await SaveDocument(new ElectronicDocumentInput
        {
            CompanyId = input.Company, PartnerId = input.PartnerId, Date = input.Date, Outgoing = input.Outgoing,
            RequestKey = input.RequestKey, Reference = input.Reference, Note = input.Note,
            Rows = System.Text.Json.JsonSerializer.Serialize(new[] { new ElectronicLineInput(input.ProductId, input.Quantity, input.Nominal, input.Rate) }, Ledger.Json)
        }, true);
        return await db.ElectronicTrades.Where(x => x.DocumentId == documentId).Select(x => x.Id).SingleAsync();
    }
    public async Task<int> Fund(ElectronicFundInput input)
    {
        await Require(input.Company, true);
        CheckDate(input.Date);
        if (!Enum.IsDefined(input.Kind) || input.Kind == ElectronicFundKind.Commission || input.RequestKey == Guid.Empty || input.Amount > MaxAmount || input.Amount < -MaxAmount ||
            Money.Round(input.Amount) != input.Amount || input.Kind == ElectronicFundKind.Deposit && input.Amount <= 0 ||
            input.Kind == ElectronicFundKind.Refund && input.Amount <= 0 ||
            input.Kind == ElectronicFundKind.Adjustment && (input.Amount == 0 || string.IsNullOrWhiteSpace(input.Note)) ||
            input.Reference?.Length > 100 || input.Note?.Length > 500)
            throw new BusinessException("Kiểm tra loại phiếu và số tiền (tối đa hai chữ số thập phân; tiền nạp phải lớn hơn 0).");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        await CheckPartner(input.Company, input.PartnerId, input.Outgoing);
        if (input.Kind is ElectronicFundKind.Refund or ElectronicFundKind.Adjustment && !await access.Has("electronic.adjust", input.Company))
            throw new UnauthorizedAccessException();
        if (await db.ElectronicFunds.AnyAsync(x => x.CompanyId == input.Company && x.RequestKey == input.RequestKey))
            throw new BusinessException("Phiếu tiền này đã được ghi.");
        if (input.Kind == ElectronicFundKind.Opening)
        {
            if (await db.ElectronicFunds.AnyAsync(x => x.CompanyId == input.Company && x.PartnerId == input.PartnerId &&
                x.Outgoing == input.Outgoing && !x.Voided && (x.Kind == ElectronicFundKind.Opening || x.Date < input.Date)) ||
                await db.ElectronicTrades.AnyAsync(x => x.CompanyId == input.Company && x.Posted && !x.Voided && x.Date < input.Date &&
                    x.Outgoing == input.Outgoing && x.PartnerId == input.PartnerId))
                throw new BusinessException("Mỗi đối tác chỉ có một số dư khởi tạo cho mỗi chiều; ngày khởi tạo phải trước hoặc cùng ngày ghi sổ đầu tiên.");
        }
        else await CheckOpeningDate(input.Company, input.PartnerId, input.Outgoing, input.Date);
        var signed = input.Kind == ElectronicFundKind.Refund ? -input.Amount : input.Amount;
        await CheckBalanceChange(input.Company, input.PartnerId, input.Outgoing, input.Date, signed);
        var entity = new ElectronicFund
        {
            CompanyId = input.Company, PartnerId = input.PartnerId, Outgoing = input.Outgoing, Kind = input.Kind,
            Date = input.Date, Amount = signed, RequestKey = input.RequestKey, Reference = input.Reference?.Trim() ?? "",
            Note = input.Note?.Trim() ?? "", CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow
        };
        db.ElectronicFunds.Add(entity);
        access.Log("Thẻ điện tử: ghi số dư/tiền nạp", input.Company);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return entity.Id;
    }

    public async Task Void(int company, int id, bool fund, string reason, string version)
    {
        await Require(company, true);
        if (!fund)
        {
            var line = await db.ElectronicTrades.AsNoTracking().Include(x => x.Document).SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == company);
            if (line?.Document != null)
            {
                Version(line.Version, version);
                await CancelDocument(line.DocumentId, Convert.ToBase64String(line.Document.Version), reason);
                return;
            }
        }
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) throw new BusinessException("Nhập lý do hủy, tối đa 500 ký tự.");
        byte[] token;
        try { token = Convert.FromBase64String(version); }
        catch (FormatException) { throw new BusinessException("Phiên bản dữ liệu không hợp lệ. Hãy tải lại trang."); }
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        if (fund)
        {
            var entry = await db.ElectronicFunds.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == company)
                ?? throw new BusinessException("Không tìm thấy phiếu tiền.");
            if (entry.Voided || !entry.Version.SequenceEqual(token)) throw new BusinessException("Phiếu đã thay đổi hoặc đã hủy. Hãy tải lại trang.");
            if (entry.Kind == ElectronicFundKind.Commission) throw new BusinessException("Không hủy riêng chứng từ cộng hoa hồng. Đối chiếu với lịch sử chi trả hoa hồng.");
            if (!await access.Has("electronic.adjust", company)) throw new UnauthorizedAccessException();
            await CheckBalanceChange(company, entry.PartnerId, entry.Outgoing, entry.Date, -entry.Amount);
            entry.Voided = true; entry.VoidReason = reason.Trim(); entry.VoidedBy = access.Actor; entry.VoidedAt = DateTime.UtcNow;
        }
        else
        {
            var entry = await db.ElectronicTrades.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == company)
                ?? throw new BusinessException("Không tìm thấy giao dịch.");
            if (entry.Voided || !entry.Version.SequenceEqual(token)) throw new BusinessException("Giao dịch đã thay đổi hoặc đã hủy. Hãy tải lại trang.");
            if (!entry.Outgoing && await db.ElectronicAllocations.AnyAsync(x => x.PurchaseId == id && x.Sale.Posted && !x.Sale.Voided))
                throw new BusinessException("Phiếu nhập đã được xuất. Hãy hủy các phiếu xuất liên quan trước.");
            entry.Voided = true; entry.VoidReason = reason.Trim(); entry.VoidedBy = access.Actor; entry.VoidedAt = DateTime.UtcNow;
        }
        access.Log($"Thẻ điện tử: hủy {(fund ? "phiếu tiền" : "giao dịch")} #{id}", company);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<ElectronicReport> Report(int company, DateOnly from, DateOnly to)
    {
        await Require(company);
        var trades = db.ElectronicTrades.AsNoTracking().Where(x => x.CompanyId == company && x.Posted && !x.Voided && x.Date < to);
        var funds = await db.ElectronicFunds.AsNoTracking().Where(x => x.CompanyId == company && !x.Voided && x.Date < to)
            .GroupBy(x => new { x.PartnerId, x.Outgoing, x.Kind, Before = x.Date < from })
            .Select(g => new { g.Key.PartnerId, g.Key.Outgoing, g.Key.Kind, g.Key.Before, Amount = g.Sum(x => x.Amount) }).ToListAsync();
        var buyUsage = await trades.Where(x => !x.Outgoing).GroupBy(x => new { x.PartnerId, Before = x.Date < from })
            .Select(g => new { g.Key.PartnerId, g.Key.Before, Amount = g.Sum(x => x.Cost) }).ToListAsync();
        var sellUsage = await trades.Where(x => x.Outgoing).GroupBy(x => new { x.PartnerId, Before = x.Date < from })
            .Select(g => new { g.Key.PartnerId, g.Key.Before, Amount = g.Sum(x => x.Revenue) }).ToListAsync();
        var returnQuery = db.ElectronicReturns.AsNoTracking().Where(x => x.CompanyId == company && !x.Voided && !x.Original.Voided && x.Date < to);
        var credited = await returnQuery.GroupBy(x => new { x.Original.PartnerId, Before = x.Date < from })
            .Select(g => new { g.Key.PartnerId, g.Key.Before, Amount = -g.Sum(x => x.Amount) }).ToListAsync();
        sellUsage = sellUsage.Concat(credited).ToList();
        var partners = await db.ElectronicPartners.AsNoTracking().Where(x => x.CompanyId == company).OrderBy(x => x.Name).ToListAsync();
        var result = new ElectronicReport();
        foreach (var partner in partners)
        foreach (var outgoing in new[] { false, true })
        {
            var kind = outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
            if ((partner.Kind & kind) != kind) continue;
            var pf = funds.Where(x => x.PartnerId == partner.Id && x.Outgoing == outgoing).ToList();
            var usage = (outgoing ? sellUsage : buyUsage).Where(x => x.PartnerId == partner.Id).ToList();
            result.Balances.Add(new ElectronicBalance(partner.Id, partner.Name, outgoing,
                pf.Where(x => x.Before || x.Kind == ElectronicFundKind.Opening).Sum(x => x.Amount) - usage.Where(x => x.Before).Sum(x => x.Amount),
                pf.Where(x => !x.Before && x.Kind == ElectronicFundKind.Deposit).Sum(x => x.Amount),
                usage.Where(x => !x.Before).Sum(x => x.Amount),
                pf.Where(x => !x.Before && x.Kind is ElectronicFundKind.Refund or ElectronicFundKind.Adjustment or ElectronicFundKind.Commission).Sum(x => x.Amount)));
        }
        var summaries = await trades.Where(x => x.Date >= from)
            .GroupBy(x => new { x.Date, x.ProductId, x.Product.Carrier, x.Product.Kind, x.Product.Face })
            .Select(g => new { g.Key.Date, g.Key.ProductId, g.Key.Carrier, g.Key.Kind, g.Key.Face,
                InQuantity = g.Sum(x => x.Outgoing ? 0 : x.Quantity), OutQuantity = g.Sum(x => x.Outgoing ? x.Quantity : 0),
                InNominal = g.Sum(x => x.Outgoing ? 0 : x.Nominal), OutNominal = g.Sum(x => x.Outgoing ? x.Nominal : 0),
                Purchases = g.Sum(x => x.Outgoing ? 0 : x.Cost), Cost = g.Sum(x => x.Outgoing ? x.Cost : 0), Revenue = g.Sum(x => x.Revenue) })
            .OrderBy(x => x.Date).ThenBy(x => x.Carrier).ToListAsync();
        result.Rows = summaries.Select(x => new ElectronicSummary(x.Date, x.ProductId,
            new ElectronicProduct { Carrier = x.Carrier, Kind = x.Kind, Face = x.Face }.Label,
            x.Kind, x.InQuantity, x.OutQuantity, x.InNominal, x.OutNominal, x.Purchases, x.Cost, x.Revenue)).ToList();
        var returnRows = await returnQuery.Where(x => x.Date >= from).Include(x => x.Original).ThenInclude(x => x.Product).ToListAsync();
        result.Rows.AddRange(returnRows.Select(x => new ElectronicSummary(x.Date, x.Original.ProductId,
            x.Original.Product.Label + " (trả/giảm)", x.Original.Product.Kind, 0, -x.Quantity, 0, -x.Nominal, 0, -x.Cost, -x.Amount)));
        var stockIn = await trades.Where(x => !x.Outgoing && x.Product.TrackStock)
            .GroupBy(x => new { x.ProductId, x.Product.Carrier, x.Product.Kind, x.Product.Face })
            .Select(g => new { g.Key.ProductId, g.Key.Carrier, g.Key.Kind, g.Key.Face, Quantity = g.Sum(x => x.Quantity),
                Nominal = g.Sum(x => x.Nominal), Cost = g.Sum(x => x.Cost) }).ToListAsync();
        var allocated = await db.ElectronicAllocations.AsNoTracking().Where(x => x.Purchase.CompanyId == company && x.Sale.Posted && !x.Sale.Voided && x.Sale.Date < to)
            .GroupBy(x => x.Purchase.ProductId).Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Cost = g.Sum(x => x.Cost) })
            .ToDictionaryAsync(x => x.Id);
        var restored = await db.ElectronicAllocationReturns.AsNoTracking().Where(x => x.Return.CompanyId == company && !x.Return.Voided && !x.Allocation.Sale.Voided && x.Return.Date < to)
            .GroupBy(x => x.Allocation.Purchase.ProductId).Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Cost = g.Sum(x => x.Cost) }).ToDictionaryAsync(x => x.Id);
        result.Stock = stockIn.Select(x =>
        {
            var used = allocated.GetValueOrDefault(x.ProductId);
            var returned = restored.GetValueOrDefault(x.ProductId);
            var consumed = (used?.Quantity ?? 0) - (returned?.Quantity ?? 0);
            var remaining = x.Kind == ElectronicProductKind.Pincode ? x.Quantity - consumed : 0;
            var nominal = x.Nominal - consumed * (x.Kind == ElectronicProductKind.Pincode ? x.Face : 1m);
            return new ElectronicStock(x.ProductId, new ElectronicProduct { Carrier = x.Carrier, Kind = x.Kind, Face = x.Face }.Label,
                x.Kind, remaining, nominal, x.Cost - (used?.Cost ?? 0) + (returned?.Cost ?? 0));
        }).ToList();
        return result;
    }
}
