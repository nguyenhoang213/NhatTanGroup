using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Data;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

[Authorize]
public class CommissionsController(CardDb db, Access access, ElectronicCommissions commissions) : Controller
{
    public async Task<IActionResult> Index(int? company, DateOnly? from, DateOnly? to, string tab = "summary")
    {
        if (!await access.Any("commission.view")) return Forbid();
        var scope = await access.Scope("commission.view", company);
        var first = from ?? new DateOnly(Ledger.Today.Year, Ledger.Today.Month, 1);
        var last = to ?? Ledger.Today;
        try { ElectronicCommissions.CheckPeriod(first, last); }
        catch (BusinessException e) { return BadRequest(e.Message); }
        var model = new CommissionPage { Company = company, From = first, To = last,
            Tab = tab is "policy" or "payments" ? tab : "summary",
            Companies = await db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync(),
            Customers = await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && (x.Kind & PartnerKind.Customer) != 0).OrderBy(x => x.Name).ToListAsync(),
            Products = await db.ElectronicProducts.AsNoTracking().Where(x => scope.Contains(x.CompanyId)).OrderBy(x => x.Carrier).ThenBy(x => x.Face).ToListAsync(),
            Carriers = await db.Carriers.AsNoTracking().Where(x => x.Active).OrderBy(x => x.SortOrder).ToListAsync(),
            PolicyCompanies = (await access.Companies("commission.policy")).Intersect(scope).ToArray(),
            AdjustCompanies = (await access.Companies("commission.adjust")).Intersect(scope).ToArray(),
            CloseCompanies = (await access.Companies("commission.close")).Intersect(scope).ToArray(),
            PayCompanies = (await access.Companies("commission.pay")).Intersect(scope).ToArray() };
        if (model.Tab == "policy") model.Policies = await db.CommissionPolicies.AsNoTracking().Include(x => x.Customer).Include(x => x.Product).Include(x => x.Carrier)
            .Where(x => scope.Contains(x.CompanyId)).OrderByDescending(x => x.From).ThenByDescending(x => x.Id).ToListAsync();
        else if (model.Tab == "payments") model.Payments = await db.CommissionPayments.AsNoTracking().Include(x => x.Settlement).ThenInclude(x => x.Customer)
            .Where(x => scope.Contains(x.CompanyId) && x.Date >= first && x.Date <= last).OrderByDescending(x => x.Date).ThenByDescending(x => x.Id).ToListAsync();
        else
        {
            model.Rows = await commissions.Summary(scope, first, last);
            model.PendingAdjustments = await db.CommissionAdjustments.AsNoTracking().Include(x => x.Customer).Where(x => scope.Contains(x.CompanyId) &&
                x.AppliedSettlementId == null && (x.SourceSettlementId != null ? x.Date <= last : x.PeriodFrom >= first && x.PeriodTo <= last)).OrderBy(x => x.Id).ToListAsync();
        }
        return View(model);
    }

    private async Task<IActionResult> Write(int company, string tab, Func<Task> work, DateOnly? from = null, DateOnly? to = null,
        bool preserveCompanyFilter = false, int? returnCompany = null)
    {
        await commissions.Require(company);
        if (!ModelState.IsValid) TempData["Error"] = "Kiểm tra các trường đã nhập.";
        else
        {
            try { await work(); TempData["Success"] = "Đã ghi nhận thao tác hoa hồng."; }
            catch (BusinessException e) { TempData["Error"] = e.Message; }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = "Dữ liệu đã thay đổi. Tải lại trang."; }
            catch (DbUpdateException) { TempData["Error"] = "Dữ liệu bị trùng hoặc đã thay đổi. Kiểm tra lại danh sách."; }
        }
        return RedirectToAction(nameof(Index), new { company = preserveCompanyFilter ? returnCompany : company, tab, from = from?.ToString("yyyy-MM-dd"), to = to?.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    public Task<IActionResult> Policy(CommissionPolicyInput input, int? returnCompany = null, DateOnly? returnFrom = null, DateOnly? returnTo = null) =>
        Write(input.CompanyId, "policy", async () => { await commissions.SavePolicy(input); }, returnFrom, returnTo, true, returnCompany);

    [HttpPost]
    public async Task<IActionResult> PolicyActive(int id, bool active, string version, int? returnCompany = null, DateOnly? returnFrom = null, DateOnly? returnTo = null)
    {
        var company = await db.CommissionPolicies.Where(x => x.Id == id).Select(x => (int?)x.CompanyId).SingleOrDefaultAsync();
        if (!company.HasValue) return NotFound();
        return await Write(company.Value, "policy", () => commissions.PolicyActive(id, active, version), returnFrom, returnTo, true, returnCompany);
    }

    [HttpPost]
    public Task<IActionResult> Adjust(int company, int customer, DateOnly from, DateOnly to, decimal amount, string reason, Guid requestKey) =>
        Write(company, "summary", () => commissions.Adjust(company, customer, from, to, amount, reason, requestKey), from, to);

    [HttpPost]
    public Task<IActionResult> Close(int company, int customer, DateOnly from, DateOnly to, Guid requestKey) =>
        Write(company, "summary", async () => { await commissions.Close(company, customer, from, to, requestKey); }, from, to);

    public async Task<IActionResult> Detail(int id)
    {
        var model = await db.CommissionSettlements.AsNoTracking().Include(x => x.Customer).SingleOrDefaultAsync(x => x.Id == id);
        if (model == null) return NotFound();
        await commissions.Require(model.CompanyId);
        ViewData["Company"] = model.CompanyId;
        ViewBag.Lines = JsonSerializer.Deserialize<List<CommissionContribution>>(model.TransactionSnapshot, Ledger.Json) ?? [];
        ViewBag.Policies = JsonSerializer.Deserialize<List<CommissionPolicy>>(model.PolicySnapshot, Ledger.Json) ?? [];
        ViewBag.Payments = await db.CommissionPayments.AsNoTracking().Where(x => x.SettlementId == id).OrderByDescending(x => x.Id).ToListAsync();
        ViewBag.Adjustments = await db.CommissionAdjustments.AsNoTracking().Where(x => x.AppliedSettlementId == id || x.SourceSettlementId == id).OrderBy(x => x.Id).ToListAsync();
        ViewBag.Pay = await access.Has("commission.pay", model.CompanyId);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Pay(int id, decimal amount, CommissionPaymentMode mode, DateOnly date, string? reference, string? note, Guid requestKey, string version)
    {
        if (!ModelState.IsValid) return BadRequest("Kiểm tra thông tin chi trả.");
        try { await commissions.Pay(id, amount, mode, date, reference, note, requestKey, version); TempData["Success"] = "Đã ghi nhận chi trả hoa hồng."; }
        catch (BusinessException e) { TempData["Error"] = e.Message; }
        catch (DbUpdateConcurrencyException) { TempData["Error"] = "Kỳ đã có chi trả mới. Tải lại trang."; }
        catch (DbUpdateException) { TempData["Error"] = "Lệnh chi bị trùng hoặc dữ liệu đã thay đổi."; }
        return RedirectToAction(nameof(Detail), new { id });
    }
}
