using System.Globalization;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

[Authorize]
public partial class ElectronicCardsController(CardDb db, Access access, ElectronicCards cards, ILedgerLock ledgerLock) : Controller
{
    private async Task<ElectronicPage> PageData(int? company, string? month)
    {
        var ids = await access.Companies("electronic.view");
        if (company is > 0 && !ids.Contains(company.Value)) throw new UnauthorizedAccessException();
        var companies = await db.Companies.AsNoTracking().Where(x => ids.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        var id = company is > 0 ? company.Value : companies.FirstOrDefault()?.Id ?? 0;
        ViewData["Company"] = id;
        var date = Ledger.Today;
        if (!string.IsNullOrWhiteSpace(month) && (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out date) || date.Year is < 2000 or > 2099))
            throw new BusinessException("Chọn tháng hợp lệ từ năm 2000 đến 2099.");
        var from = new DateOnly(date.Year, date.Month, 1);
        var page = new ElectronicPage { Company = id, Companies = companies, Month = from.ToString("yyyy-MM"), From = from,
            To = from.AddMonths(1), Edit = id > 0 && await access.Has("electronic.edit", id),
            Export = id > 0 && await access.Has("electronic.export", id) };
        if (id > 0)
        {
            page.SharedPartners = await db.Partners.AsNoTracking().Where(x => (x.CardScope & PartnerCardScope.Electronic) != 0).OrderBy(x => x.Name).ToListAsync();
            page.Carriers = await db.Carriers.AsNoTracking().Where(x => x.Active).OrderBy(x => x.SortOrder).ThenBy(x => x.Name).ToListAsync();
            page.Adjust = await access.Has("electronic.adjust", id);
            page.Partners = await db.ElectronicPartners.AsNoTracking().Where(x => x.CompanyId == id).OrderBy(x => x.Name).ToListAsync();
            page.Products = await db.ElectronicProducts.AsNoTracking().Where(x => x.CompanyId == id)
                .OrderBy(x => x.Carrier).ThenBy(x => x.Kind).ThenBy(x => x.Face).ToListAsync();
        }
        return page;
    }

    public async Task<IActionResult> Catalog(int? company)
    {
        if (!await access.Any("electronic.view")) return Forbid();
        var model = await PageData(company, null);
        if (model.Company > 0) model.CurrentBalances = (await cards.Report(model.Company, Ledger.Today, Ledger.Today.AddDays(1))).Balances;
        return View(model);
    }

    public async Task<IActionResult> Prices(int? company, string? month, int page = 1, int salesPage = 1, bool outgoing = false, int? partner = null, DateOnly? date = null)
    {
        if (!await access.Any("electronic.view")) return Forbid();
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        try
        {
            var model = await PageData(company, month);
            var at = date ?? Ledger.Today;
            if (at.Year is < 2000 or > 2099) throw new BusinessException("Ngày hiệu lực không hợp lệ.");
            model.Outgoing = outgoing; model.SelectedPartner = partner; model.From = at;
            model.Edit = model.Company > 0 && await access.Has("electronic.edit", model.Company);
            var kind = outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
            model.Partners = model.Partners.Where(x => x.Active && (x.Kind & kind) != 0).ToList();
            if (partner.HasValue && !model.Partners.Any(x => x.Id == partner)) throw new BusinessException("Đối tác không thuộc công ty hoặc không phù hợp chiều giao dịch.");
            model.Products = model.Products.Where(x => x.Active).ToList();
            model.Rates = await db.ElectronicRates.AsNoTracking().Include(x => x.Product).Include(x => x.Partner)
                .Where(x => x.CompanyId == model.Company && x.Outgoing == outgoing && x.PartnerId == partner)
                .OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.Id).ToListAsync();
            ViewBag.EditCompanies = model.Edit ? new[] { model.Company } : Array.Empty<int>();
            return View(model);
        }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }
    public async Task<IActionResult> Funds(int? company, string? month, int page = 1, bool outgoing = false, int? partner = null, DateOnly? from = null, DateOnly? to = null)
    {
        if (!await access.Any("electronic.view")) return Forbid();
        if (!ModelState.IsValid) return BadRequest("Khoảng ngày không hợp lệ.");
        try
        {
            var scope = await access.Scope("electronic.view", company);
            var model = await PageData(company, month);
            var start = from ?? model.From;
            var end = to ?? model.To.AddDays(-1);
            if (start.Year < 2000 || end.Year > 2099 || end < start) return BadRequest("Chọn ngày từ 01/01/2000 đến 31/12/2099; ngày kết thúc phải từ ngày bắt đầu.");
            model.From = start; model.To = end.AddDays(1);
            model.Company = company is > 0 ? company.Value : 0;
            ViewData["Company"] = model.Company;
            model.Edit = scope.Intersect(await access.Companies("electronic.edit")).Any();
            model.Adjust = scope.Intersect(await access.Companies("electronic.adjust")).Any();
            ViewBag.EditCompanies = scope.Intersect(await access.Companies("electronic.edit")).ToArray();
            ViewBag.AdjustCompanies = scope.Intersect(await access.Companies("electronic.adjust")).ToArray();
            model.Partners = await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId)).OrderBy(x => x.Name).ToListAsync();
            var customerCompanies = await access.Companies("electronic.view");
            var customerLinks = await db.ElectronicPartners.AsNoTracking().Where(x => customerCompanies.Contains(x.CompanyId) && x.Active && x.SharedPartnerId != null &&
                (x.Kind == PartnerKind.Customer || x.Kind == PartnerKind.Both)).Select(x => new { x.SharedPartnerId, x.CompanyId }).ToListAsync();
            ViewBag.MultiCompanyCustomers = customerLinks.GroupBy(x => x.SharedPartnerId!.Value).Where(g => g.Select(x => x.CompanyId).Distinct().Count() > 1).Select(g => g.Key).ToArray();
            if (partner.HasValue && !model.Partners.Any(x => x.Id == partner)) return BadRequest("Đối tác không thuộc phạm vi đang xem.");
            model.Outgoing = outgoing; model.SelectedPartner = partner;
            model.Page = Math.Clamp(page, 1, 100_000);
            await LoadBalanceEvents(model, scope, partner, outgoing);
            model.Report = new ElectronicReport();
            foreach (var id in scope)
            {
                var report = await cards.Report(id, model.From, model.To);
                var name = model.Companies.First(x => x.Id == id).Name;
                model.Report.Balances.AddRange(report.Balances.Select(x => x with { CompanyId = id, Company = name }));
                var current = model.To > Ledger.Today ? report : await cards.Report(id, Ledger.Today, Ledger.Today.AddDays(1));
                model.CurrentBalances.AddRange(current.Balances.Select(x => x with { CompanyId = id, Company = name }));
            }
            return View(model);
        }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }
    public async Task<IActionResult> Report(int? company, string? month)
    {
        if (!await access.Any("electronic.view")) return Forbid();
        if (company is > 0) await cards.Require(company.Value);
        return RedirectToAction("Business", "Reports", new { company, month, type = "electronic" });
    }
    public async Task<IActionResult> Quote(int company, int partnerId, int productId, bool outgoing, DateOnly date, decimal nominal, long quantity)
    {
        await cards.Require(company);
        try
        {
            var product = await db.ElectronicProducts.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId && x.CompanyId == company && x.Active);
            if (product == null) return BadRequest(new { message = "Chọn sản phẩm." });
            var rate = await cards.Rate(company, partnerId, productId, outgoing, date);
            var total = product.Kind == ElectronicProductKind.Pincode ? (decimal)product.Face * quantity : nominal;
            return Json(new { rate, nominal = total, amount = total > 0 ? ElectronicCards.Net(total, rate) : 0 });
        }
        catch (BusinessException e) { return BadRequest(new { message = e.Message }); }
    }

    private async Task<IActionResult> Write(int company, string action, Func<Task> work, string? month = null, bool outgoing = false, DateOnly? from = null, DateOnly? to = null)
    {
        await cards.Require(company, true);
        if (WalletAjax)
        {
            if (!ModelState.IsValid)
            {
                var fields = ModelState.Where(x => x.Value?.Errors.Count > 0).Select(x => x.Key.Split('.').Last().ToLowerInvariant() switch
                {
                    "outgoing" => "Loại số dư", "version" => "Phiên bản phiếu", "reason" => "Lý do hủy", "company" => "Công ty",
                    "from" => "Từ ngày", "to" => "Đến ngày", "amount" => "Số tiền", "date" => "Ngày ghi sổ", _ => x.Key
                }).Distinct();
                return BadRequest(new { message = "Kiểm tra dữ liệu: " + string.Join(", ", fields) + "." });
            }
            try { await work(); return Json(new { saved = true, message = "Đã ghi nhận dữ liệu thẻ điện tử." }); }
            catch (BusinessException e) { return BadRequest(new { message = e.Message }); }
            catch (DbUpdateConcurrencyException) { return Conflict(new { message = "Dữ liệu đã thay đổi. Hãy tải lại danh sách." }); }
            catch (DbUpdateException) { return Conflict(new { message = "Dữ liệu bị trùng hoặc đã thay đổi. Hãy kiểm tra lại danh sách." }); }
        }
        if (!ModelState.IsValid) TempData["Error"] = "Kiểm tra các trường dữ liệu đã nhập.";
        else
        {
            try { await work(); TempData["Success"] = "Đã ghi nhận dữ liệu thẻ điện tử."; }
            catch (BusinessException e) { TempData["Error"] = e.Message; }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = "Dữ liệu đã thay đổi. Hãy tải lại trang."; }
            catch (DbUpdateException) { TempData["Error"] = "Dữ liệu bị trùng hoặc đã thay đổi. Hãy kiểm tra lại danh sách."; }
        }
        return RedirectToAction(action, new { company, month, outgoing, from = from?.ToString("yyyy-MM-dd"), to = to?.ToString("yyyy-MM-dd") });
    }
    private bool WalletAjax => Request.Headers["X-Requested-With"] == "XMLHttpRequest";

    [HttpPost]
    public Task<IActionResult> Trade(ElectronicTradeInput input) => Write(input.Company, input.Outgoing ? nameof(Sales) : nameof(Index),
        async () => { await cards.Trade(input); }, input.Date.ToString("yyyy-MM"), input.Outgoing);

    [HttpPost]
    public async Task<IActionResult> Fund(ElectronicFundInput input, int? returnCompany = null, string? returnMonth = null, bool? returnOutgoing = null, int? returnPartner = null, DateOnly? returnFrom = null, DateOnly? returnTo = null)
    {
        if (returnCompany is < 0 || returnCompany is > 0 && !await access.Has("electronic.view", returnCompany.Value)) return Forbid();
        if (returnMonth != null && (!DateOnly.TryParseExact(returnMonth + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var month) || month.Year is < 2000 or > 2099)) return BadRequest("Tháng đang xem không hợp lệ.");
        var result = await Write(input.Company, nameof(Funds), async () => { await cards.Fund(input); }, input.Date.ToString("yyyy-MM"), input.Outgoing);
        if (WalletAjax) return result;
        return RedirectToAction(nameof(Funds), new { company = returnCompany ?? input.Company, month = returnMonth ?? input.Date.ToString("yyyy-MM"), outgoing = returnOutgoing ?? input.Outgoing, partner = returnPartner,
            from = returnFrom?.ToString("yyyy-MM-dd"), to = returnTo?.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    public async Task<IActionResult> Void(int company, int id, bool fund, string reason, string version, string? month, bool outgoing, DateOnly? from = null, DateOnly? to = null, int? returnCompany = null, int? returnPartner = null)
    {
        if (returnCompany is < 0 || returnCompany is > 0 && !await access.Has("electronic.view", returnCompany.Value)) return Forbid();
        var result = await Write(company, fund ? nameof(Funds) : outgoing ? nameof(Sales) : nameof(Index), () => cards.Void(company, id, fund, reason ?? "", version ?? ""), month, outgoing, from, to);
        if (WalletAjax || !fund) return result;
        return RedirectToAction(nameof(Funds), new { company = returnCompany ?? company, month, outgoing, partner = returnPartner,
            from = from?.ToString("yyyy-MM-dd"), to = to?.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    public Task<IActionResult> Partner(int company, int sharedPartnerId) => Write(company, nameof(Catalog), () => cards.LinkPartner(company, sharedPartnerId));

    [HttpPost]
    public Task<IActionResult> Product(int company, int carrierId, ElectronicProductKind kind, int face) => Write(company, nameof(Catalog), async () =>
    {
        var carrier = await db.Carriers.SingleOrDefaultAsync(x => x.Id == carrierId && x.Active)
            ?? throw new BusinessException("Chọn nhà mạng đang hoạt động trong danh mục dùng chung.");
        if (!Enum.IsDefined(kind) || kind == ElectronicProductKind.Pincode && face is < 1 or > 100_000_000)
            throw new BusinessException("Loại sản phẩm hoặc mệnh giá không hợp lệ.");
        db.ElectronicProducts.Add(new ElectronicProduct { CompanyId = company, CarrierId = carrier.Id, Carrier = carrier.Name,
            Kind = kind, ScopeCompanyId = company, Face = kind == ElectronicProductKind.Pincode ? face : 0 });
        access.Log("Điện tử: thêm sản phẩm theo nhà mạng chung", company);
        await db.SaveChangesAsync();
    });

    [HttpPost]
    public Task<IActionResult> DebtPolicy(int company, int id, bool allowDebt, string reason) => Write(company, nameof(Catalog), async () =>
    {
        if (!await access.Has("electronic.adjust", company)) throw new UnauthorizedAccessException();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500) throw new BusinessException("Nhập lý do đổi chính sách công nợ.");
        var partner = await db.ElectronicPartners.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == company)
            ?? throw new BusinessException("Không tìm thấy đối tác.");
        partner.AllowDebt = allowDebt;
        access.Log($"Điện tử: công nợ đối tác #{id} = {allowDebt}: {reason.Trim()}"[..Math.Min(230, $"Điện tử: công nợ đối tác #{id} = {allowDebt}: {reason.Trim()}".Length)], company);
        await db.SaveChangesAsync();
    });
    [HttpPost]
    public Task<IActionResult> Active(int company, int id, bool product, bool active) => Write(company, nameof(Catalog), async () =>
    {
        if (product)
        {
            var entity = await db.ElectronicProducts.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == company)
                ?? throw new BusinessException("Không tìm thấy sản phẩm.");
            entity.Active = active;
        }
        else
        {
            var entity = await db.ElectronicPartners.SingleOrDefaultAsync(x => x.Id == id && x.CompanyId == company)
                ?? throw new BusinessException("Không tìm thấy đối tác.");
            entity.Active = active;
        }
        access.Log("Thẻ điện tử: đổi trạng thái danh mục", company);
        await db.SaveChangesAsync();
    });

    [HttpPost]
    public Task<IActionResult> Price(int company, int partnerId, int productId, bool outgoing, DateOnly effectiveFrom, decimal rate, DateOnly? effectiveTo) =>
        Write(company, nameof(Prices), async () =>
        {
            var kind = outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
            if (effectiveTo < effectiveFrom || !Money.ValidRate(rate) || effectiveFrom.Year is < 2000 or > 2099 ||
                !await db.ElectronicPartners.AnyAsync(x => x.Id == partnerId && x.CompanyId == company && x.Active && (x.Kind & kind) == kind) ||
                !await db.ElectronicProducts.AnyAsync(x => x.Id == productId && x.CompanyId == company && x.Active))
                throw new BusinessException("Kiểm tra đối tác, sản phẩm, ngày hiệu lực và chiết khấu 0–100% (tối đa 4 số thập phân).");
            await using var transaction = await db.Database.BeginTransactionAsync();
            await ledgerLock.Acquire();
            db.ElectronicRates.Add(new ElectronicRate { CompanyId = company, PartnerId = partnerId, ProductId = productId,
                Outgoing = outgoing, EffectiveFrom = effectiveFrom, EffectiveTo = effectiveTo, Rate = rate, CreatedBy = access.Actor, CreatedAt = DateTime.UtcNow });
            access.Log("Thẻ điện tử: thêm phiên bản chiết khấu", company);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        });

    public async Task<IActionResult> Export(int company, string? month)
    {
        await cards.Require(company);
        if (!await access.Has("electronic.export", company)) return Forbid();
        try {
            var page = await PageData(company, month);
            return RedirectToAction("BusinessExcel", "Reports", new { company, from = page.From.ToString("yyyy-MM-dd"), to = page.To.AddDays(-1).ToString("yyyy-MM-dd"), type = "electronic" });
        } catch (BusinessException e) { return BadRequest(e.Message); }
    }
    private static void Header(IXLWorksheet sheet, string[] labels)
    {
        for (var i = 0; i < labels.Length; i++) sheet.Cell(1, i + 1).Value = labels[i];
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#e8eef8");
    }
}
