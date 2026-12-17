using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.ViewModels;
using NhatTanCard.Models;
using NhatTanCard.Services;

namespace NhatTanCard.Controllers;

public partial class ElectronicCardsController
{
    public async Task<IActionResult> Direct(int? company = null, int id = 0)
    {
        if (id > 0)
        {
            var document = await LoadDocument(id);
            if (document == null) return NotFound();
            await cards.Require(document.CompanyId);
            if (document.Status == ElectronicDocumentStatus.Voided) return RedirectToAction(nameof(Detail), new { id });
            return await DirectEditor(await cards.LoadDirect(id));
        }
        return await DirectEditor(new ElectronicDirectInput { CompanyId = company ?? 0 });
    }

    [HttpPost]
    public async Task<IActionResult> SaveDirect(ElectronicDirectInput input, bool confirm)
    {
        if (!confirm)
        {
            foreach (var name in new[] { "SupplierId", "CustomerId" }) if (string.IsNullOrWhiteSpace(Request.Form[name])) ModelState.Remove(name);
            if (string.IsNullOrWhiteSpace(Request.Form["Date"])) { input.Date = Ledger.Today; ModelState.Remove("Date"); }
        }
        if (ModelState.IsValid)
        {
            try
            {
                var id = await cards.SaveDirect(input, confirm);
                if (WalletAjax) return Json(new { saved = true, redirectUrl = Url.Action(nameof(Detail), new { id }) });
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (BusinessException error) { ModelState.AddModelError("", error.Message); }
            catch (DbUpdateConcurrencyException) { ModelState.AddModelError("", "Cặp phiếu đã thay đổi. Tải lại trước khi tiếp tục."); }
            catch (DbUpdateException) { ModelState.AddModelError("", "Không lưu được cặp phiếu do trùng mã hoặc dữ liệu đã thay đổi."); }
        }
        if (WalletAjax) return BadRequest(new { message = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => string.IsNullOrWhiteSpace(x.ErrorMessage) ? "Kiểm tra dữ liệu đã nhập." : x.ErrorMessage)) });
        return await DirectEditor(input);
    }

    [HttpPost]
    public async Task<IActionResult> PreviewDirect(ElectronicDirectInput input)
    {
        if (!ModelState.IsValid) return BadRequest(new { message = "Kiểm tra thông tin nhập – xuất." });
        try { return Json(await cards.PreviewDirect(input)); }
        catch (BusinessException error) { return BadRequest(new { message = error.Message }); }
    }

    private async Task<IActionResult> DirectEditor(ElectronicDirectInput input)
    {
        var scope = (await access.Companies("electronic.view")).Intersect(await access.Companies("electronic.edit")).ToArray();
        if (scope.Length == 0 || input.CompanyId > 0 && !scope.Contains(input.CompanyId)) return Forbid();
        if (!scope.Contains(input.CompanyId)) input.CompanyId = scope.First();
        ViewData["Company"] = input.CompanyId;
        ViewBag.Companies = await db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Partners = await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Active &&
            (x.SharedPartner == null || (x.SharedPartner.CardScope & Models.PartnerCardScope.Electronic) != 0)).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Products = await db.ElectronicProducts.AsNoTracking().Include(x => x.Network).Where(x => scope.Contains(x.CompanyId) && x.Active &&
            (x.Network == null || x.Network.Active)).OrderBy(x => x.Carrier).ThenBy(x => x.Kind).ThenBy(x => x.Face).ToListAsync();
        ViewBag.Override = (await access.Companies("electronic.rate")).Intersect(scope).ToArray();
        ViewBag.Confirm = (await access.Companies("electronic.confirm")).Intersect(scope).ToArray();
        ViewBag.Profit = (await access.Companies("profit")).Intersect(scope).ToArray();
        ViewBag.Commission = (await access.Companies("commission.view")).Intersect(scope).ToArray();
        return View("Direct", input);
    }
}
