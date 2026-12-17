using System.Data;
using System.Text.Json;
using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public partial class Ledger(CardDb db, Access access, ILedgerLock ledgerLock, SaleStock saleStock)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
    public static string Title(DocumentKind kind) => kind switch
    {
        DocumentKind.Receipt => "Nhập thẻ", DocumentKind.Sale => "Xuất thẻ",
        DocumentKind.TransferOut => "Chuyển công ty", DocumentKind.TransferIn => "Nhận chuyển kho",
        DocumentKind.CustomerReturn => "Khách hàng trả thẻ", DocumentKind.SupplierReturn => "Trả nhà cung cấp",
        _ => "Đảo giao dịch"
    };

    public static List<LineInput> Parse(string json)
    {
        if (json.Length > 150_000) throw new BusinessException("Dữ liệu phiếu quá lớn.");
        try
        {
            var rows = JsonSerializer.Deserialize<List<LineInput>>(json, Json);
            if (rows is null || rows.Count is < 1 or > 500 || rows.Any(x => x == null))
                throw new BusinessException("Mỗi phiếu cần từ 1 đến 500 dải sêri.");
            return rows;
        }
        catch (JsonException) { throw new BusinessException("Dữ liệu dòng hàng không hợp lệ."); }
    }

    public Task<decimal?> Rate(int company, int? partner, int product, bool outgoing) =>
        db.Discounts.AsNoTracking().Where(x => x.CompanyId == company && x.ProductId == product &&
            x.Outgoing == outgoing && (x.PartnerId == null || x.PartnerId == partner))
            .OrderByDescending(x => x.PartnerId).Select(x => x.BaseRate ?? x.Rate).FirstOrDefaultAsync();

    public static List<SaleDraftGroup> ReadSaleDraft(string json)
    {
        if (json.Length > 150_000) throw new BusinessException("Dữ liệu phiếu vượt giới hạn.");
        try
        {
            var groups = JsonSerializer.Deserialize<List<SaleDraftGroup>>(json, Json);
            if (groups == null || groups.Count > 500 || groups.Any(g => g == null || g.Ranges == null ||
                g.Rate?.Length > 20 || g.Ranges.Any(r => r == null || r.Start?.Length > 38 || r.End?.Length > 38 || r.Quantity?.Length > 13)) ||
                groups.Sum(g => g.Ranges.Count) > 500) throw new BusinessException("Dữ liệu nháp không hợp lệ hoặc vượt quá 500 dải.");
            return groups;
        }
        catch (JsonException) { throw new BusinessException("Dữ liệu nháp không hợp lệ."); }
    }

    private static List<LineInput> SaleDraftLines(string json, bool strict)
    {
        var lines = new List<LineInput>();
        foreach (var group in ReadSaleDraft(json))
        foreach (var row in group.Ranges)
        {
            if (string.IsNullOrWhiteSpace(row.Start) && string.IsNullOrWhiteSpace(row.End) && string.IsNullOrWhiteSpace(row.Quantity)) continue;
            try
            {
                if (group.ProductId <= 0) throw new BusinessException("Chọn loại thẻ cho dải sêri.");
                var start = row.Start?.Trim() ?? "";
                var end = row.End?.Trim() ?? "";
                if (row.ByCount)
                {
                    if (!BigInteger.TryParse(start, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ||
                        !long.TryParse(row.Quantity, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ||
                        count is < 1 or > 1_000_000_000_000L)
                        throw new BusinessException("Kiểm tra sêri đầu và số lượng.");
                    end = (value + count - 1).ToString($"D{start.Length}", CultureInfo.InvariantCulture);
                }
                var range = new SerialRange(start, end);
                decimal? rate = null;
                if (group.Manual)
                {
                    if (!decimal.TryParse(group.Rate, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ||
                        !Money.ValidRate(value)) throw new BusinessException("Kiểm tra mức chiết khấu.");
                    rate = value;
                }
                if (group.BaseRate.HasValue && !Money.ValidRate(group.BaseRate.Value)) throw new BusinessException("Kiểm tra chiết khấu cơ bản.");
                lines.Add(new LineInput(group.ProductId, range.Start, range.End, rate, group.BaseRate));
            }
            catch (BusinessException ex)
            {
                if (strict) throw new BusinessException($"Dải {row.Start}–{row.End}: {ex.Message}");
            }
        }
        if (strict && lines.Count == 0) throw new BusinessException("Thêm ít nhất một dải sêri vào phiếu.");
        return lines;
    }

    private async Task<List<DocumentLine>> BuildLines(Document d, List<LineInput> input, bool draft = false)
    {
        var ids = input.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.Include(x => x.Carrier).Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        var rates = await db.Discounts.Where(x => x.CompanyId == d.CompanyId &&
            (x.PartnerId == null || x.PartnerId == d.PartnerId) && ids.Contains(x.ProductId) &&
            x.Outgoing == (d.Kind != DocumentKind.Receipt)).ToListAsync();
        var lines = new List<DocumentLine>();
        foreach (var row in input)
        {
            if (!products.TryGetValue(row.ProductId, out var product) ||
                ((!product.Carrier.Active || !product.Active || product.ScopeCompanyId != null && product.ScopeCompanyId != d.CompanyId) && d.Kind is DocumentKind.Receipt or DocumentKind.Sale or DocumentKind.TransferOut))
            {
                if (draft) continue;
                throw new BusinessException(product == null ? "Chọn loại thẻ cho mỗi dòng." : $"Nhà mạng {product.Carrier.Name} đang tắt.");
            }
            var range = new SerialRange(row.Start, row.End);
            var configured = rates.Where(x => x.ProductId == row.ProductId).OrderByDescending(x => x.PartnerId).FirstOrDefault();
            var compensation = row.Rate ?? configured?.Rate;
            var rate = row.BaseRate ?? configured?.BaseRate ?? compensation;
            if (rate is null && d.Kind is not (DocumentKind.CustomerReturn or DocumentKind.SupplierReturn or DocumentKind.Reversal))
            {
                if (draft) continue;
                throw new BusinessException("Nhập chiết khấu cho dòng chưa có mức mặc định.");
            }
            if (rate.HasValue && !Money.ValidRate(rate.Value) || compensation.HasValue && !Money.ValidRate(compensation.Value))
                throw new BusinessException("Chiết khấu phải từ 0 đến 100%, tối đa 4 chữ số thập phân.");
            lines.Add(new DocumentLine { Product = product, ProductId = product.Id, Start = range.Start, End = range.End,
                Face = product.Face, CarrierName = product.Carrier.Name, Quantity = range.Quantity, Rate = rate ?? 0, RateOverride = row.Rate.HasValue,
                CompensationRate = compensation,
                CommissionIncome = d.Kind == DocumentKind.Receipt ? Money.Round(range.Quantity * Math.Max(0, Money.Unit(product.Face, rate ?? 0) - Money.Unit(product.Face, compensation ?? rate ?? 0))) : 0,
                CommissionExpense = d.Kind == DocumentKind.Sale ? Money.Round(range.Quantity * Math.Max(0, Money.Unit(product.Face, rate ?? 0) - Money.Unit(product.Face, compensation ?? rate ?? 0))) : 0,
                Amount = Money.Round(range.Quantity * Money.Unit(product.Face, rate ?? 0)) });
        }
        if (draft) return lines;
        foreach (var group in lines.GroupBy(x => (x.Product.CarrierId, x.Start.Length)))
        {
            string? end = null;
            foreach (var line in group.OrderBy(x => x.Start, StringComparer.Ordinal))
            {
                if (end != null && SerialRange.Compare(line.Start, end) <= 0)
                    throw new BusinessException("Có dải sêri chồng lấn trong phiếu.");
                end = line.End;
            }
        }
        return lines;
    }

    private IQueryable<CardRange> Overlap(int carrier, SerialRange range) =>
        db.OverlappingRanges(carrier, range.Width, range.Start, range.End);

    private async Task<List<CardRange>> Match(Document d, DocumentLine line, Dictionary<int, Movement>? referenced)
    {
        var range = new SerialRange(line.Start, line.End);
        var stock = await Overlap(line.Product.CarrierId, range).OrderBy(x => x.Start).ToListAsync();
        if (d.Kind == DocumentKind.Receipt)
        {
            if (stock.Count > 0) throw new BusinessException($"Dải {line.Start}–{line.End} chồng lấn sêri đã đăng ký.");
            return stock;
        }
        var next = range.Start;
        foreach (var item in stock)
        {
            var part = range.Intersect(new(item.Start, item.End));
            var previous = referenced?.GetValueOrDefault(item.LastMovementId);
            var valid = d.Kind switch
            {
                DocumentKind.CustomerReturn => previous != null && item.OwnerId == null,
                DocumentKind.SupplierReturn => item.RootId == d.OriginalId && item.OwnerId == d.CompanyId,
                DocumentKind.Reversal => previous != null && item.OwnerId == previous.ToId,
                _ => item.OwnerId == d.CompanyId
            };
            if (part.Start != next || item.ProductId != line.ProductId || !valid)
                throw new BusinessException($"Dải {range.Start}–{range.End} không còn đủ thẻ hợp lệ cho giao dịch này.");
            if (part.End == range.End) return stock;
            next = SerialRange.Step(part.End, 1);
        }
        throw new BusinessException($"Dải {range.Start}–{range.End} không còn đủ thẻ hợp lệ cho giao dịch này.");
    }

    private async Task<Document?> Original(Document d)
    {
        if (d.Kind is not (DocumentKind.CustomerReturn or DocumentKind.SupplierReturn or DocumentKind.Reversal)) return null;
        var source = await db.Documents.Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == d.OriginalId && x.ConfirmedAt != null)
            ?? throw new BusinessException("Chọn chứng từ gốc đã xác nhận.");
        if (source.CompanyId != d.CompanyId) throw new UnauthorizedAccessException();
        if (!await access.Has(Perm.Document(source.Kind, "view"), source.CompanyId)) throw new UnauthorizedAccessException();
        if (source.ToCompanyId is int target && !await access.Has("adjust", target)) throw new UnauthorizedAccessException();
        if (d.Kind == DocumentKind.CustomerReturn && source.Kind != DocumentKind.Sale ||
            d.Kind == DocumentKind.SupplierReturn && source.Kind != DocumentKind.Receipt ||
            d.Kind == DocumentKind.Reversal && source.Kind is DocumentKind.TransferIn or DocumentKind.Reversal)
            throw new BusinessException("Loại chứng từ gốc không phù hợp.");
        d.PartnerId = source.PartnerId;
        d.ToCompanyId = source.ToCompanyId;
        return source;
    }

    private async Task<Dictionary<int, Movement>?> References(Document? original) => original == null ? null :
        await db.Movements.Where(x => x.DocumentId == original.Id).ToDictionaryAsync(x => x.Id);

    private async Task ValidateHeader(Document d)
    {
        if (d.Date == default || d.Date > Today || !await db.Companies.AnyAsync(x => x.Id == d.CompanyId))
            throw new BusinessException("Chọn công ty và ngày chứng từ hợp lệ.");
        if (d.Kind == DocumentKind.TransferOut)
        {
            if (d.ToCompanyId is not int target || target == d.CompanyId || !await db.Companies.AnyAsync(x => x.Id == target))
                throw new BusinessException("Chọn công ty nhận khác công ty giao.");
            if (!await access.Has("transfer", target)) throw new UnauthorizedAccessException();
        }
        if (d.Kind is DocumentKind.Sale or DocumentKind.Receipt)
        {
            var flags = d.Kind == DocumentKind.Sale ? PartnerKind.Customer : PartnerKind.Supplier;
            if (!await db.Partners.AnyAsync(x => x.Id == d.PartnerId && (x.Kind & flags) == flags && (x.CardScope & PartnerCardScope.Paper) != 0))
                throw new BusinessException("Chọn đối tác phù hợp với loại phiếu.");
        }
    }

    public async Task<object> Preview(DocumentInput input)
    {
        if (input.PostedEdit && input.Id > 0)
        {
            await using var tx = await db.Database.BeginTransactionAsync(); await ledgerLock.Acquire();
            try
            {
                var d = await db.Documents.Include(x => x.Lines).Include(x => x.DiscountReconciliation).SingleOrDefaultAsync(x => x.Id == input.Id)
                    ?? throw new BusinessException("Không tìm thấy phiếu.");
                if (d.CompanyId != input.CompanyId || d.Kind != input.Kind || d.ConfirmedAt == null) throw new UnauthorizedAccessException();
                CheckDraft(d, input.Version, true);
                await RestorePaperPosting(d);
                return await PreviewCore(input);
            }
            finally { await tx.RollbackAsync(); db.ChangeTracker.Clear(); }
        }
        return await PreviewCore(input);
    }

    private async Task<object> PreviewCore(DocumentInput input)
    {
        if (!await access.Has(Perm.Document(input.Kind, input.Id == 0 ? "create" : "edit"), input.CompanyId))
            throw new UnauthorizedAccessException();
        var d = new Document { Kind = input.Kind, CompanyId = input.CompanyId, PartnerId = input.PartnerId, ToCompanyId = input.ToCompanyId,
            Date = input.Date, OriginalId = input.OriginalId };
        var original = await Original(d);
        await ValidateHeader(d);
        var refs = await References(original);
        var inputs = d.Kind == DocumentKind.Reversal
            ? refs!.Values.Select(x => new LineInput(x.ProductId, x.Start, x.End, x.Rate)).ToList()
            : d.Kind is DocumentKind.Receipt or DocumentKind.Sale && input.SaleDraft != null ? SaleDraftLines(input.SaleDraft, true) : Parse(input.Rows);
        var lines = await BuildLines(d, inputs);
        if (d.Kind == DocumentKind.Sale)
        {
            var issue = (await saleStock.Check(d.CompanyId, d.Date, inputs)).SelectMany(x => x.Issues).FirstOrDefault();
            if (issue != null) throw new BusinessException($"Dải {issue.Start}–{issue.End}: {issue.Reason}.");
        }
        else foreach (var line in lines) await Match(d, line, refs);
        return new { count = lines.Sum(x => x.Quantity), amount = lines.Sum(x => x.Amount) };
    }

    public async Task<int> Save(DocumentInput input, bool confirm)
    {
        try { return await SaveCore(input, confirm, false); }
        catch { db.ChangeTracker.Clear(); throw; }
    }

    public async Task ConfirmDraft(int id, string version)
    {
        var d = await db.Documents.AsNoTracking().Include(x => x.Lines).Include(x => x.DiscountReconciliation)
            .SingleOrDefaultAsync(x => x.Id == id)
            ?? throw new BusinessException("Không tìm thấy phiếu.");
        if (!await access.Has(Perm.Document(d.Kind, "confirm"), d.CompanyId)) throw new UnauthorizedAccessException();
        var input = new DocumentInput
        {
            Id = d.Id, Version = version, Kind = d.Kind, CompanyId = d.CompanyId, ToCompanyId = d.ToCompanyId,
            PartnerId = d.PartnerId, Date = d.Date, Number = d.Number, ExternalNumber = d.ExternalNumber,
            DeliveryAddress = d.DeliveryAddress, Reason = d.Reason, Note = d.Note, OriginalId = d.OriginalId,
            ReconcileDiscountSeparately = d.DiscountReconciliation != null,
            SaleDraft = d.SaleDraft,
            Rows = JsonSerializer.Serialize(d.Lines.Select(x => new LineInput(x.ProductId, x.Start, x.End,
                x.RateOverride ? x.CompensationRate ?? x.Rate : null)), Json)
        };
        await SaveCore(input, true, true);
    }

    private async Task<int> SaveCore(DocumentInput input, bool confirm, bool confirmDraft)
    {
        if (!Enum.IsDefined(input.Kind) || input.Kind == DocumentKind.TransferIn)
            throw new BusinessException("Loại phiếu không hợp lệ.");
        if (!confirmDraft && !await access.Has(Perm.Document(input.Kind, input.Id == 0 ? "create" : "edit"), input.CompanyId))
            throw new UnauthorizedAccessException();
        if (confirm && !await access.Has(Perm.Document(input.Kind, "confirm"), input.CompanyId))
            throw new UnauthorizedAccessException();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await ledgerLock.Acquire();
        var d = input.Id == 0 ? new Document { Kind = input.Kind, CompanyId = input.CompanyId, CreatedBy = access.Actor } :
            await db.Documents.Include(x => x.Lines).Include(x => x.DiscountReconciliation).SingleOrDefaultAsync(x => x.Id == input.Id)
            ?? throw new BusinessException("Không tìm thấy phiếu.");
        if (d.Kind != input.Kind || d.CompanyId != input.CompanyId) throw new UnauthorizedAccessException();
        var amendment = d.ConfirmedAt.HasValue;
        CheckDraft(d, input.Version, amendment && input.PostedEdit && confirm && d.Kind is DocumentKind.Receipt or DocumentKind.Sale);
        string? revisionBefore = null;
        if (amendment)
        {
            if (!string.IsNullOrWhiteSpace(input.Number) && input.Number.Trim() != d.Number) throw new BusinessException("Giữ nguyên số phiếu khi sửa chứng từ đã xác nhận.");
            revisionBefore = await PaperRevisionSnapshot(d);
            d = await RestorePaperPosting(d);
        }
        if (d.ToCompanyId is int oldTarget && !await access.Has(Perm.Document(d.Kind, "edit"), oldTarget)) throw new UnauthorizedAccessException();
        d.ToCompanyId = d.Kind == DocumentKind.TransferOut ? input.ToCompanyId : null;
        d.PartnerId = d.Kind is DocumentKind.Receipt or DocumentKind.Sale ? input.PartnerId : null;
        d.Date = input.Date;
        d.OriginalId = d.Kind is DocumentKind.CustomerReturn or DocumentKind.SupplierReturn or DocumentKind.Reversal ? input.OriginalId : null;
        d.Number = string.IsNullOrWhiteSpace(input.Number) ? (d.Id > 0 ? d.Number : await DocumentNumbers.Next(db, d.CompanyId,
            d.Kind == DocumentKind.Receipt ? false : d.Kind == DocumentKind.Sale ? true : null)) : input.Number.Trim();
        if (await db.Documents.AnyAsync(x => x.CompanyId == d.CompanyId && x.Number == d.Number && x.Id != d.Id))
            throw new BusinessException("Số phiếu đã được sử dụng trong công ty.");
        if (await db.ElectronicDocuments.AnyAsync(x => x.CompanyId == d.CompanyId && x.Number == d.Number))
            throw new BusinessException("Số phiếu đã được sử dụng trong công ty.");
        d.ExternalNumber = input.ExternalNumber;
        d.DeliveryAddress = input.DeliveryAddress;
        d.Reason = input.Reason;
        d.Note = input.Note;
        d.UpdatedAt = DateTime.UtcNow;
        var original = await Original(d);
        await ValidateHeader(d);
        if (original != null && d.Date < original.Date) throw new BusinessException("Ngày điều chỉnh phải từ ngày chứng từ gốc.");
        var refs = await References(original);
        var serialDraft = d.Kind is DocumentKind.Receipt or DocumentKind.Sale && !confirm && input.SaleDraft != null;
        var inputs = d.Kind == DocumentKind.Reversal
            ? refs!.Values.Select(x => new LineInput(x.ProductId, x.Start, x.End, x.Rate)).ToList()
            : d.Kind is DocumentKind.Receipt or DocumentKind.Sale && input.SaleDraft != null ? SaleDraftLines(input.SaleDraft, confirm) : Parse(input.Rows);
        var lines = await BuildLines(d, inputs, serialDraft);
        if (confirm && d.Kind == DocumentKind.Sale)
        {
            var checks = await saleStock.Check(d.CompanyId, d.Date, inputs);
            var first = checks.SelectMany(x => x.Issues).FirstOrDefault();
            if (first != null) throw new BusinessException($"Dải {first.Start}–{first.End}: {first.Reason}.");
        }
        else if (confirm)
            foreach (var line in lines)
            {
                var matched = await Match(d, line, refs);
                if (matched.Any(x => x.AvailableFrom > d.Date)) throw new BusinessException("Ngày chứng từ đứng trước ngày nhận lô hàng.");
            }
        if (d.Kind == DocumentKind.Sale) SetDiscountReconciliation(d, input.ReconcileDiscountSeparately);
        if (d.Id == 0) db.Documents.Add(d);
        else db.Lines.RemoveRange(d.Lines);
        d.Lines = lines;
        d.SaleDraft = serialDraft ? input.SaleDraft : null;
        if (confirm) d.ConfirmedAt = DateTime.UtcNow;
        if (confirm) await Snapshot(d);
        await db.SaveChangesAsync();
        await SaveAttachment(d, input.Attachment);
        if (confirm)
        {
            if (d.Kind == DocumentKind.TransferOut) await AddTransferReceipt(d);
            foreach (var line in lines)
            {
                var stock = await Match(d, line, refs);
                if (stock.Any(x => x.AvailableFrom > d.Date)) throw new BusinessException("Ngày chứng từ đứng trước ngày nhận lô hàng.");
                await Post(d, line, stock, refs);
            }
        }
        access.Log($"{(confirm ? "Xác nhận" : "Lưu nháp")} {d.Number}", d.CompanyId);
        if (confirm && d.ToCompanyId is int target) access.Log($"Chuyển/điều chỉnh kho {d.Number}", target);
        await db.SaveChangesAsync();
        if (amendment)
        {
            db.DocumentChanges.Add(new DocumentChange { DocumentId = d.Id, CompanyId = d.CompanyId, Actor = access.Actor, At = DateTime.UtcNow,
                Before = revisionBefore!, After = await PaperRevisionSnapshot(d) });
            access.Log($"Sửa phiếu đã xác nhận {d.Number}", d.CompanyId);
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        return d.Id;
    }

    public async Task Delete(int id, string version)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        var d = await db.Documents.FindAsync(id) ?? throw new BusinessException("Không tìm thấy phiếu.");
        if (!await access.Has(Perm.Document(d.Kind, "edit"), d.CompanyId)) throw new UnauthorizedAccessException();
        if (d.ToCompanyId is int target && !await access.Has(Perm.Document(d.Kind, "edit"), target)) throw new UnauthorizedAccessException();
        CheckDraft(d, version);
        db.Documents.Remove(d);
        access.Log($"Xóa nháp {d.Number}", d.CompanyId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task ChangeDiscountReconciliation(int id, bool wasSeparate, bool separate)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        await ledgerLock.Acquire();
        var document = await db.Documents.Include(x => x.DiscountReconciliation)
            .SingleOrDefaultAsync(x => x.Id == id && x.Kind == DocumentKind.Sale && x.ConfirmedAt != null)
            ?? throw new BusinessException("Chọn phiếu xuất đã xác nhận.");
        if (!await access.Has("sale.view", document.CompanyId) || !await access.Has("sale.confirm", document.CompanyId))
            throw new UnauthorizedAccessException();
        var current = document.DiscountReconciliation != null;
        if (current == separate) return;
        if (current != wasSeparate) throw new BusinessException("Hình thức chiết khấu đã thay đổi. Tải lại phiếu để kiểm tra.");
        SetDiscountReconciliation(document, separate);
        access.Log($"Đổi hình thức chiết khấu phiếu {document.Number}: {(separate ? "đối soát riêng" : "trừ trên phiếu")}", document.CompanyId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private void SetDiscountReconciliation(Document document, bool separate)
    {
        if (separate)
            document.DiscountReconciliation ??= new DiscountReconciliation { Document = document };
        else if (document.DiscountReconciliation is { } current)
        {
            db.DiscountReconciliations.Remove(current);
            document.DiscountReconciliation = null;
        }
    }

    private static void CheckDraft(Document d, string? version, bool allowPosted = false)
    {
        if (d.ConfirmedAt != null && !allowPosted) throw new BusinessException("Mở chức năng sửa phiếu đã xác nhận để cập nhật; không chuyển về nháp.");
        if (d.Id != 0 && (version ?? "") != Convert.ToBase64String(d.Version))
            throw new BusinessException("Phiếu đã thay đổi. Tải lại trang để tiếp tục.");
    }

    private async Task Snapshot(Document d)
    {
        var company = await db.Companies.FindAsync(d.CompanyId);
        var partner = d.PartnerId is int id ? await db.Partners.FindAsync(id) : null;
        var receiver = d.ToCompanyId is int target ? await db.Companies.FindAsync(target) : null;
        d.Sender = company!.Name;
        d.SenderAddress = company.Address;
        d.Receiver = receiver?.Name ?? partner?.Name;
        d.ReceiverAddress = d.DeliveryAddress ?? (d.Kind == DocumentKind.Sale ? company.Address : receiver?.Address ?? partner?.Address);
    }

    private async Task SaveAttachment(Document d, IFormFile? file)
    {
        if (file == null) return;
        var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
        if (name.Length > 150 || file.Length is <= 0 or > 10 * 1024 * 1024 ||
            !new[] { ".pdf", ".png", ".jpg", ".jpeg", ".xlsx" }.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase))
            throw new BusinessException("Tệp PDF, ảnh hoặc XLSX tối đa 10 MB.");
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory);
        var attachment = await db.Attachments.FindAsync(d.Id);
        if (attachment == null) db.Attachments.Add(new Attachment { DocumentId = d.Id, Content = memory.ToArray() });
        else attachment.Content = memory.ToArray();
        d.AttachmentName = name;
    }

    private async Task AddTransferReceipt(Document d)
    {
        var incoming = new Document { Kind = DocumentKind.TransferIn, CompanyId = d.ToCompanyId!.Value,
            Date = d.Date, Number = await DocumentNumbers.Next(db, d.ToCompanyId.Value), CreatedBy = d.CreatedBy,
            UpdatedAt = d.UpdatedAt, ConfirmedAt = d.ConfirmedAt, LinkedId = d.Id, Sender = d.Sender, SenderAddress = d.SenderAddress,
            Receiver = d.Receiver, ReceiverAddress = d.ReceiverAddress, Note = d.Note,
            Lines = d.Lines.Select(x => new DocumentLine { ProductId = x.ProductId, Start = x.Start, End = x.End,
                Rate = x.Rate, Face = x.Face, CarrierName = x.CarrierName, Quantity = x.Quantity, Amount = x.Amount }).ToList() };
        db.Documents.Add(incoming);
        await db.SaveChangesAsync();
        d.LinkedId = incoming.Id;
    }

    private async Task Post(Document d, DocumentLine line, List<CardRange> stock, Dictionary<int, Movement>? refs)
    {
        var range = new SerialRange(line.Start, line.End);
        var unit = Money.Unit(line.Face, line.Rate);
        if (d.Kind == DocumentKind.Receipt)
        {
            var movement = NewMovement(d, line, range, d.Id);
            movement.ToId = d.CompanyId;
            movement.TransactionUnit = movement.OriginalUnitCost = movement.ToStockUnit = unit;
            movement.CommissionUnit = Math.Max(0, unit - Money.Unit(line.Face, line.CompensationRate ?? line.Rate));
            movement.OriginalCommissionUnit = movement.CommissionUnit;
            db.Movements.Add(movement);
            await db.SaveChangesAsync();
            db.Ranges.Add(new CardRange { CarrierId = movement.CarrierId, ProductId = line.ProductId, Width = range.Width,
                Start = range.Start, End = range.End, Quantity = range.Quantity, OwnerId = d.CompanyId, RootId = d.Id,
                AcquisitionId = d.Id, Received = d.Date, AvailableFrom = d.Date, OriginalUnitCost = unit, UnitCost = unit,
                CommissionUnit = movement.CommissionUnit, OriginalCommissionUnit = movement.OriginalCommissionUnit, LastMovementId = movement.Id });
            await db.SaveChangesAsync();
            return;
        }

        var operations = new List<(CardRange Stock, SerialRange Part, Movement Move, int Acquisition, DateOnly Received, decimal Cost)>();
        foreach (var item in stock)
        {
            var part = range.Intersect(new(item.Start, item.End));
            var move = NewMovement(d, line, part, item.RootId);
            move.FromId = item.OwnerId;
            move.PriorAcquisitionId = item.AcquisitionId;
            move.PriorReceived = item.Received;
            move.PriorUnitCost = item.UnitCost;
            move.OriginalUnitCost = item.OriginalUnitCost;
            move.CommissionUnit = item.CommissionUnit;
            move.OriginalCommissionUnit = item.OriginalCommissionUnit;
            move.TransactionUnit = unit;
            var acquisition = item.AcquisitionId;
            var received = item.Received;
            var cost = item.UnitCost;
            var previous = refs?.GetValueOrDefault(item.LastMovementId);
            switch (d.Kind)
            {
                case DocumentKind.Sale:
                    move.SaleSign = 1;
                    move.SalePartnerId = d.PartnerId;
                    move.CommissionExpenseUnit = Math.Max(0, unit - Money.Unit(line.Face, line.CompensationRate ?? line.Rate));
                    break;
                case DocumentKind.TransferOut:
                    move.ToId = d.ToCompanyId;
                    move.Internal = true;
                    move.SaleSign = 1;
                    (acquisition, received, cost) = (d.LinkedId!.Value, d.Date, unit);
                    break;
                case DocumentKind.CustomerReturn:
                case DocumentKind.Reversal:
                    move.ToId = previous!.FromId;
                    move.SaleSign = -previous.SaleSign;
                    move.SalePartnerId = previous.SalePartnerId;
                    move.Internal = previous.Internal;
                    move.Rate = previous.Rate;
                    move.TransactionUnit = previous.TransactionUnit;
                    move.CommissionUnit = previous.CommissionUnit;
                    move.OriginalCommissionUnit = previous.OriginalCommissionUnit;
                    move.CommissionExpenseUnit = previous.CommissionExpenseUnit;
                    if (move.SaleSign != 0) move.PriorUnitCost = previous.PriorUnitCost;
                    if (previous.PriorAcquisitionId != 0)
                        (acquisition, received, cost) = (previous.PriorAcquisitionId, previous.PriorReceived, previous.PriorUnitCost);
                    break;
                case DocumentKind.SupplierReturn:
                    move.TransactionUnit = item.OriginalUnitCost;
                    move.Rate = (1 - item.OriginalUnitCost / line.Face) * 100;
                    move.CommissionUnit = previous?.CommissionUnit ?? 0;
                    break;
            }
            move.FromStockUnit = item.UnitCost;
            move.ToStockUnit = cost;
            db.Movements.Add(move);
            operations.Add((item, part, move, acquisition, received, cost));
        }
        await db.SaveChangesAsync();
        foreach (var (item, part, move, acquisition, received, cost) in operations)
        {
            var remainder = new SerialRange(item.Start, item.End).Remainder(part).Select(x => Copy(item, x)).ToList();
            var updated = Copy(item, part);
            updated.OwnerId = move.ToId;
            updated.LastMovementId = move.Id;
            updated.AcquisitionId = acquisition;
            updated.Received = received;
            updated.AvailableFrom = d.Date;
            updated.UnitCost = cost;
            updated.CommissionUnit = d.Kind == DocumentKind.TransferOut ? 0 : move.CommissionUnit;
            var slices = remainder.Append(updated).OrderBy(x => x.Start, StringComparer.Ordinal).ToList();
            slices[0].Id = item.Id;
            db.Entry(item).CurrentValues.SetValues(slices[0]);
            db.Ranges.AddRange(slices.Skip(1));
        }
        line.Amount = Money.Round(operations.Sum(x => x.Part.Quantity * x.Move.TransactionUnit));
        var commissionSign = operations.FirstOrDefault().Move?.SaleSign ?? 0;
        if (commissionSign == 0)
        {
            commissionSign = d.Kind == DocumentKind.SupplierReturn ? -1 : 1;
            if (d.Kind == DocumentKind.Reversal)
                commissionSign = await db.Documents.Where(x => x.Id == d.OriginalId).Select(x => x.Kind).SingleAsync() == DocumentKind.SupplierReturn ? 1 : -1;
        }
        line.CommissionIncome = Money.Round(operations.Sum(x => x.Part.Quantity * x.Move.CommissionUnit) * commissionSign);
        line.CommissionExpense = Money.Round(operations.Sum(x => x.Part.Quantity * x.Move.CommissionExpenseUnit) * commissionSign);
        if (d.Kind is DocumentKind.CustomerReturn or DocumentKind.SupplierReturn or DocumentKind.Reversal)
            line.Rate = decimal.Round(operations.Sum(x => x.Part.Quantity * x.Move.Rate) / line.Quantity, 4);
        await db.SaveChangesAsync();
    }

    private static CardRange Copy(CardRange item, SerialRange range) => new()
    {
        CarrierId = item.CarrierId, ProductId = item.ProductId, RootId = item.RootId, Width = range.Width,
        Start = range.Start, End = range.End, Quantity = range.Quantity, OwnerId = item.OwnerId,
        LastMovementId = item.LastMovementId, AcquisitionId = item.AcquisitionId, Received = item.Received, AvailableFrom = item.AvailableFrom,
        OriginalUnitCost = item.OriginalUnitCost, UnitCost = item.UnitCost,
        CommissionUnit = item.CommissionUnit, OriginalCommissionUnit = item.OriginalCommissionUnit
    };
    private static Movement NewMovement(Document d, DocumentLine line, SerialRange range, int root) => new()
    {
        DocumentId = d.Id, RootId = root, ProductId = line.ProductId, CarrierId = line.Product.CarrierId,
        Width = range.Width, Start = range.Start, End = range.End, Quantity = range.Quantity, Face = line.Face, Rate = line.Rate
    };
}








