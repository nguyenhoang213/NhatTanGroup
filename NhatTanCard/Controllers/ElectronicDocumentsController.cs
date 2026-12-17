using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

public partial class ElectronicCardsController
{
    public async Task<IActionResult> Wallet(int company, int partner, bool outgoing, DateOnly? from, DateOnly? to, int page = 1)
    {
        try { return View(await cards.History(company, partner, outgoing, from ?? new DateOnly(2000, 1, 1), to ?? Ledger.Today, page)); }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }

    [HttpPost]
    public async Task<IActionResult> Return(int originalId, DateOnly date, long quantity, decimal nominal, string reason, Guid requestKey)
    {
        var original = await db.ElectronicTrades.AsNoTracking().SingleOrDefaultAsync(x => x.Id == originalId);
        if (original == null) return NotFound();
        await cards.Require(original.CompanyId);
        if (!ModelState.IsValid) return BadRequest("Kiểm tra dữ liệu trả/giảm.");
        try { await cards.Return(originalId, date, quantity, nominal, reason, requestKey); TempData["Success"] = "Đã ghi nhận trả/giảm và hoàn số dư/giá vốn."; }
        catch (BusinessException e) { TempData["Error"] = e.Message; }
        return RedirectToAction(nameof(Detail), new { id = original.DocumentId });
    }

    [HttpPost]
    public async Task<IActionResult> CancelReturn(int id, string version, string reason)
    {
        var source = await db.ElectronicReturns.AsNoTracking().Where(x => x.Id == id).Select(x => new { x.CompanyId, x.Original.DocumentId }).SingleOrDefaultAsync();
        if (source == null) return NotFound();
        await cards.Require(source.CompanyId);
        try { await cards.CancelReturn(id, version, reason); TempData["Success"] = "Đã hủy khoản trả/giảm."; }
        catch (BusinessException e) { TempData["Error"] = e.Message; }
        return RedirectToAction(nameof(Detail), new { id = source.DocumentId });
    }
    [HttpPost]
    public Task<IActionResult> PriceActive(int company, int id, bool active) => Write(company, nameof(Prices), async () =>
    {
        var rate = await db.ElectronicRates.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == company)
            ?? throw new BusinessException("Không tìm thấy mức chiết khấu.");
        rate.Active = active;
        access.Log($"Điện tử: bảng giá #{id}, hoạt động = {active}", company);
        await db.SaveChangesAsync();
    });
    private async Task<ElectronicList> Listing(ElectronicFilter filter, string? month = null, bool all = false)
    {
        var scope = await access.Scope("electronic.view", filter.Company);
        var from = filter.From ?? new DateOnly(Ledger.Today.Year, Ledger.Today.Month, 1);
        var to = filter.To ?? Ledger.Today;
        if (month != null)
        {
            if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out from)) throw new BusinessException("Tháng không hợp lệ.");
            to = from.AddMonths(1).AddDays(-1);
        }
        if (from.Year < 2000 || to.Year > 2099 || from > to) throw new BusinessException("Khoảng thời gian không hợp lệ.");
        filter.From = from; filter.To = to; filter.Page = Math.Clamp(filter.Page, 1, 100_000);
        var query = db.ElectronicDocuments.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Outgoing == filter.Outgoing && x.Date >= from && x.Date <= to);
        if (filter.Partner is > 0) query = query.Where(x => x.PartnerId == filter.Partner);
        if (filter.Product is > 0) query = query.Where(x => x.Lines.Any(l => l.ProductId == filter.Product));
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var text = filter.Search.Trim();
            query = query.Where(x => x.Number.Contains(text) || x.Reference.Contains(text) || (x.Partner != null && x.Partner.Name.Contains(text)));
        }
        var totals = await query.Where(x => x.Status == ElectronicDocumentStatus.Posted).SelectMany(x => x.Lines)
            .GroupBy(x => 1).Select(g => new { Nominal = g.Sum(x => x.Nominal), Amount = g.Sum(x => filter.Outgoing ? x.Revenue : x.Cost) }).SingleOrDefaultAsync();
        var ordered = query.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id);
        var records = await (all ? ordered.Take(10001) : ordered.Skip((filter.Page - 1) * 30).Take(31))
            .Include(x => x.Company).Include(x => x.Partner).Include(x => x.Lines).ThenInclude(x => x.Product).ToListAsync();
        if (all && records.Count > 10000) throw new BusinessException("Chọn khoảng thời gian hẹp hơn để xuất tối đa 10.000 phiếu.");
        var exportScope = await access.Companies("electronic.export");
        return new ElectronicList { Filter = filter, More = !all && records.Count > 30,
            Rows = (all ? records : records.Take(30)).Select(x => new ElectronicDocumentRow(x.Id, x.Number, x.Date, x.CompanyId,
                x.Company.Name, x.Partner == null ? "Chưa chọn đối tác" : x.Partner.Name, string.Join("; ", x.Lines.Select(l => l.Product.Label).Distinct()),
                x.Lines.Sum(l => l.Nominal), x.Lines.Sum(l => x.Outgoing ? l.Revenue : l.Cost), x.Status)).ToList(),
            Nominal = totals?.Nominal ?? 0, Amount = totals?.Amount ?? 0,
            Create = scope.Any() && (await access.Companies("electronic.edit")).Intersect(scope).Any(),
            Export = scope.Length > 0 && scope.All(exportScope.Contains),
            Partners = await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId)).OrderBy(x => x.Name).ToListAsync(),
            Products = await db.ElectronicProducts.AsNoTracking().Where(x => scope.Contains(x.CompanyId)).OrderBy(x => x.Carrier).ThenBy(x => x.Face).ToListAsync() };
    }

    public async Task<IActionResult> Index(ElectronicFilter filter, string? month = null)
    {
        if (!await access.Any("electronic.view")) return Forbid();
        try { return View("Index", await Listing(filter, month)); }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }
    public Task<IActionResult> Sales(ElectronicFilter filter, string? month = null) { filter.Outgoing = true; return Index(filter, month); }

    public async Task<IActionResult> Edit(int id = 0, int? company = null, bool outgoing = false)
    {
        var input = new ElectronicDocumentInput { CompanyId = company ?? 0, Outgoing = outgoing };
        if (id > 0)
        {
            var document = await LoadDocument(id);
            if (document == null) return NotFound();
            await cards.Require(document.CompanyId, true);
            if (document.DirectGroupKey.HasValue) return RedirectToAction(nameof(Direct), new { id });
            if (document.Status == ElectronicDocumentStatus.Voided) return RedirectToAction(nameof(Detail), new { id });
            input = new ElectronicDocumentInput { PostedEdit = document.Status == ElectronicDocumentStatus.Posted, Id = id, CompanyId = document.CompanyId, PartnerId = document.PartnerId ?? 0,
                Outgoing = document.Outgoing, RequestKey = document.RequestKey, Date = document.Date, Reference = document.Reference,
                Note = document.Note, Version = Convert.ToBase64String(document.Version), Rows = document.DraftRows ?? JsonSerializer.Serialize(
                    document.Lines.Select(x => new ElectronicLineInput(x.ProductId, x.Quantity, x.Nominal, document.Status == ElectronicDocumentStatus.Posted || x.RateOverride ? x.Outgoing ? x.SellRate : x.BuyRate : null,
                        x.Outgoing && x.Product.Kind == ElectronicProductKind.Pincode && !x.Product.TrackStock && x.CostKnown ? x.Cost : null)), Ledger.Json) };
        }
        return await DocumentEditor(input);
    }

    private async Task<IActionResult> DocumentEditor(ElectronicDocumentInput input)
    {
        var scope = (await access.Companies("electronic.view")).Intersect(await access.Companies("electronic.edit")).ToArray();
        if (scope.Length == 0 || input.CompanyId > 0 && !scope.Contains(input.CompanyId)) return Forbid();
        if (!scope.Contains(input.CompanyId)) input.CompanyId = scope.First();
        ViewData["Company"] = input.CompanyId;
        ViewBag.Companies = await db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Partners = await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Active && (x.SharedPartner == null || (x.SharedPartner.CardScope & PartnerCardScope.Electronic) != 0)).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Products = await db.ElectronicProducts.AsNoTracking().Include(x => x.Network).Where(x => scope.Contains(x.CompanyId) && x.Active && (x.Network == null || x.Network.Active))
            .OrderBy(x => x.Carrier).ThenBy(x => x.Kind).ThenBy(x => x.Face).ToListAsync();
        ViewBag.Override = (await access.Companies("electronic.rate")).Intersect(scope).ToArray();
        ViewBag.Confirm = (await access.Companies("electronic.confirm")).Intersect(scope).ToArray();
        return View("Edit", input);
    }

    [HttpPost]
    public async Task<IActionResult> Save(ElectronicDocumentInput input, bool confirm)
    {
        if (!confirm && string.IsNullOrWhiteSpace(Request.Form["Date"])) { input.Date = Ledger.Today; ModelState.Remove("Date"); }
        if (!confirm && string.IsNullOrWhiteSpace(Request.Form["PartnerId"])) { input.PartnerId = 0; ModelState.Remove("PartnerId"); }
        if (ModelState.IsValid)
        {
            try { return RedirectToAction(nameof(Detail), new { id = await cards.SaveDocument(input, confirm) }); }
            catch (BusinessException e) { ModelState.AddModelError("", e.Message); }
            catch (DbUpdateConcurrencyException) { ModelState.AddModelError("", "Phiếu đã thay đổi. Tải lại trang."); }
            catch (DbUpdateException) { ModelState.AddModelError("", "Không lưu được phiếu do trùng mã hoặc dữ liệu đã thay đổi."); }
        }
        return await DocumentEditor(input);
    }

    [HttpPost]
    public async Task<IActionResult> Preview(ElectronicDocumentInput input)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Kiểm tra thông tin phiếu." });
        try { return Json(await cards.Preview(input)); }
        catch (BusinessException e) { return BadRequest(new { message = e.Message }); }
    }

    private Task<ElectronicDocument?> LoadDocument(int id) => db.ElectronicDocuments.AsNoTracking().Include(x => x.Company)
        .Include(x => x.Partner).Include(x => x.Lines).ThenInclude(x => x.Product).SingleOrDefaultAsync(x => x.Id == id);

    public async Task<IActionResult> Detail(int id)
    {
        var document = await LoadDocument(id);
        if (document == null) return NotFound();
        await cards.Require(document.CompanyId);
        ViewData["Company"] = document.CompanyId;
        ViewBag.Edit = await access.Has("electronic.edit", document.CompanyId);
        ViewBag.Confirm = await access.Has("electronic.confirm", document.CompanyId);
        ViewBag.Cancel = await access.Has("electronic.cancel", document.CompanyId);
        ViewBag.Export = await access.Has("electronic.export", document.CompanyId);
        ViewBag.Adjust = await access.Has("electronic.adjust", document.CompanyId);
        ViewBag.Returns = await db.ElectronicReturns.AsNoTracking().Where(x => x.Original.DocumentId == id && x.CompanyId == document.CompanyId).OrderByDescending(x => x.Id).ToListAsync();
        ViewBag.Changes = await db.ElectronicDocumentChanges.AsNoTracking().Where(x => x.DocumentId == id && x.CompanyId == document.CompanyId)
            .OrderByDescending(x => x.Id).Take(100).ToListAsync();
        ViewBag.DirectPair = document.DirectGroupKey.HasValue ? await db.ElectronicDocuments.AsNoTracking().Where(x => x.CompanyId == document.CompanyId && x.DirectGroupKey == document.DirectGroupKey && x.Id != document.Id).SingleOrDefaultAsync() : null;
        return View(document);
    }

    [HttpPost]
    public async Task<IActionResult> Confirm(int id, string version)
    {
        try { await cards.ConfirmDocument(id, version); TempData["Success"] = "Đã ghi sổ phiếu."; }
        catch (BusinessException e) { TempData["Error"] = e.Message; }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "Phiếu đã thay đổi. Tải lại trang."; }
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id, string version, string reason)
    {
        try { await cards.CancelDocument(id, version, reason); TempData["Success"] = "Đã hủy phiếu và hoàn nguyên nghiệp vụ."; }
        catch (BusinessException e) { TempData["Error"] = e.Message; }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "Phiếu đã thay đổi. Tải lại trang."; }
        return RedirectToAction(nameof(Detail), new { id });
    }

    public async Task<IActionResult> DocumentExcel(int id)
    {
        var document = await LoadDocument(id);
        if (document == null) return NotFound();
        await cards.Require(document.CompanyId);
        if (!await access.Has("electronic.export", document.CompanyId)) return Forbid();
        using var book = new XLWorkbook();
        var sheet = book.Worksheets.Add("Phiếu điện tử");
        Header(sheet, ["Sản phẩm", "Số lượng Pincode", "Tổng mệnh giá", "CK (%)", "Tiền CK", "Thành tiền"]);
        var row = 2;
        foreach (var line in document.Lines)
        {
            var amount = document.Outgoing ? line.Revenue : line.Cost;
            sheet.Cell(row, 1).Value = line.Product.Label;
            if (line.Product.Kind == ElectronicProductKind.Pincode) sheet.Cell(row, 2).Value = line.Quantity;
            sheet.Cell(row, 3).Value = line.Nominal; sheet.Cell(row, 4).Value = document.Outgoing ? line.SellRate : line.BuyRate;
            sheet.Cell(row, 5).Value = line.Nominal - amount; sheet.Cell(row, 6).Value = amount; row++;
        }
        sheet.Cell(row + 1, 1).Value = document.Number + " · " + document.Company.Name + " · " + (document.Partner?.Name ?? "Chưa chọn đối tác") + " · " + document.Date.ToString("dd/MM/yyyy");
        sheet.Cell(row + 2, 1).Value = "Trạng thái: " + document.Status;
        sheet.Columns(2, 6).Style.NumberFormat.Format = "#,##0.##";
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream(); book.SaveAs(stream);
        return File(stream.ToArray(), Exports.ExcelType, document.Number + ".xlsx");
    }

    public async Task<IActionResult> ListExcel(ElectronicFilter filter)
    {
        try
        {
            var model = await Listing(filter, all: true);
            if (!model.Export) return Forbid();
            using var book = new XLWorkbook(); var sheet = book.Worksheets.Add(filter.Outgoing ? "Xuất điện tử" : "Nhập điện tử");
            Header(sheet, ["Ngày", "Mã phiếu", "Công ty", "Đối tác", "Sản phẩm", "Mệnh giá", "Tiền CK", "Thành tiền", "Trạng thái"]);
            var row = 2;
            foreach (var item in model.Rows)
            {
                sheet.Cell(row, 1).Value = item.Date.ToDateTime(TimeOnly.MinValue); sheet.Cell(row, 2).Value = item.Number;
                sheet.Cell(row, 3).Value = item.Company; sheet.Cell(row, 4).Value = item.Partner; sheet.Cell(row, 5).Value = item.Products;
                sheet.Cell(row, 6).Value = item.Nominal; sheet.Cell(row, 7).Value = item.Nominal - item.Amount;
                sheet.Cell(row, 8).Value = item.Amount; sheet.Cell(row, 9).Value = item.Status.ToString(); row++;
            }
            sheet.Column(1).Style.DateFormat.Format = "dd/MM/yyyy"; sheet.Columns(6, 8).Style.NumberFormat.Format = "#,##0.##";
            sheet.SheetView.FreezeRows(1); sheet.RangeUsed()?.SetAutoFilter(); sheet.Columns().AdjustToContents(10, 55);
            using var stream = new MemoryStream(); book.SaveAs(stream); return File(stream.ToArray(), Exports.ExcelType, "Danh-sach-dien-tu.xlsx");
        }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }
}
