using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public sealed partial class ElectronicCards
{
    public static List<ElectronicLineInput> ReadLines(string? json, bool allowEmpty = false)
    {
        if (json == null || json.Length > 150_000) throw new BusinessException("Dữ liệu phiếu vượt giới hạn.");
        try
        {
            var lines = JsonSerializer.Deserialize<List<ElectronicLineInput>>(json, Ledger.Json);
            if (lines == null || lines.Count > 200 || !allowEmpty && lines.Count < 1 || lines.Any(x => x == null))
                throw new BusinessException("Phiếu cần từ 1 đến 200 dòng sản phẩm.");
            return lines;
        }
        catch (JsonException) { throw new BusinessException("Dữ liệu dòng hàng không hợp lệ."); }
    }

    private static void Version(byte[] actual, string? version)
    {
        try { if (version == null || !actual.SequenceEqual(Convert.FromBase64String(version))) throw new FormatException(); }
        catch (FormatException) { throw new BusinessException("Phiếu đã thay đổi. Tải lại trang trước khi tiếp tục."); }
    }

    private static string Snapshot(ElectronicDocument document) => JsonSerializer.Serialize(new
    {
        document.Number, document.CompanyId, document.PartnerId, document.Date, document.Outgoing,
        document.Status, document.Reference, document.Note, document.VoidReason, document.DraftRows, document.DirectGroupKey,
        Lines = document.Lines.Select(x => new { x.ProductId, x.Quantity, x.Nominal, x.BuyRate, x.SellRate, x.Cost, x.Revenue, x.RateOverride, x.CostKnown })
    }, Ledger.Json);

    private void Revision(ElectronicDocument document, string action, string? before)
    {
        db.ElectronicDocumentChanges.Add(new ElectronicDocumentChange { Document = document, CompanyId = document.CompanyId,
            Actor = access.Actor, At = DateTime.UtcNow, Action = action, Before = before, After = Snapshot(document) });
        access.Log($"Điện tử: {action} {document.Number}", document.CompanyId);
    }

    private async Task<List<ElectronicTrade>> PrepareLines(ElectronicDocumentInput input)
    {
        await Require(input.CompanyId, true);
        CheckDate(input.Date);
        await CheckPartner(input.CompanyId, input.PartnerId, input.Outgoing, true);
        if (input.Reference?.Length > 100 || input.Note?.Length > 500) throw new BusinessException("Số tham chiếu hoặc ghi chú quá dài.");
        var rows = ReadLines(input.Rows);
        var ids = rows.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.ElectronicProducts.Include(x => x.Network).Where(x => ids.Contains(x.Id) && x.CompanyId == input.CompanyId && x.Active)
            .ToDictionaryAsync(x => x.Id);
        var result = new List<ElectronicTrade>();
        var canOverride = await access.Has("electronic.rate", input.CompanyId);
        var configured = await db.ElectronicRates.AsNoTracking().Where(x => x.CompanyId == input.CompanyId && x.PartnerId == input.PartnerId &&
            x.Outgoing == input.Outgoing && ids.Contains(x.ProductId) && x.Active && x.EffectiveFrom <= input.Date &&
            (x.EffectiveTo == null || x.EffectiveTo >= input.Date)).OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.Id).ToListAsync();
        var rateByProduct = configured.GroupBy(x => x.ProductId).ToDictionary(x => x.Key, x => (decimal?)x.First().Rate);
        var retained = input.Id > 0 ? await db.ElectronicTrades.AsNoTracking().Where(x => x.DocumentId == input.Id && x.CompanyId == input.CompanyId &&
            x.PartnerId == input.PartnerId && x.Outgoing == input.Outgoing && x.Date == input.Date && (x.RateOverride || x.Document.Status == ElectronicDocumentStatus.Posted || !x.Product.TrackStock && x.CostKnown)).ToListAsync() : [];
        foreach (var row in rows)
        {
            if (!products.TryGetValue(row.ProductId, out var product) || product.Network is { Active: false } || product.ScopeCompanyId != null && product.ScopeCompanyId != input.CompanyId)
                throw new BusinessException("Sản phẩm không thuộc công ty hoặc đã ngừng hoạt động.");
            var pin = product.Kind == ElectronicProductKind.Pincode;
            if (pin && row.Quantity is < 1 or > 1_000_000_000) throw new BusinessException("Số lượng Pincode phải từ 1 đến 1.000.000.000.");
            var nominal = pin ? product.Face * (decimal)row.Quantity : row.Nominal;
            if (decimal.Round(nominal, 0) != nominal) throw new BusinessException("Tổng mệnh giá phải là số nguyên đồng.");
            var automatic = rateByProduct.GetValueOrDefault(row.ProductId);
            var manual = row.Rate.HasValue && row.Rate != automatic;
            if (manual && !canOverride && !retained.Any(x => x.ProductId == row.ProductId && (input.Outgoing ? x.SellRate : x.BuyRate) == row.Rate))
                throw new UnauthorizedAccessException();
            var rate = row.Rate ?? automatic ?? throw new BusinessException("Thiết lập chiết khấu hoặc nhập chiết khấu theo quyền.");
            var amount = Net(nominal, rate);
            var salesOnly = input.Outgoing && pin && !product.TrackStock;
            if (row.Cost.HasValue && (!salesOnly || row.Cost < 0 || row.Cost > MaxAmount || Money.Round(row.Cost.Value) != row.Cost.Value))
                throw new BusinessException("Giá vốn thực tế không hợp lệ.");
            if (row.Cost.HasValue && !canOverride && !retained.Any(x => x.ProductId == row.ProductId && x.CostKnown && x.Cost == row.Cost)) throw new UnauthorizedAccessException();
            result.Add(new ElectronicTrade { CompanyId = input.CompanyId, PartnerId = input.PartnerId, Date = input.Date,
                Outgoing = input.Outgoing, ProductId = row.ProductId, Product = product, Quantity = pin ? row.Quantity : 0,
                Nominal = nominal, BuyRate = input.Outgoing ? 0 : rate, SellRate = input.Outgoing ? rate : 0,
                Cost = salesOnly ? row.Cost ?? 0 : input.Outgoing ? 0 : amount, CostKnown = !salesOnly || row.Cost.HasValue,
                Revenue = input.Outgoing ? amount : 0, RateOverride = manual,
                Posted = false, RequestKey = Guid.NewGuid(), Reference = input.Reference?.Trim() ?? "", Note = input.Note?.Trim() ?? "",
                CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow });
        }
        if (result.Sum(x => x.Nominal) > MaxAmount) throw new BusinessException("Tổng mệnh giá phiếu vượt giới hạn.");
        return result;
    }

    private async Task<List<ElectronicTrade>> PrepareDraft(ElectronicDocumentInput input)
    {
        var rows = ReadLines(input.Rows, true);
        if (input.Date.Year is < 2000 or > 2099 || input.Reference?.Length > 100 || input.Note?.Length > 500)
            throw new BusinessException("Kiểm tra ngày, số tham chiếu và ghi chú của phiếu nháp.");
        if (input.PartnerId != 0 && !await db.ElectronicPartners.AnyAsync(x => x.Id == input.PartnerId && x.CompanyId == input.CompanyId))
            throw new BusinessException("Đối tác không thuộc công ty lập phiếu.");
        var ids = rows.Where(x => x.ProductId > 0).Select(x => x.ProductId).Distinct().ToArray();
        if (await db.ElectronicProducts.CountAsync(x => ids.Contains(x.Id) && x.CompanyId == input.CompanyId) != ids.Length)
            throw new BusinessException("Sản phẩm không thuộc công ty lập phiếu.");
        if (rows.Any(x => x.ProductId < 0 || x.Quantity is < 0 or > 1_000_000_000 || x.Nominal < 0 || x.Nominal > MaxAmount || decimal.Truncate(x.Nominal) != x.Nominal ||
            x.Rate.HasValue && !Money.ValidRate(x.Rate.Value) || x.Cost.HasValue && (x.Cost < 0 || x.Cost > MaxAmount || Money.Round(x.Cost.Value) != x.Cost)))
            throw new BusinessException("Dữ liệu nháp có số lượng, mệnh giá hoặc chiết khấu không hợp lệ.");
        try { return await PrepareLines(input); }
        catch (BusinessException) { return []; }
    }

    public async Task<decimal> Balance(int company, int partner, bool outgoing, DateOnly? at = null)
    {
        await Require(company);
        var funds = db.ElectronicFunds.AsNoTracking().Where(x => x.CompanyId == company && x.PartnerId == partner && x.Outgoing == outgoing && !x.Voided);
        var trades = db.ElectronicTrades.AsNoTracking().Where(x => x.CompanyId == company && x.PartnerId == partner && x.Outgoing == outgoing && x.Posted && !x.Voided);
        if (at.HasValue) { funds = funds.Where(x => x.Date <= at.Value); trades = trades.Where(x => x.Date <= at.Value); }
        var returns = db.ElectronicReturns.AsNoTracking().Where(x => x.CompanyId == company && x.Original.PartnerId == partner &&
            !x.Voided && x.Original.Posted && !x.Original.Voided);
        if (at.HasValue) returns = returns.Where(x => x.Date <= at.Value);
        return await funds.SumAsync(x => x.Amount) - await trades.SumAsync(x => outgoing ? x.Revenue : x.Cost) + (outgoing ? await returns.SumAsync(x => x.Amount) : 0);
    }

    private async Task CheckBalanceChange(int company, int partner, bool outgoing, DateOnly date, decimal delta)
    {
        if (delta >= 0 || await db.ElectronicPartners.AnyAsync(x => x.CompanyId == company && x.Id == partner && x.AllowDebt)) return;
        var funds = await db.ElectronicFunds.AsNoTracking().Where(x => x.CompanyId == company && x.PartnerId == partner &&
            x.Outgoing == outgoing && !x.Voided).GroupBy(x => x.Date).Select(g => new { Date = g.Key, Amount = g.Sum(x => x.Amount) }).ToListAsync();
        var trades = await db.ElectronicTrades.AsNoTracking().Where(x => x.CompanyId == company && x.PartnerId == partner &&
            x.Outgoing == outgoing && x.Posted && !x.Voided).GroupBy(x => x.Date)
            .Select(g => new { Date = g.Key, Amount = -g.Sum(x => outgoing ? x.Revenue : x.Cost) }).ToListAsync();
        var returns = outgoing ? await db.ElectronicReturns.AsNoTracking().Where(x => x.CompanyId == company && x.Original.PartnerId == partner &&
            !x.Voided && x.Original.Posted && !x.Original.Voided).GroupBy(x => x.Date).Select(g => new { Date = g.Key, Amount = g.Sum(x => x.Amount) }).ToListAsync() : [];
        var events = funds.Concat(trades).Concat(returns).Append(new { Date = date, Amount = delta }).GroupBy(x => x.Date).OrderBy(x => x.Key);
        decimal balance = 0;
        foreach (var day in events)
        {
            balance += day.Sum(x => x.Amount);
            if (day.Key >= date && balance < 0) throw new BusinessException("Số dư trả trước không đủ. Nạp tiền hoặc xin cấp chính sách giao dịch công nợ trước khi ghi sổ.");
        }
    }

    public async Task<ElectronicPreview> Preview(ElectronicDocumentInput input)
    {
        var lines = await PrepareLines(input);
        var nominal = lines.Sum(x => x.Nominal);
        var amount = lines.Sum(x => input.Outgoing ? x.Revenue : x.Cost);
        var balance = await Balance(input.CompanyId, input.PartnerId, input.Outgoing);
        return new ElectronicPreview(nominal, nominal - amount, amount, balance, balance + await ReplacedDebit(input.Id, input.CompanyId, input.PartnerId, input.Outgoing) - amount,
            lines.Select(x => new ElectronicPreviewLine(x.ProductId, x.Quantity, x.Nominal, input.Outgoing ? x.SellRate : x.BuyRate,
                input.Outgoing ? x.Revenue : x.Cost)).ToList());
    }

    private async Task Post(ElectronicDocument document, int? directPurchaseId = null)
    {
        if (document.DraftRows != null)
        {
            var lines = await PrepareLines(new ElectronicDocumentInput { Id = document.Id, CompanyId = document.CompanyId, PartnerId = document.PartnerId ?? 0,
                Outgoing = document.Outgoing, Date = document.Date, Rows = document.DraftRows, Reference = document.Reference, Note = document.Note });
            db.ElectronicTrades.RemoveRange(document.Lines);
            document.Lines = lines; document.DraftRows = null;
        }
        if (document.PartnerId is not > 0) throw new BusinessException("Chọn đối tác trước khi ghi sổ phiếu.");
        if (!await access.Has("electronic.confirm", document.CompanyId)) throw new UnauthorizedAccessException();
        CheckDate(document.Date);
        await CheckPartner(document.CompanyId, document.PartnerId.Value, document.Outgoing, true);
        await CheckOpeningDate(document.CompanyId, document.PartnerId.Value, document.Outgoing, document.Date);
        var debit = document.Lines.Sum(x => document.Outgoing ? x.Revenue : x.Cost);
        await CheckBalanceChange(document.CompanyId, document.PartnerId.Value, document.Outgoing, document.Date, -debit);
        var allocations = new List<ElectronicAllocation>();
        var productIds = document.Lines.Select(x => x.ProductId).Distinct().ToArray();
        var available = document.Outgoing ? await db.ElectronicTrades.Where(x => x.CompanyId == document.CompanyId && productIds.Contains(x.ProductId) &&
            !x.Outgoing && x.Posted && !x.Voided && x.Date <= document.Date && (!directPurchaseId.HasValue || x.DocumentId == directPurchaseId)).OrderBy(x => x.Date).ThenBy(x => x.Id).ToListAsync() : [];
        var used = await db.ElectronicAllocations.Where(x => document.Outgoing && x.Purchase.CompanyId == document.CompanyId &&
            productIds.Contains(x.Purchase.ProductId) && x.Sale.Posted && !x.Sale.Voided)
            .GroupBy(x => x.PurchaseId).Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Cost = g.Sum(x => x.Cost) }).ToDictionaryAsync(x => x.Id);
        var restored = await db.ElectronicAllocationReturns.Where(x => document.Outgoing && x.Allocation.Purchase.CompanyId == document.CompanyId &&
            productIds.Contains(x.Allocation.Purchase.ProductId) && !x.Return.Voided && !x.Allocation.Sale.Voided && x.Return.Date <= document.Date)
            .GroupBy(x => x.Allocation.PurchaseId).Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.Quantity), Cost = g.Sum(x => x.Cost) }).ToDictionaryAsync(x => x.Id);
        foreach (var line in document.Lines)
        {
            if (!line.Product.Active || line.Product.Network is { Active: false } || line.Product.ScopeCompanyId != null && line.Product.ScopeCompanyId != document.CompanyId) throw new BusinessException("Sản phẩm đã ngừng hoạt động hoặc ngoài phạm vi công ty.");
            if (!document.Outgoing) { line.Posted = true; continue; }
            if (line.Product.Kind == ElectronicProductKind.Pincode && !line.Product.TrackStock && !directPurchaseId.HasValue) { line.Posted = true; continue; }
            var pin = line.Product.Kind == ElectronicProductKind.Pincode;
            var required = pin ? line.Quantity : checked((long)line.Nominal);
            line.Cost = 0;
            foreach (var purchase in available.Where(x => x.ProductId == line.ProductId))
            {
                var total = pin ? purchase.Quantity : checked((long)purchase.Nominal);
                var reserved = allocations.Where(x => x.PurchaseId == purchase.Id).ToList();
                var consumed = (used.GetValueOrDefault(purchase.Id)?.Quantity ?? 0) - (restored.GetValueOrDefault(purchase.Id)?.Quantity ?? 0) + reserved.Sum(x => x.Quantity);
                var take = Math.Min(total - consumed, required);
                if (take <= 0) continue;
                var remainingCost = purchase.Cost - (used.GetValueOrDefault(purchase.Id)?.Cost ?? 0) + (restored.GetValueOrDefault(purchase.Id)?.Cost ?? 0) - reserved.Sum(x => x.Cost);
                var cost = Money.Round(remainingCost * take / (total - consumed));
                allocations.Add(new ElectronicAllocation { PurchaseId = purchase.Id, Sale = line, Quantity = take, Cost = cost });
                line.Cost += cost; required -= take;
                if (required == 0) break;
            }
            if (required > 0) throw new BusinessException(pin ? "Không đủ số lượng Pincode đã nhập đến ngày xuất." :
                "Chưa đủ nguồn giá vốn Topup đã nhập đến ngày xuất. Ghi nhận tổng mệnh giá mua trước khi xuất.");
            line.CostKnown = true;
            line.Posted = true;
        }
        db.ElectronicAllocations.AddRange(allocations);
        document.Status = ElectronicDocumentStatus.Posted;
        document.PostedAt = DateTime.UtcNow;
    }

    public async Task<int> SaveDocument(ElectronicDocumentInput input, bool post)
    {
        await Require(input.CompanyId, true);
        if (input.RequestKey == Guid.Empty) throw new BusinessException("Mã yêu cầu phiếu không hợp lệ.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        try
        {
            ElectronicDocument document;
            string? before = null;
            var amendment = false;
            int? oldPartner = null;
            if (input.Id > 0)
            {
                document = await db.ElectronicDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == input.Id)
                    ?? throw new BusinessException("Không tìm thấy phiếu.");
                await Require(document.CompanyId, true);
                if (document.DirectGroupKey.HasValue) throw new BusinessException("Sửa cặp phiếu tại trang Nhập – Xuất trực tiếp.");
                if (document.CompanyId != input.CompanyId || document.Outgoing != input.Outgoing || document.Status == ElectronicDocumentStatus.Voided)
                    throw new BusinessException("Không sửa phiếu đã hủy, công ty hoặc chiều giao dịch.");
                amendment = document.Status == ElectronicDocumentStatus.Posted;
                if (amendment && (!post || !input.PostedEdit)) throw new BusinessException("Mở chức năng sửa phiếu đã ghi sổ và lưu cập nhật, không chuyển thành nháp.");
                Version(document.Version, input.Version);
                before = Snapshot(document);
                oldPartner = document.PartnerId;
            }
            else
            {
                if (await db.ElectronicDocuments.AnyAsync(x => x.CompanyId == input.CompanyId && x.RequestKey == input.RequestKey))
                    throw new BusinessException("Yêu cầu này đã tạo phiếu. Kiểm tra danh sách để tránh ghi trùng.");
                document = new ElectronicDocument { CompanyId = input.CompanyId, RequestKey = input.RequestKey,
                    Number = await DocumentNumbers.Next(db, input.CompanyId, input.Outgoing), Outgoing = input.Outgoing,
                    CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow };
            }
            var lines = post ? await PrepareLines(input) : await PrepareDraft(input);
            if (amendment)
            {
                await ArchivePosting(document);
                document = await db.ElectronicDocuments.Include(x => x.Lines).SingleAsync(x => x.Id == input.Id);
                AttachPrepared(lines);
            }
            if (document.Id > 0) db.ElectronicTrades.RemoveRange(document.Lines);
            document.Lines = lines;
            document.PartnerId = input.PartnerId == 0 ? null : input.PartnerId; document.Date = input.Date;
            document.DraftRows = post ? null : input.Rows;
            document.Reference = input.Reference?.Trim() ?? ""; document.Note = input.Note?.Trim() ?? "";
            document.UpdatedAt = DateTime.UtcNow; document.UpdatedBy = access.Actor;
            if (post) await Post(document);
            if (document.Id == 0) db.ElectronicDocuments.Add(document);
            Revision(document, amendment ? "Sửa phiếu đã ghi sổ" : post ? "Ghi sổ" : before == null ? "Tạo nháp" : "Sửa nháp", before);
            await db.SaveChangesAsync();
            if (post && document.Outgoing) await commissions.Synchronize(document.CompanyId, document.PartnerId!.Value);
            if (amendment && document.Outgoing && oldPartner.HasValue && oldPartner != document.PartnerId) await commissions.Synchronize(document.CompanyId, oldPartner.Value);
            await transaction.CommitAsync();
            return document.Id;
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task ConfirmDocument(int id, string version)
    {
        if (await db.ElectronicDocuments.AnyAsync(x => x.Id == id && x.DirectGroupKey != null)) { await ConfirmDirect(id, version); return; }
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        try
        {
            var document = await db.ElectronicDocuments.Include(x => x.Lines).ThenInclude(x => x.Product).ThenInclude(x => x.Network)
                .SingleOrDefaultAsync(x => x.Id == id) ?? throw new BusinessException("Không tìm thấy phiếu.");
            await Require(document.CompanyId);
            if (document.Status != ElectronicDocumentStatus.Draft) throw new BusinessException("Chỉ ghi sổ phiếu nháp một lần.");
            Version(document.Version, version);
            var before = Snapshot(document);
            await Post(document);
            document.UpdatedAt = DateTime.UtcNow; document.UpdatedBy = access.Actor;
            Revision(document, "Ghi sổ", before);
            await db.SaveChangesAsync();
            if (document.Outgoing && document.PartnerId.HasValue) await commissions.Synchronize(document.CompanyId, document.PartnerId.Value);
            await transaction.CommitAsync();
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task CancelDocument(int id, string version, string reason)
    {
        if (await db.ElectronicDocuments.AnyAsync(x => x.Id == id && x.DirectGroupKey != null)) { await CancelDirect(id, version, reason); return; }
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) throw new BusinessException("Nhập lý do hủy, tối đa 500 ký tự.");
        await using var transaction = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        try
        {
            var document = await db.ElectronicDocuments.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == id)
                ?? throw new BusinessException("Không tìm thấy phiếu.");
            await Require(document.CompanyId);
            if (!await access.Has(document.Status == ElectronicDocumentStatus.Draft ? "electronic.edit" : "electronic.cancel", document.CompanyId))
                throw new UnauthorizedAccessException();
            Version(document.Version, version);
            if (document.Status == ElectronicDocumentStatus.Voided) throw new BusinessException("Phiếu đã hủy.");
            var ids = document.Lines.Select(x => x.Id).ToArray();
            if (await db.ElectronicReturns.AnyAsync(x => ids.Contains(x.OriginalId) && !x.Voided))
                throw new BusinessException("Hủy các khoản trả/giảm liên quan trước khi hủy phiếu gốc.");
            if (!document.Outgoing && await db.ElectronicAllocations.AnyAsync(x => ids.Contains(x.PurchaseId) && x.Sale.Posted && !x.Sale.Voided))
                throw new BusinessException("Phiếu nhập đã được xuất. Hủy các phiếu xuất liên quan trước.");
            var before = Snapshot(document);
            document.Status = ElectronicDocumentStatus.Voided; document.VoidReason = reason.Trim();
            document.VoidedBy = access.Actor; document.VoidedAt = DateTime.UtcNow;
            document.UpdatedBy = access.Actor; document.UpdatedAt = DateTime.UtcNow;
            foreach (var line in document.Lines)
            {
                line.Voided = true; line.VoidReason = document.VoidReason; line.VoidedBy = access.Actor; line.VoidedAt = document.VoidedAt;
            }
            Revision(document, "Hủy phiếu", before);
            await db.SaveChangesAsync();
            if (document.Outgoing && document.PartnerId.HasValue) await commissions.Synchronize(document.CompanyId, document.PartnerId.Value);
            await transaction.CommitAsync();
        }
        catch { db.ChangeTracker.Clear(); throw; }
    }
}
