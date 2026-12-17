using System.IO.Compression;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

[Authorize]
public class DocumentsController(CardDb db, Access access, Ledger ledger, Exports exports, SaleStock saleStock) : Controller
{
    public async Task<IActionResult> Index(DocumentKind kind = DocumentKind.Receipt, int? company = null, int page = 1, string? search = null,
        string status = "all", int? partner = null, DateOnly? from = null, DateOnly? to = null, string sort = "date_desc")
    {
        if (!ModelState.IsValid || !Enum.IsDefined(kind) || status is not ("all" or "draft" or "confirmed") || from > to ||
            sort is not ("date_desc" or "date_asc" or "face_desc" or "face_asc" or "number_asc" or "number_desc"))
            return BadRequest("Kiểm tra trạng thái và khoảng ngày lọc chứng từ.");
        var scope = await access.Scope(Perm.Document(kind, "view"), company);
        var kinds = kind switch
        {
            DocumentKind.TransferOut => new[] { kind, DocumentKind.TransferIn },
            DocumentKind.CustomerReturn => new[] { kind, DocumentKind.SupplierReturn, DocumentKind.Reversal },
            _ => [kind]
        };
        var query = db.Documents.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && kinds.Contains(x.Kind));
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.Number.Contains(search) || x.Partner!.Name.Contains(search));
        if (status == "draft") query = query.Where(x => x.ConfirmedAt == null);
        if (status == "confirmed") query = query.Where(x => x.ConfirmedAt != null);
        if (partner is > 0) query = query.Where(x => x.PartnerId == partner);
        if (from.HasValue) query = query.Where(x => x.Date >= from.Value);
        if (to.HasValue) query = query.Where(x => x.Date <= to.Value);
        page = Math.Clamp(page, 1, 100_000);
        var ordered = sort switch {
            "date_asc" => query.OrderBy(x => x.Date).ThenBy(x => x.Id),
            "face_desc" => query.OrderByDescending(x => x.Lines.Sum(l => l.Quantity * (decimal)l.Face)).ThenByDescending(x => x.Date).ThenByDescending(x => x.Id),
            "face_asc" => query.OrderBy(x => x.Lines.Sum(l => l.Quantity * (decimal)l.Face)).ThenBy(x => x.Date).ThenBy(x => x.Id),
            "number_asc" => query.OrderBy(x => x.Number).ThenBy(x => x.Id),
            "number_desc" => query.OrderByDescending(x => x.Number).ThenByDescending(x => x.Id),
            _ => query.OrderByDescending(x => x.Date).ThenByDescending(x => x.Id)
        };
        var rows = await ordered.Skip((page - 1) * 30).Take(31)
            .Select(x => new DocumentListRow(x.Id, x.Kind, x.Number, x.Date, x.CompanyId, x.Company.Name, x.Partner!.Name,
                x.Lines.Sum(y => y.Quantity), x.Lines.Sum(y => y.Quantity * (decimal)y.Face), x.Lines.Sum(y => y.Amount),
                x.ConfirmedAt != null, x.CreatedBy,
                x.Kind == DocumentKind.Sale || x.Kind == DocumentKind.CustomerReturn || x.Kind == DocumentKind.Reversal &&
                    (x.Original!.Kind == DocumentKind.Sale || x.Original.Kind == DocumentKind.CustomerReturn)
                    ? x.Lines.Sum(y => y.CommissionExpense) : x.Lines.Sum(y => y.CommissionIncome))).ToListAsync();
        ViewBag.Kind = kind;
        ViewBag.Page = page;
        ViewBag.More = rows.Count == 31;
        ViewBag.Search = search;
        ViewBag.Company = company;
        ViewBag.Status = status; ViewBag.Partner = partner; ViewBag.From = from; ViewBag.To = to; ViewBag.Sort = sort;
        var companies = await access.Companies(Perm.Document(kind, "view"));
        ViewBag.Companies = await db.Companies.AsNoTracking().Where(x => companies.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        var partnerKind = kind is DocumentKind.Receipt or DocumentKind.SupplierReturn ? PartnerKind.Supplier :
            kind is DocumentKind.Sale or DocumentKind.CustomerReturn ? PartnerKind.Customer : PartnerKind.Both;
        ViewBag.Partners = await db.Partners.AsNoTracking().Where(x => (x.CardScope & PartnerCardScope.Paper) != 0 && (x.Kind & partnerKind) != 0)
            .OrderBy(x => x.Name).ToListAsync();
        ViewBag.Cost = await access.Companies("cost");
        ViewBag.Create = await access.Any(Perm.Document(kind, "create"));
        return View(rows.Take(30).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id = 0, DocumentKind kind = DocumentKind.Receipt, int? company = null, int? original = null)
    {
        if (!Enum.IsDefined(kind) || kind == DocumentKind.TransferIn && id == 0) return NotFound();
        var input = new DocumentInput { Kind = kind, Date = Ledger.Today, CompanyId = company ?? 0, OriginalId = original };
        if (id != 0)
        {
            var d = await db.Documents.AsNoTracking().Include(x => x.Lines).Include(x => x.DiscountReconciliation)
                .SingleOrDefaultAsync(x => x.Id == id);
            if (d == null) return NotFound();
            if (d.ConfirmedAt != null && d.Kind is not (DocumentKind.Receipt or DocumentKind.Sale)) return RedirectToAction(nameof(Detail), new { id });
            if (!await access.Has(Perm.Document(d.Kind, "edit"), d.CompanyId)) return Forbid();
            input = new DocumentInput { PostedEdit = d.ConfirmedAt.HasValue, Id = id, Version = Convert.ToBase64String(d.Version), Kind = d.Kind, CompanyId = d.CompanyId,
                ToCompanyId = d.ToCompanyId, PartnerId = d.PartnerId, Date = d.Date, Number = d.Number, ExternalNumber = d.ExternalNumber,
                DeliveryAddress = d.DeliveryAddress, Reason = d.Reason, Note = d.Note, OriginalId = d.OriginalId,
                ReconcileDiscountSeparately = d.DiscountReconciliation != null,
                SaleDraft = d.SaleDraft,
                Rows = JsonSerializer.Serialize(d.Lines.Select(x => new LineInput(x.ProductId, x.Start, x.End,
                    d.ConfirmedAt.HasValue || x.RateOverride ? x.CompensationRate ?? x.Rate : null, d.ConfirmedAt.HasValue ? x.Rate : null)), Ledger.Json) };
            ViewBag.Attachment = d.AttachmentName;
        }
        else if (original is int source)
        {
            var d = await db.Documents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == source && x.ConfirmedAt != null);
            if (d == null) return NotFound();
            if (!await access.Has(Perm.Document(d.Kind, "view"), d.CompanyId)) return Forbid();
            input.CompanyId = d.CompanyId;
        }
        return await Editor(input);
    }

    private async Task<IActionResult> Editor(DocumentInput input)
    {
        var eligible = await access.Companies(Perm.Document(input.Kind, input.Id == 0 ? "create" : "edit"));
        if (eligible.Length == 0 && access.Admin && input.Id == 0)
        {
            TempData["Info"] = "Chưa có công ty. Thêm công ty đầu tiên để lập phiếu nhập hoặc xuất.";
            return RedirectToAction(nameof(CatalogController.Companies), "Catalog");
        }
        if (eligible.Length == 0 || input.Id != 0 && !eligible.Contains(input.CompanyId)) return Forbid();
        if (input.Id == 0 && !eligible.Contains(input.CompanyId)) input.CompanyId = eligible.Length == 1 ? eligible[0] : 0;
        ViewBag.Companies = await db.Companies.Where(x => eligible.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        var transfer = await access.Companies("transfer");
        ViewBag.Destinations = await db.Companies.Where(x => transfer.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        var flag = input.Kind == DocumentKind.Receipt ? PartnerKind.Supplier : PartnerKind.Customer;
        ViewBag.Partners = await db.Partners.Where(x => (x.Kind & flag) == flag && (x.CardScope & PartnerCardScope.Paper) != 0).OrderBy(x => x.Name).ToListAsync();
        var adjustment = input.Kind is DocumentKind.CustomerReturn or DocumentKind.SupplierReturn or DocumentKind.Reversal;
        int[] draftProducts = [];
        if (input.Kind is DocumentKind.Receipt or DocumentKind.Sale && input.SaleDraft != null)
        {
            try { draftProducts = Ledger.ReadSaleDraft(input.SaleDraft).Select(g => g.ProductId).Distinct().ToArray(); }
            catch (BusinessException) { }
        }
        ViewBag.Products = await db.Products.Include(x => x.Carrier)
            .Where(x => adjustment || x.Active && x.Carrier.Active && (x.ScopeCompanyId == null || x.ScopeCompanyId == input.CompanyId || input.CompanyId == 0) ||
                draftProducts.Contains(x.Id) ||
                input.Id != 0 && db.Lines.Any(line => line.DocumentId == input.Id && line.ProductId == x.Id))
            .OrderBy(x => x.Carrier.SortOrder).ThenBy(x => x.Carrier.Name).ThenBy(x => x.Face).ToListAsync();
        ViewBag.Confirm = await access.Companies(Perm.Document(input.Kind, "confirm"));
        ViewBag.QuickPartner = await access.Any("catalog");
        return View("Edit", input);
    }

    [HttpPost, RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Save(DocumentInput input, bool confirm)
    {
        if (ModelState.IsValid)
        {
            try { return RedirectToAction(nameof(Detail), new { id = await ledger.Save(input, confirm) }); }
            catch (BusinessException ex) { ModelState.AddModelError("", ex.Message); }
            catch (DbUpdateConcurrencyException) { ModelState.AddModelError("", "Phiếu đã thay đổi. Tải lại trang."); }
            catch (SqlException ex) when (ex.Number is 51000 or 1205) { ModelState.AddModelError("", "Kho đang bận. Vui lòng thử lại."); }
        }
        return await Editor(input);
    }

    [HttpPost]
    public async Task<IActionResult> Preview(DocumentInput input)
    {
        try { return ModelState.IsValid ? Json(await ledger.Preview(input)) : BadRequest(new { message = "Kiểm tra lại thông tin phiếu." }); }
        catch (BusinessException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost]
    public async Task<IActionResult> Confirm(int id, string version)
    {
        try { await ledger.ConfirmDraft(id, version); TempData["Success"] = "Đã xác nhận phiếu."; }
        catch (BusinessException ex) { TempData["Error"] = ex.Message; }
        catch (SqlException ex) when (ex.Number is 51000 or 1205) { TempData["Error"] = "Kho đang bận. Vui lòng thử lại."; }
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> ChangeDiscountReconciliation(int id, bool wasSeparate, bool separate)
    {
        if (!ModelState.IsValid) return BadRequest();
        try
        {
            await ledger.ChangeDiscountReconciliation(id, wasSeparate, separate);
            TempData["Success"] = "Đã lưu hình thức chiết khấu để đối soát.";
        }
        catch (BusinessException ex) { TempData["Error"] = ex.Message; }
        catch (SqlException ex) when (ex.Number is 51000 or 1205) { TempData["Error"] = "Kho đang bận. Vui lòng thử lại."; }
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, string version, DocumentKind kind)
    {
        try { await ledger.Delete(id, version); TempData["Success"] = "Đã xóa phiếu nháp."; }
        catch (BusinessException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Detail), new { id }); }
        return RedirectToAction(nameof(Index), new { kind });
    }

    [HttpGet]
    public async Task<IActionResult> Rate(int company, int? partner, int product, DocumentKind kind)
    {
        if (!await CanEnter(kind, company)) return Forbid();
        var configured = await db.Discounts.AsNoTracking().Where(x => x.CompanyId == company && x.ProductId == product &&
            x.Outgoing == (kind != DocumentKind.Receipt) && (x.PartnerId == null || x.PartnerId == partner))
            .OrderByDescending(x => x.PartnerId).FirstOrDefaultAsync();
        return Json(new { rate = configured?.BaseRate ?? configured?.Rate, baseRate = configured?.BaseRate, compensationRate = configured?.Rate });
    }

    [HttpGet]
    public async Task<IActionResult> Fifo(int company, int product, long quantity, DocumentKind kind)
    {
        if (kind is not (DocumentKind.Sale or DocumentKind.TransferOut) || !await CanEnter(kind, company)) return Forbid();
        if (quantity is < 1 or > 1_000_000_000_000L) return BadRequest(new { message = "Số lượng cần xuất không hợp lệ." });
        if (!await db.Products.AnyAsync(x => x.Id == product && x.Carrier.Active))
            return BadRequest(new { message = "Mệnh giá không còn được bật." });
        var stock = await db.Ranges.AsNoTracking().Where(x => x.OwnerId == company && x.ProductId == product)
            .OrderBy(x => x.Received).ThenBy(x => x.AcquisitionId).ThenBy(x => x.Start).Take(500).ToListAsync();
        var rows = new List<LineInput>();
        foreach (var item in stock)
        {
            var take = Math.Min(quantity, item.Quantity);
            var end = take == item.Quantity ? item.End :
                (System.Numerics.BigInteger.Parse(item.Start) + take - 1).ToString($"D{item.Width}");
            rows.Add(new LineInput(product, item.Start, end, null));
            quantity -= take;
            if (quantity == 0) return Json(rows);
        }
        return BadRequest(new { message = "Tồn kho không đủ hoặc số dải cần chọn vượt giới hạn một phiếu." });
    }

    private async Task<bool> CanEnter(DocumentKind kind, int company) => company > 0 &&
        (await access.Has(Perm.Document(kind, "create"), company) || await access.Has(Perm.Document(kind, "edit"), company));

    [HttpPost]
    public async Task<IActionResult> CheckSaleStock(int company, DateOnly date, string rows, int editingDocument = 0, string? version = null)
    {
        if (!await CanEnter(DocumentKind.Sale, company)) return Forbid();
        if (!ModelState.IsValid) return BadRequest(new { message = "Kiểm tra ngày xuất và dải sêri." });
        if (editingDocument > 0)
        {
            var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == editingDocument && x.CompanyId == company && x.Kind == DocumentKind.Sale && x.ConfirmedAt != null);
            if (document == null || !await access.Has("sale.edit", company) || !await access.Has("sale.confirm", company)) return Forbid();
            if (version != Convert.ToBase64String(document.Version)) return BadRequest(new { message = "Phiếu đã thay đổi. Tải lại trang." });
        }
        try { return Json(await saleStock.Check(company, date, Ledger.Parse(rows), editingDocument)); }
        catch (BusinessException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet]
    public async Task<IActionResult> SaleStockAvailable(int company, int product, DateOnly date)
    {
        if (!await CanEnter(DocumentKind.Sale, company)) return Forbid();
        if (!ModelState.IsValid) return BadRequest(new { message = "Ngày xuất không hợp lệ." });
        return Json(new { available = await saleStock.Available(company, product, date) });
    }

    [HttpGet]
    public async Task<IActionResult> BrowseSaleStock(int company, int product, DateOnly date, int? supplier,
        DateOnly? received, string? lot, int page = 1)
    {
        if (!await CanEnter(DocumentKind.Sale, company)) return Forbid();
        if (!ModelState.IsValid || lot?.Length > 50) return BadRequest(new { message = "Kiểm tra các bộ lọc tồn kho." });
        var costs = await access.Has("cost", company) ? await access.Companies("cost") : [];
        return Json(await saleStock.Browse(company, product, date, supplier, received, lot?.Trim(), page, costs));
    }

    [HttpPost]
    public async Task<IActionResult> SuggestSaleStock(int company, int product, DateOnly date, long quantity, string? reserved)
    {
        if (!await CanEnter(DocumentKind.Sale, company)) return Forbid();
        if (!ModelState.IsValid) return BadRequest(new { message = "Kiểm tra ngày xuất và số lượng." });
        try
        {
            var used = string.IsNullOrEmpty(reserved) || reserved == "[]" ? [] : Ledger.Parse(reserved)
                .Where(x => x.ProductId == product).Select(x => new SerialRange(x.Start, x.End)).ToArray();
            return Json(await saleStock.Suggest(company, product, date, quantity, used));
        }
        catch (BusinessException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost, RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Import(IFormFile? file, int company, DocumentKind kind)
    {
        if (!await CanEnter(kind, company)) return Forbid();
        if (file == null || file.Length is <= 0 or > 2_000_000 || !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Chọn tệp XLSX tối đa 2 MB." });
        try
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory);
            memory.Position = 0;
            using (var archive = new ZipArchive(memory, ZipArchiveMode.Read, true))
                if (archive.Entries.Count > 100 || archive.Entries.Sum(x => x.Length) > 20_000_000)
                    return BadRequest(new { message = "Tệp Excel vượt giới hạn dữ liệu." });
            memory.Position = 0;
            using var workbook = new XLWorkbook(memory);
            var sheet = workbook.Worksheet(1);
            var rows = sheet.RowsUsed().Skip(1).Take(501).ToList();
            if (rows.Count is < 1 or > 500) return BadRequest(new { message = "Tệp cần từ 1 đến 500 dòng." });
            var result = new List<LineInput>();
            var adjustment = kind is DocumentKind.CustomerReturn or DocumentKind.SupplierReturn;
            var products = await db.Products.Include(x => x.Carrier).AsNoTracking()
                .Where(x => adjustment || x.Carrier.Active).ToListAsync();
            foreach (var row in rows)
            {
                if (Enumerable.Range(1, 5).Any(i => row.Cell(i).HasFormula))
                    return BadRequest(new { message = $"Dòng {row.RowNumber()}: dùng giá trị tĩnh trong 5 cột dữ liệu." });
                if (!Money.TryParseFace(row.Cell(2).GetString(), out var face))
                    return BadRequest(new { message = $"Dòng {row.RowNumber()}: mệnh giá không hợp lệ." });
                var name = row.Cell(1).GetString().Trim();
                var product = products.SingleOrDefault(x => x.Face == face && string.Equals(x.Carrier.Name, name, StringComparison.OrdinalIgnoreCase));
                if (product == null || row.Cell(3).DataType != XLDataType.Text || row.Cell(4).DataType != XLDataType.Text)
                    return BadRequest(new { message = $"Dòng {row.RowNumber()}: kiểm tra nhà mạng, mệnh giá và định dạng văn bản cho hai cột sêri." });
                decimal? rate = null;
                if (!row.Cell(5).IsEmpty())
                {
                    if (!decimal.TryParse(row.Cell(5).GetString().Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint,
                        System.Globalization.CultureInfo.InvariantCulture, out var value) || !Money.ValidRate(value))
                        return BadRequest(new { message = $"Dòng {row.RowNumber()}: chiết khấu không hợp lệ." });
                    rate = value;
                }
                var range = new SerialRange(row.Cell(3).GetString(), row.Cell(4).GetString());
                result.Add(new LineInput(product.Id, range.Start, range.End, rate));
            }
            return Json(result);
        }
        catch (BusinessException ex) { return BadRequest(new { message = ex.Message }); }
        catch (Exception ex) when (ex is not (OperationCanceledException or OutOfMemoryException))
        { return BadRequest(new { message = "Không đọc được tệp Excel. Kiểm tra lại định dạng XLSX." }); }
    }

    public async Task<IActionResult> Template(DocumentKind kind, int company)
    {
        if (!await CanEnter(kind, company)) return Forbid();
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Dải sêri");
        var headings = new[] { "Nhà mạng", "Mệnh giá", "Sêri đầu", "Sêri cuối", "CK (%)" };
        for (var i = 0; i < headings.Length; i++) sheet.Cell(1, i + 1).Value = headings[i];
        sheet.Columns(3, 4).Style.NumberFormat.Format = "@";
        sheet.Columns(1, 5).Width = 22;
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return File(output.ToArray(), Exports.ExcelType, "Mau-nhap-dai-seri.xlsx");
    }

    private Task<Document?> Load(int id) => db.Documents.AsNoTracking().Include(x => x.Company).Include(x => x.Partner)
        .Include(x => x.Original)
        .Include(x => x.DiscountReconciliation)
        .Include(x => x.Lines).ThenInclude(x => x.Product).ThenInclude(x => x.Carrier).SingleOrDefaultAsync(x => x.Id == id);

    public async Task<IActionResult> Detail(int id)
    {
        var d = await Load(id);
        if (d == null) return NotFound();
        if (!await access.Has(Perm.Document(d.Kind, "view"), d.CompanyId)) return Forbid();
        ViewBag.Cost = await access.Has("cost", d.CompanyId);
        ViewBag.Profit = await access.Has("profit", d.CompanyId);
        ViewBag.Edit = await access.Has(Perm.Document(d.Kind, "edit"), d.CompanyId);
        ViewBag.Confirm = await access.Has(Perm.Document(d.Kind, "confirm"), d.CompanyId);
        ViewBag.Adjust = await access.Has("adjust", d.CompanyId);
        ViewBag.Changes = await db.DocumentChanges.AsNoTracking().Where(x => x.DocumentId == id && x.CompanyId == d.CompanyId).OrderByDescending(x => x.Id).Take(100).ToListAsync();
        ViewBag.Related = await db.Documents.AsNoTracking().Where(x => x.OriginalId == id).OrderByDescending(x => x.Id)
            .Select(x => new { x.Id, x.Number }).ToListAsync();
        var movementId = d.Kind == DocumentKind.TransferIn ? d.LinkedId : id;
        if ((bool)ViewBag.Cost || (bool)ViewBag.Profit)
            ViewBag.CostTotal = Money.Round(await db.Movements.Where(x => x.DocumentId == movementId)
                .SumAsync(x => x.Quantity * (d.Kind == DocumentKind.TransferIn ? x.TransactionUnit : x.PriorUnitCost)));
        return View(d);
    }

    public async Task<IActionResult> Attachment(int id)
    {
        var header = await db.Documents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id);
        if (header == null || header.AttachmentName == null) return NotFound();
        if (!await access.Has(Perm.Document(header.Kind, "view"), header.CompanyId) &&
            !await access.Has(Perm.Document(header.Kind, "edit"), header.CompanyId)) return Forbid();
        var file = await db.Attachments.FindAsync(id);
        return file == null ? NotFound() : File(file.Content, "application/octet-stream", header.AttachmentName);
    }

    public async Task<IActionResult> Export(int id, string format = "xlsx", bool handover = false)
    {
        var d = await Load(id);
        if (d == null) return NotFound();
        if (!await access.Has(Perm.Document(d.Kind, "view"), d.CompanyId)) return Forbid();
        if (handover)
        {
            if (d.Kind != DocumentKind.Sale || d.ConfirmedAt == null) return NotFound();
            ViewBag.DocumentId = d.Id;
            var document = HandoverDocument.From(d);
            var filename = $"BBBG_{d.Number}";
            return format switch
            {
                "xlsx" => File(exports.Excel(document), Exports.ExcelType, $"{filename}.xlsx"),
                "pdf" => File(exports.Pdf(document), "application/pdf", $"{filename}.pdf"),
                "print" => View("Print", document),
                _ => NotFound()
            };
        }
        var table = DocumentExport.Build(d, await access.Has("cost", d.CompanyId));
        return format switch
        {
            "xlsx" => File(exports.Excel(table), Exports.ExcelType, $"{d.Number}.xlsx"),
            "pdf" => File(exports.Pdf(table), "application/pdf", $"{d.Number}.pdf"),
            _ => NotFound()
        };
    }
}

public record DocumentListRow(int Id, DocumentKind Kind, string Number, DateOnly Date, int CompanyId, string Company,
    string? Partner, long Quantity, decimal Face, decimal Amount, bool Confirmed, string Actor, decimal Commission = 0);



