using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public sealed partial class ElectronicCards
{
    public static List<ElectronicDirectLine> ReadDirectLines(string json)
    {
        if (json.Length > 150000) throw new BusinessException("Dữ liệu phiếu vượt giới hạn.");
        try { var rows = JsonSerializer.Deserialize<List<ElectronicDirectLine>>(json, Ledger.Json); return rows != null && rows.Count <= 200 && rows.All(x => x != null) ? rows : throw new BusinessException("Tối đa 200 dòng sản phẩm."); }
        catch (JsonException) { throw new BusinessException("Dữ liệu nhập – xuất không hợp lệ."); }
    }

    private static ElectronicDocumentInput DirectSide(ElectronicDirectInput input, bool outgoing) => new()
    {
        Id = outgoing ? input.SaleId : input.PurchaseId, CompanyId = input.CompanyId, PartnerId = outgoing ? input.CustomerId : input.SupplierId,
        Outgoing = outgoing, Date = input.Date, Reference = input.Reference, Note = input.Note,
        Rows = JsonSerializer.Serialize(ReadDirectLines(input.Rows).Select(x => new ElectronicLineInput(x.ProductId, x.Quantity, x.Nominal,
            outgoing ? x.SellRate : x.BuyRate ?? input.DefaultBuyRate)), Ledger.Json)
    };

    private async Task<(ElectronicDocument Purchase, ElectronicDocument Sale)> DirectPair(int id, bool tracking = true)
    {
        var anchor = await db.ElectronicDocuments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessException("Không tìm thấy phiếu.");
        await Require(anchor.CompanyId);
        if (!anchor.DirectGroupKey.HasValue) throw new BusinessException("Phiếu không thuộc giao dịch nhập – xuất trực tiếp.");
        var query = db.ElectronicDocuments.Include(x => x.Lines).ThenInclude(x => x.Product).ThenInclude(x => x.Network)
            .Where(x => x.CompanyId == anchor.CompanyId && x.DirectGroupKey == anchor.DirectGroupKey);
        var pair = await (tracking ? query : query.AsNoTracking()).ToListAsync();
        if (pair.Count != 2 || pair.Count(x => x.Outgoing) != 1 || pair[0].Status != pair[1].Status) throw new BusinessException("Cặp phiếu không đồng nhất. Kiểm tra trước khi tiếp tục.");
        return (pair.Single(x => !x.Outgoing), pair.Single(x => x.Outgoing));
    }

    public async Task<ElectronicDirectInput> LoadDirect(int id)
    {
        var (purchase, sale) = await DirectPair(id, false);
        await Require(purchase.CompanyId, true);
        if (purchase.Status == ElectronicDocumentStatus.Voided) throw new BusinessException("Không sửa cặp phiếu đã hủy.");
        var posted = purchase.Status == ElectronicDocumentStatus.Posted;
        var rows = purchase.DraftRows != null ? ReadLines(purchase.DraftRows, true) : purchase.Lines.OrderBy(x => x.Id).Select(x => new ElectronicLineInput(x.ProductId, x.Quantity, x.Nominal, posted || x.RateOverride ? x.BuyRate : null)).ToList();
        var saleRows = sale.DraftRows != null ? ReadLines(sale.DraftRows, true) : sale.Lines.OrderBy(x => x.Id).Select(x => new ElectronicLineInput(x.ProductId, x.Quantity, x.Nominal, posted || x.RateOverride ? x.SellRate : null)).ToList();
        return new ElectronicDirectInput { PostedEdit = posted, PurchaseId = purchase.Id, SaleId = sale.Id, RequestKey = purchase.DirectGroupKey!.Value,
            CompanyId = purchase.CompanyId, SupplierId = purchase.PartnerId ?? 0, CustomerId = sale.PartnerId ?? 0, Date = purchase.Date,
            Reference = purchase.Reference, Note = purchase.Note, PurchaseVersion = Convert.ToBase64String(purchase.Version), SaleVersion = Convert.ToBase64String(sale.Version),
            Rows = JsonSerializer.Serialize(rows.Select((x, index) => new ElectronicDirectLine(x.ProductId, x.Quantity, x.Nominal, x.Rate, saleRows.ElementAtOrDefault(index)?.Rate)), Ledger.Json) };
    }

    public async Task<ElectronicDirectPreview> PreviewDirect(ElectronicDirectInput input)
    {
        var buy = await PrepareLines(DirectSide(input, false));
        var sell = await PrepareLines(DirectSide(input, true));
        var purchase = buy.Sum(x => x.Cost); var revenue = sell.Sum(x => x.Revenue);
        var projected = await EstimateDirectCommission(input, sell);
        var profit = await access.Has("profit", input.CompanyId);
        var fees = await access.Has("commission.view", input.CompanyId);
        return new ElectronicDirectPreview(buy.Sum(x => x.Nominal), purchase, revenue, profit ? revenue - purchase : null,
            fees ? projected : null, profit && fees ? revenue - purchase - projected : null,
            await Balance(input.CompanyId, input.SupplierId, false) + await ReplacedDebit(input.PurchaseId, input.CompanyId, input.SupplierId, false) - purchase,
            await Balance(input.CompanyId, input.CustomerId, true) + await ReplacedDebit(input.SaleId, input.CompanyId, input.CustomerId, true) - revenue);
    }

    private async Task<decimal> EstimateDirectCommission(ElectronicDirectInput input, List<ElectronicTrade> sell)
    {
        var from = new DateOnly(input.Date.Year, input.Date.Month, 1); var to = from.AddMonths(1).AddDays(-1);
        var closed = await db.CommissionSettlements.AsNoTracking().Where(x => x.CompanyId == input.CompanyId && x.CustomerId == input.CustomerId && x.From <= input.Date && x.To >= input.Date)
            .OrderByDescending(x => x.To).FirstOrDefaultAsync();
        if (closed != null) { from = closed.From; to = closed.To; }
        var sources = await commissions.Sources([input.CompanyId], from, to, input.CustomerId);
        if (input.SaleId > 0)
        {
            var oldIds = await db.ElectronicTrades.AsNoTracking().Where(x => x.DocumentId == input.SaleId && x.CompanyId == input.CompanyId).Select(x => x.Id).ToListAsync();
            sources = sources.Where(x => !oldIds.Contains(x.Id)).ToList();
        }
        var policies = closed != null ? JsonSerializer.Deserialize<List<CommissionPolicy>>(closed.PolicySnapshot, Ledger.Json) ?? [] :
            await db.CommissionPolicies.AsNoTracking().Where(x => x.CompanyId == input.CompanyId && x.Active && (x.To == null || x.To >= from) && x.From <= to).ToListAsync();
        var before = ElectronicCommissions.Calculate(sources, policies).Automatic;
        var prospective = sell.Select((x, i) => new CommissionSource(-i - 1, input.CompanyId, input.CustomerId, x.ProductId, x.Product.CarrierId,
            input.Date, x.Nominal, x.Revenue, "Dự kiến", x.Product.Label));
        return Money.Round(ElectronicCommissions.Calculate(sources.Concat(prospective).ToList(), policies).Automatic - before);
    }

    public async Task<int> SaveDirect(ElectronicDirectInput input, bool post)
    {
        await Require(input.CompanyId, true);
        if (input.RequestKey == Guid.Empty || input.DefaultBuyRate.HasValue && !Money.ValidRate(input.DefaultBuyRate.Value)) throw new BusinessException("Mã yêu cầu hoặc chiết khấu không hợp lệ.");
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        try
        {
            ElectronicDocument purchase, sale;
            string? beforePurchase = null, beforeSale = null;
            var amendment = false;
            int? oldCustomer = null;
            if (input.PurchaseId > 0 || input.SaleId > 0)
            {
                (purchase, sale) = await DirectPair(input.PurchaseId);
                if (sale.Id != input.SaleId || purchase.CompanyId != input.CompanyId || purchase.DirectGroupKey != input.RequestKey) throw new UnauthorizedAccessException();
                if (purchase.Status == ElectronicDocumentStatus.Voided) throw new BusinessException("Không sửa cặp phiếu đã hủy.");
                amendment = purchase.Status == ElectronicDocumentStatus.Posted;
                if (amendment && (!post || !input.PostedEdit)) throw new BusinessException("Mở chức năng sửa cặp phiếu đã ghi sổ và lưu cập nhật, không chuyển thành nháp.");
                Version(purchase.Version, input.PurchaseVersion); Version(sale.Version, input.SaleVersion);
                beforePurchase = Snapshot(purchase); beforeSale = Snapshot(sale);
                oldCustomer = sale.PartnerId;
            }
            else
            {
                if (await db.ElectronicDocuments.AnyAsync(x => x.CompanyId == input.CompanyId && (x.DirectGroupKey == input.RequestKey || x.RequestKey == input.RequestKey)))
                    throw new BusinessException("Yêu cầu này đã tạo cặp phiếu. Kiểm tra danh sách để tránh ghi trùng.");
                purchase = NewDirectDocument(input, false); sale = NewDirectDocument(input, true);
            }
            var buyInput = DirectSide(input, false); var sellInput = DirectSide(input, true);
            var buy = post ? await PrepareLines(buyInput) : await PrepareDraft(buyInput);
            var sell = post ? await PrepareLines(sellInput) : await PrepareDraft(sellInput);
            if (amendment)
            {
                await ArchivePosting(purchase, sale);
                purchase = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == input.PurchaseId);
                sale = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == input.SaleId);
                AttachPrepared(buy.Concat(sell));
            }
            if (post)
            {
                if (!await access.Has("electronic.confirm", input.CompanyId)) throw new UnauthorizedAccessException();
                await CheckOpeningDate(input.CompanyId, input.SupplierId, false, input.Date);
                await CheckOpeningDate(input.CompanyId, input.CustomerId, true, input.Date);
                await CheckBalanceChange(input.CompanyId, input.SupplierId, false, input.Date, -buy.Sum(x => x.Cost));
                await CheckBalanceChange(input.CompanyId, input.CustomerId, true, input.Date, -sell.Sum(x => x.Revenue));
                await EstimateDirectCommission(input, sell);
            }
            SetDirectDocument(purchase, buyInput, buy, post);
            if (purchase.Id == 0) { purchase.Number = await DocumentNumbers.Next(db, input.CompanyId, false); db.ElectronicDocuments.Add(purchase); }
            if (post) await Post(purchase);
            Revision(purchase, amendment ? "Sửa nhập trực tiếp đã ghi sổ" : post ? "Ghi sổ nhập trực tiếp" : "Lưu nháp nhập trực tiếp", beforePurchase);
            await db.SaveChangesAsync();
            SetDirectDocument(sale, sellInput, sell, post);
            if (sale.Id == 0) { sale.Number = await DocumentNumbers.Next(db, input.CompanyId, true); db.ElectronicDocuments.Add(sale); }
            if (post) await Post(sale, purchase.Id);
            Revision(sale, amendment ? "Sửa xuất trực tiếp đã ghi sổ" : post ? "Ghi sổ xuất trực tiếp" : "Lưu nháp xuất trực tiếp", beforeSale);
            await db.SaveChangesAsync();
            if (post) await commissions.Synchronize(input.CompanyId, input.CustomerId);
            if (amendment && oldCustomer.HasValue && oldCustomer != input.CustomerId) await commissions.Synchronize(input.CompanyId, oldCustomer.Value);
            await transaction.CommitAsync();
            return sale.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    private ElectronicDocument NewDirectDocument(ElectronicDirectInput input, bool outgoing) => new() { CompanyId = input.CompanyId, Outgoing = outgoing,
        DirectGroupKey = input.RequestKey, RequestKey = outgoing ? Guid.NewGuid() : input.RequestKey, CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow };

    private void SetDirectDocument(ElectronicDocument document, ElectronicDocumentInput input, List<ElectronicTrade> lines, bool post)
    {
        if (document.Id > 0) db.ElectronicTrades.RemoveRange(document.Lines);
        document.Lines = lines; document.PartnerId = input.PartnerId > 0 ? input.PartnerId : null; document.Date = input.Date;
        document.Reference = input.Reference?.Trim() ?? ""; document.Note = input.Note?.Trim() ?? ""; document.DraftRows = post ? null : input.Rows;
        document.UpdatedBy = access.Actor; document.UpdatedAt = DateTime.UtcNow;
    }

    private async Task ConfirmDirect(int id, string version)
    {
        var input = await LoadDirect(id);
        if (input.PostedEdit) throw new BusinessException("Cặp phiếu đã ghi sổ. Không ghi sổ lần nữa.");
        if (id == input.PurchaseId) input.PurchaseVersion = version; else input.SaleVersion = version;
        await SaveDirect(input, true);
    }

    private async Task CancelDirect(int id, string version, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) throw new BusinessException("Nhập lý do hủy, tối đa 500 ký tự.");
        await using var transaction = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
        try
        {
            var (purchase, sale) = await DirectPair(id);
            var anchor = id == purchase.Id ? purchase : sale;
            Version(anchor.Version, version);
            if (anchor.Status == ElectronicDocumentStatus.Voided) throw new BusinessException("Cặp phiếu đã hủy.");
            if (!await access.Has(anchor.Status == ElectronicDocumentStatus.Draft ? "electronic.edit" : "electronic.cancel", anchor.CompanyId)) throw new UnauthorizedAccessException();
            var ids = purchase.Lines.Concat(sale.Lines).Select(x => x.Id).ToArray();
            if (await db.ElectronicReturns.AnyAsync(x => ids.Contains(x.OriginalId) && !x.Voided)) throw new BusinessException("Hủy các khoản trả/giảm liên quan trước khi hủy cặp phiếu.");
            var purchaseIds = purchase.Lines.Select(x => x.Id).ToArray();
            if (await db.ElectronicAllocations.AnyAsync(x => purchaseIds.Contains(x.PurchaseId) && x.Sale.DocumentId != sale.Id && x.Sale.Posted && !x.Sale.Voided))
                throw new BusinessException("Nguồn nhập đã được xuất ở phiếu khác; kiểm tra các phiếu liên quan.");
            foreach (var document in new[] { sale, purchase })
            {
                var before = Snapshot(document);
                document.Status = ElectronicDocumentStatus.Voided; document.VoidReason = reason.Trim(); document.VoidedBy = document.UpdatedBy = access.Actor;
                document.VoidedAt = document.UpdatedAt = DateTime.UtcNow;
                foreach (var line in document.Lines) { line.Voided = true; line.VoidReason = reason.Trim(); line.VoidedBy = access.Actor; line.VoidedAt = DateTime.UtcNow; }
                Revision(document, "Hủy cặp nhập – xuất trực tiếp", before);
            }
            await db.SaveChangesAsync();
            if (sale.PartnerId.HasValue) await commissions.Synchronize(sale.CompanyId, sale.PartnerId.Value);
            await transaction.CommitAsync();
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }
}
