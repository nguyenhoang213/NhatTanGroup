using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;

namespace NhatTanCard.Controllers;

[Authorize]
public class InventoryController(CardDb db, Access access, Analytics analytics, Exports exports) : Controller
{
    public async Task<IActionResult> Index(int? company, int? carrier, int? product, int? supplier, int? lot,
        string? search, bool low = false, int page = 1, bool excel = false)
    {
        if (!await access.Any("stock")) return Forbid();
        var scope = await access.Scope("stock", company);
        var canCost = scope.Length > 0 && scope.All((await access.Companies("cost")).Contains);
        var rows = await analytics.Inventory(scope, company, carrier, product, supplier, lot, activeOnly: true);
        if (!string.IsNullOrWhiteSpace(search)) rows = rows.Where(x => x.Carrier.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ||
            x.Face.ToString().Contains(search.Trim(), StringComparison.Ordinal)).ToList();
        if (low) rows = rows.Where(x => x.Quantity <= x.Threshold).ToList();
        if (excel)
        {
            string[] headings = ["Nhà mạng", "Mệnh giá", "Tổng nhập", "Tổng xuất", "Tồn kho", "Tổng mệnh giá", "Lô tồn lâu nhất"];
            var table = new ExportTable("TỒN KHO", canCost ? [.. headings, "Giá vốn tồn"] : headings, rows.Select(x =>
            {
                string[] cells = [x.Carrier, N(x.Face), N(x.In), N(x.Out), N(x.Quantity), N(x.Quantity * (decimal)x.Face), x.Oldest?.ToString("dd/MM/yyyy") ?? ""];
                return new ExportRow(canCost ? [.. cells, N(x.Value)] : cells);
            }).ToList());
            return File(exports.Excel(table), Exports.ExcelType, "Ton-kho.xlsx");
        }
        ViewBag.Products = await db.Products.Include(x => x.Carrier).Where(x => x.Carrier.Active)
            .OrderBy(x => x.Carrier.SortOrder).ThenBy(x => x.Carrier.Name).ThenBy(x => x.Face).ToListAsync();
        ViewBag.Carriers = await db.Carriers.Where(x => x.Active).OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync();
        ViewBag.Suppliers = await db.Partners.Where(x => (x.Kind & PartnerKind.Supplier) != 0).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Company = company; ViewBag.Cost = canCost; ViewBag.Carrier = carrier; ViewBag.Product = product;
        ViewBag.Supplier = supplier; ViewBag.Lot = lot; ViewBag.Search = search; ViewBag.Low = low;
        page = Math.Clamp(page, 1, 100_000);
        ViewBag.Page = page; ViewBag.More = rows.Count > page * 30;
        return View(rows.Skip((page - 1) * 30).Take(30).ToList());
    }

    public async Task<IActionResult> Ranges(int product, int? company, int? supplier, int? lot, int page = 1)
    {
        if (!await access.Any("stock")) return Forbid();
        var scope = await access.Scope("stock", company);
        page = Math.Clamp(page, 1, 100_000);
        var rows = await analytics.Stock(scope, null, product, supplier, lot).OrderBy(x => x.Received).ThenBy(x => x.Id)
            .Skip((page - 1) * 30).Take(31).Select(x => new StockRange(x.Start, x.End, x.Quantity, x.RootId, x.Root.Number,
                x.Root.Partner!.Name, x.Root.Date, x.Received, x.AcquisitionId, x.OwnerId!.Value, x.OriginalUnitCost, x.UnitCost)).ToListAsync();
        ViewBag.Companies = await db.Companies.Where(x => scope.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        ViewBag.Cost = await access.Companies("cost");
        ViewBag.Root = await access.Companies("receipt.view");
        ViewBag.Company = company; ViewBag.Product = product; ViewBag.Supplier = supplier; ViewBag.Lot = lot;
        ViewBag.Page = page; ViewBag.More = rows.Count > 30;
        return View(rows.Take(30).ToList());
    }

    public async Task<IActionResult> Serial(string? start, string? end, int? company, int? carrier, int page = 1)
    {
        if (!await access.Any("serial")) return Forbid();
        var scope = await access.Scope("serial", company);
        ViewBag.Carriers = await db.Carriers.OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync();
        ViewBag.Start = start; ViewBag.End = end; ViewBag.Company = company; ViewBag.Carrier = carrier;
        page = Math.Clamp(page, 1, 100_000);
        ViewBag.Page = page;
        ViewBag.More = false;
        if (string.IsNullOrWhiteSpace(start)) return View(new List<SerialEvent>());
        SerialRange range;
        try { range = new(start, string.IsNullOrWhiteSpace(end) ? start : end); }
        catch (BusinessException e) { ViewBag.Error = e.Message; return View(new List<SerialEvent>()); }
        var query = db.Movements.AsNoTracking().Where(x => x.Width == range.Width &&
            x.Start.CompareTo(range.End) <= 0 && x.End.CompareTo(range.Start) >= 0 &&
            (scope.Contains(x.Document.CompanyId) || x.ToId.HasValue && scope.Contains(x.ToId.Value) ||
                x.FromId.HasValue && scope.Contains(x.FromId.Value)));
        if (carrier is > 0) query = query.Where(x => x.CarrierId == carrier);
        var history = await query.OrderByDescending(x => x.Id).Skip((page - 1) * 30).Take(31)
            .Select(x => new SerialEvent(x.DocumentId, x.Document.Number, x.Document.Kind, x.Document.Date,
                x.Document.CompanyId, x.FromId, x.ToId, x.Product.Carrier.Name, x.Face, x.Start, x.End,
                x.Root.Number, x.Root.Date, x.Root.Partner!.Name, x.Document.Partner!.Name, x.Document.LinkedId)).ToListAsync();
        var locations = await db.Ranges.AsNoTracking().Where(x => x.Width == range.Width &&
            x.Start.CompareTo(range.End) <= 0 && x.End.CompareTo(range.Start) >= 0 &&
            (carrier == null || carrier == 0 || x.CarrierId == carrier) &&
            (x.OwnerId.HasValue && scope.Contains(x.OwnerId.Value) || query.Any(m => m.Id == x.LastMovementId)))
            .OrderBy(x => x.CarrierId).ThenBy(x => x.Start).Take(300)
            .Select(x => new SerialLocation(x.Start, x.End, x.OwnerId, x.CarrierId,
                db.Carriers.Where(c => c.Id == x.CarrierId).Select(c => c.Name).First(), x.LastMovementId)).ToListAsync();
        ViewBag.Locations = locations.Select(x =>
        {
            var part = range.Intersect(new(x.Start, x.End));
            return x with { Start = part.Start, End = part.End };
        }).ToList();
        ViewBag.CompanyNames = await db.Companies.Where(x => scope.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        var allowed = new Dictionary<DocumentKind, int[]>();
        foreach (var kind in Enum.GetValues<DocumentKind>()) allowed[kind] = await access.Companies(Perm.Document(kind, "view"));
        ViewBag.Links = allowed;
        ViewBag.More = history.Count > 30;
        return View(history.Take(30).Select(x =>
        {
            var part = range.Intersect(new(x.Start, x.End));
            return x with { Start = part.Start, End = part.End, Partner = scope.Contains(x.CompanyId) ? x.Partner : null };
        }).ToList());
    }

    private static string N(decimal value) => DocumentExport.N(value);
}
public record StockRange(string Start, string End, long Quantity, int RootId, string RootNumber, string? Supplier,
    DateOnly RootDate, DateOnly Received, int Acquisition, int Owner, decimal OriginalUnit, decimal Unit);
public record SerialLocation(string Start, string End, int? Owner, int CarrierId, string Carrier, int LastMovementId);
public record SerialEvent(int Id, string Number, DocumentKind Kind, DateOnly Date, int CompanyId, int? From, int? To,
    string Carrier, int Face, string Start, string End, string Root, DateOnly RootDate, string? Supplier, string? Partner, int? LinkedId);

