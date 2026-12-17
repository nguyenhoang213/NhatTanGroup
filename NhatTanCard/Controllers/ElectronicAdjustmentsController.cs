using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

public partial class ElectronicCardsController
{
    public async Task<IActionResult> Adjustments(ElectronicFilter filter, string kind = "all")
    {
        if (!await access.Any("electronic.view")) return Forbid();
        if (!ModelState.IsValid || kind is not ("all" or "return" or "void")) return BadRequest("Bộ lọc không hợp lệ.");
        var scope = await access.Scope("electronic.view", filter.Company);
        var from = filter.From ?? new DateOnly(Ledger.Today.Year, Ledger.Today.Month, 1);
        var to = filter.To ?? Ledger.Today;
        try { ElectronicCommissions.CheckPeriod(from, to); }
        catch (BusinessException error) { return BadRequest(error.Message); }
        filter.From = from; filter.To = to; filter.Page = Math.Clamp(filter.Page, 1, 100000);
        ViewData["Company"] = filter.Company ?? 0;
        var returns = db.ElectronicReturns.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Date >= from && x.Date <= to &&
            (filter.Partner == null || x.Original.PartnerId == filter.Partner) && (filter.Product == null || x.Original.ProductId == filter.Product));
        var cancelled = db.ElectronicDocuments.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Status == ElectronicDocumentStatus.Voided &&
            x.Date >= from && x.Date <= to && (filter.Partner == null || x.PartnerId == filter.Partner) &&
            (filter.Product == null || x.Lines.Any(l => l.ProductId == filter.Product)));
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var search = filter.Search.Trim();
            returns = returns.Where(x => x.Original.Document.Number.Contains(search) || x.Original.Partner.Name.Contains(search) || x.Reason.Contains(search));
            cancelled = cancelled.Where(x => x.Number.Contains(search) || (x.Partner != null && x.Partner.Name.Contains(search)) || x.VoidReason!.Contains(search));
        }
        var returnedRows = returns.Where(x => kind != "void").Select(x => new { x.Id, DocumentId = x.Original.DocumentId, Returned = true,
            x.Date, Number = x.Original.Document.Number, Company = x.Original.Document.Company.Name, Partner = x.Original.Partner.Name,
            x.Nominal, x.Amount, x.Reason, x.Voided, Outgoing = true });
        var voidRows = cancelled.Where(x => kind != "return").Select(x => new { x.Id, DocumentId = x.Id, Returned = false,
            x.Date, x.Number, Company = x.Company.Name, Partner = x.Partner == null ? "Chưa chọn đối tác" : x.Partner.Name, Nominal = x.Lines.Sum(l => l.Nominal),
            Amount = x.Outgoing ? x.Lines.Sum(l => l.Revenue) : x.Lines.Sum(l => l.Cost), Reason = x.VoidReason ?? "", Voided = true, x.Outgoing });
        var rows = await returnedRows.Concat(voidRows).OrderByDescending(x => x.Date).ThenByDescending(x => x.Returned).ThenByDescending(x => x.Id)
            .Skip((filter.Page - 1) * 30).Take(31).ToListAsync();
        var documentIds = rows.Select(x => x.DocumentId).Distinct().ToArray();
        var labels = await db.ElectronicTrades.AsNoTracking().Include(x => x.Product).Where(x => documentIds.Contains(x.DocumentId)).ToListAsync();
        return View(new ElectronicAdjustments { Filter = filter, Kind = kind, More = rows.Count > 30,
            Rows = rows.Take(30).Select(x => new ElectronicAdjustmentRow(x.Id, x.DocumentId, x.Returned, x.Date, x.Number, x.Company, x.Partner,
                string.Join("; ", labels.Where(l => l.DocumentId == x.DocumentId).Select(l => l.Product.Label).Distinct()), x.Nominal, x.Amount, x.Reason, x.Voided, x.Outgoing)).ToList(),
            Partners = await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId)).OrderBy(x => x.Name).ToListAsync(),
            Products = await db.ElectronicProducts.AsNoTracking().Where(x => scope.Contains(x.CompanyId)).OrderBy(x => x.Carrier).ThenBy(x => x.Face).ToListAsync() });
    }
}
