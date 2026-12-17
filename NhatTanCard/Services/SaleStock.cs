using System.Globalization;
using System.Linq.Expressions;
using System.Numerics;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Services;

public record SaleStockIssue(string Start, string End, string Reason);
public record SaleStockStatus(long Valid, long Invalid, List<SaleStockIssue> Issues);
public record SaleStockRow(int Id, string Start, string End, long Quantity, string Source, string Lot,
    DateOnly Received, decimal? Rate);
public record SaleStockPage(long Available, List<Option> Suppliers, List<SaleStockRow> Rows, bool More);

public class SaleStock(CardDb db)
{
    private sealed record Item(int Index, int ProductId, int CarrierId, SerialRange Range);
    private sealed record Slice(string Start, string End, int ProductId, int? OwnerId, DateOnly AvailableFrom, bool Sold);

    public async Task<SaleStockStatus[]> Check(int company, DateOnly date, IReadOnlyList<LineInput> lines, int editingDocument = 0)
    {
        var ids = lines.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Products.AsNoTracking().Where(x => ids.Contains(x.Id) && x.Carrier.Active && x.Active && (x.ScopeCompanyId == null || x.ScopeCompanyId == company))
            .ToDictionaryAsync(x => x.Id, x => x.CarrierId);
        var result = new SaleStockStatus[lines.Count];
        var items = new List<Item>();
        for (var i = 0; i < lines.Count; i++)
        {
            var row = lines[i];
            try
            {
                var range = new SerialRange(row.Start, row.End);
                if (products.TryGetValue(row.ProductId, out var carrier))
                    items.Add(new Item(i, row.ProductId, carrier, range));
                else result[i] = new(0, range.Quantity, [new(range.Start, range.End, "Sai loại thẻ hoặc loại thẻ đã tắt")]);
            }
            catch (BusinessException ex) { result[i] = new(0, 0, [new(row.Start, row.End, ex.Message)]); }
        }

        foreach (var group in items.GroupBy(x => (x.CarrierId, x.Range.Width)))
        {
            var requests = group.OrderBy(x => x.Range.Start, StringComparer.Ordinal).ToArray();
            // Batch independent indexed intervals, without querying the gaps between them.
            foreach (var batch in Windows(requests).Chunk(32))
            {
                var bounds = batch.Select(window => (window[0].Range.Start, window.Select(x => x.Range.End).Max(StringComparer.Ordinal)!)).ToArray();
                var stock = await Within(db.Ranges.AsNoTracking().Where(x => x.CarrierId == group.Key.CarrierId &&
                        x.Width == group.Key.Width), bounds)
                    .OrderBy(x => x.Start).Select(x => new Slice(x.Start, x.End, x.ProductId,
                        editingDocument > 0 && x.OwnerId == null && db.Movements.Any(m => m.Id == x.LastMovementId && m.DocumentId == editingDocument && m.Document.CompanyId == company && m.SaleSign == 1 && !m.Internal) ? company : x.OwnerId,
                        editingDocument > 0 && x.OwnerId == null ? db.Movements.Where(m => m.Id == x.LastMovementId && m.DocumentId == editingDocument && m.Document.CompanyId == company && m.SaleSign == 1 && !m.Internal).Select(m => (DateOnly?)m.PriorReceived).FirstOrDefault() ?? x.AvailableFrom : x.AvailableFrom,
                        x.OwnerId == null && db.Movements.Any(m => m.Id == x.LastMovementId && m.SaleSign > 0 && !m.Internal)))
                    .ToListAsync();
                List<Slice>? other = null;
                foreach (var item in batch.SelectMany(x => x))
                {
                    var issues = new List<SaleStockIssue>();
                    foreach (var (part, found) in Cover(item.Range, stock))
                    {
                        if (found == null)
                        {
                            other ??= await Within(db.Ranges.AsNoTracking().Where(x => x.OwnerId == company &&
                                    x.Width == group.Key.Width && x.CarrierId != group.Key.CarrierId), bounds)
                                .OrderBy(x => x.Start)
                                .Select(x => new Slice(x.Start, x.End, x.ProductId, x.OwnerId, x.AvailableFrom, false)).ToListAsync();
                            foreach (var (gap, different) in Cover(part, other))
                                issues.Add(new(gap.Start, gap.End, different == null ? "Chưa nhập kho" : "Sai loại thẻ"));
                            continue;
                        }
                        var reason = found.ProductId != item.ProductId ? "Sai loại thẻ" :
                            found.OwnerId == null ? found.Sold ? "Đã xuất" : "Không đủ tồn kho" :
                            found.OwnerId != company ? "Thuộc công ty khác" :
                            found.AvailableFrom > date ? "Chưa nhập kho tại ngày xuất" : null;
                        if (reason != null) issues.Add(new(part.Start, part.End, reason));
                    }
                    foreach (var duplicate in requests.Where(x => x.Index != item.Index && Touches(item.Range, x.Range)))
                    {
                        var part = item.Range.Intersect(duplicate.Range);
                        issues.Add(new(part.Start, part.End, "Trùng dải sêri"));
                    }
                    var invalid = CountUnion(issues);
                    result[item.Index] = new(item.Range.Quantity - invalid, invalid, issues.Distinct().ToList());
                }
            }
        }
        return result;
    }

    private static IQueryable<CardRange> Within(IQueryable<CardRange> query, IEnumerable<(string Start, string End)> bounds)
    {
        var parameter = Expression.Parameter(typeof(CardRange), "stock");
        Expression? combined = null;
        foreach (var (start, end) in bounds)
        {
            Expression<Func<CardRange, bool>> clause = stock => stock.Start.CompareTo(end) <= 0 && stock.End.CompareTo(start) >= 0;
            var invoked = Expression.Invoke(clause, parameter);
            combined = combined == null ? invoked : Expression.OrElse(combined, invoked);
        }
        return query.Where(Expression.Lambda<Func<CardRange, bool>>(combined!, parameter));
    }

    private static IEnumerable<List<Item>> Windows(IEnumerable<Item> items)
    {
        var window = new List<Item>();
        var end = "";
        foreach (var item in items)
        {
            if (window.Count > 0 && SerialRange.Compare(item.Range.Start, end) > 0)
            {
                yield return window;
                window = [];
                end = "";
            }
            window.Add(item);
            if (SerialRange.Compare(item.Range.End, end) > 0) end = item.Range.End;
        }
        if (window.Count > 0) yield return window;
    }

    private static IEnumerable<(SerialRange Range, Slice? Source)> Cover(SerialRange range, IEnumerable<Slice> stocks)
    {
        var cursor = range.Start;
        foreach (var stock in stocks)
        {
            if (SerialRange.Compare(stock.End, cursor) < 0) continue;
            if (SerialRange.Compare(stock.Start, range.End) > 0) break;
            if (SerialRange.Compare(stock.Start, cursor) > 0)
                yield return (new SerialRange(cursor, SerialRange.Step(stock.Start, -1)), null);
            var part = new SerialRange(cursor, range.End).Intersect(new SerialRange(stock.Start, stock.End));
            yield return (part, stock);
            if (part.End == range.End) yield break;
            cursor = SerialRange.Step(part.End, 1);
        }
        yield return (new SerialRange(cursor, range.End), null);
    }

    private static bool Touches(SerialRange a, SerialRange b) =>
        a.Width == b.Width && SerialRange.Compare(a.Start, b.End) <= 0 && SerialRange.Compare(b.Start, a.End) <= 0;

    private static long CountUnion(IEnumerable<SaleStockIssue> issues)
    {
        long total = 0;
        var end = "";
        foreach (var issue in issues.OrderBy(x => x.Start, StringComparer.Ordinal))
        {
            if (SerialRange.Compare(issue.End, end) <= 0) continue;
            var start = SerialRange.Compare(issue.Start, end) > 0 ? issue.Start : SerialRange.Step(end, 1);
            total += new SerialRange(start, issue.End).Quantity;
            end = issue.End;
        }
        return total;
    }

    private IQueryable<CardRange> Stock(int company, int product, DateOnly date) =>
        db.Ranges.AsNoTracking().Where(x => x.OwnerId == company && x.ProductId == product &&
            x.AvailableFrom <= date && db.Products.Any(p => p.Id == product && p.Carrier.Active && p.Active && (p.ScopeCompanyId == null || p.ScopeCompanyId == company)));

    public Task<long> Available(int company, int product, DateOnly date) => Stock(company, product, date).SumAsync(x => x.Quantity);

    public async Task<SaleStockPage> Browse(int company, int product, DateOnly date, int? supplier,
        DateOnly? received, string? lot, int page, int[] costScope)
    {
        var stock = Stock(company, product, date);
        var available = await stock.SumAsync(x => x.Quantity);
        var suppliers = await stock.Where(x => x.Root.PartnerId != null)
            .Select(x => new { Id = x.Root.PartnerId!.Value, x.Root.Partner!.Name }).Distinct().OrderBy(x => x.Name).ToListAsync();
        if (supplier is > 0) stock = stock.Where(x => x.Root.PartnerId == supplier);
        if (received.HasValue) stock = stock.Where(x => x.Received == received.Value);
        if (!string.IsNullOrWhiteSpace(lot)) stock = stock.Where(x => x.Root.Number.Contains(lot));
        var rows = await stock.OrderBy(x => x.Received).ThenBy(x => x.AcquisitionId).ThenBy(x => x.Start)
            .Skip((Math.Clamp(page, 1, 100_000) - 1) * 25).Take(26)
            .Select(x => new
            {
                x.Id, x.Start, x.End, x.Quantity, x.Received, x.Root.Number, Source = x.Root.Partner!.Name,
                Rate = costScope.Contains(x.Root.CompanyId) ? (decimal?)db.Movements
                    .Where(m => m.DocumentId == x.RootId && m.ProductId == x.ProductId &&
                        m.Start.CompareTo(x.Start) <= 0 && m.End.CompareTo(x.End) >= 0)
                    .OrderBy(m => m.Id).Select(m => (decimal?)m.Rate).FirstOrDefault() : null
            }).ToListAsync();
        return new SaleStockPage(available, suppliers.Select(x => new Option(x.Id, x.Name)).ToList(), rows.Take(25).Select(x => new SaleStockRow(
            x.Id, x.Start, x.End, x.Quantity, x.Source ?? "", x.Number, x.Received, x.Rate)).ToList(), rows.Count > 25);
    }

    public async Task<List<LineInput>> Suggest(int company, int product, DateOnly date, long quantity, IReadOnlyList<SerialRange> reserved)
    {
        var stock = Stock(company, product, date).OrderBy(x => x.Received).ThenBy(x => x.AcquisitionId).ThenBy(x => x.Start);
        var result = new List<LineInput>();
        if (quantity is < 1 or > 1_000_000_000_000L) throw new BusinessException("Nhập số lượng cần xuất hợp lệ.");
        for (var offset = 0; result.Count < 500; offset += 100)
        {
            var page = await stock.Skip(offset).Take(100).ToListAsync();
            foreach (var row in page)
            {
                var parts = new List<SerialRange> { new(row.Start, row.End) };
                foreach (var used in reserved)
                    parts = parts.SelectMany(part => Touches(part, used) ? part.Remainder(part.Intersect(used)) : [part]).ToList();
                foreach (var part in parts)
                {
                    if (result.Count >= 500) throw new BusinessException("Số dải cần chọn vượt giới hạn một phiếu.");
                    var take = Math.Min(quantity, part.Quantity);
                    var end = (BigInteger.Parse(part.Start, CultureInfo.InvariantCulture) + take - 1)
                        .ToString($"D{part.Width}", CultureInfo.InvariantCulture);
                    result.Add(new LineInput(product, part.Start, end, null));
                    quantity -= take;
                    if (quantity == 0) return result;
                }
            }
            if (page.Count < 100) break;
        }
        throw new BusinessException("Không đủ tồn kho khả dụng sau khi trừ các dải đã chọn trên phiếu.");
    }
}
