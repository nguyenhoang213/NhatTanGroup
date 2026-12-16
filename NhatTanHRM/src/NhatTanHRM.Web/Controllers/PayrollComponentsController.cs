using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.Payroll;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PayrollComponentsController(PayrollSetupService setup) : PayrollSetupControllerBase
{
    [HttpGet] public Task<IActionResult> Index(CancellationToken ct) => Execute(async () => View(await setup.Components(Actor, ct)));
    [HttpGet] public Task<IActionResult> Edit(long? id, CancellationToken ct) => Execute(async () => View(await setup.ComponentEditor(Actor, id, ct)));
    [HttpGet] public Task<IActionResult> Details(long id, CancellationToken ct) => Execute(async () =>
    {
        var row = await setup.ComponentEditor(Actor, id, ct, readOnly: true);
        return View("~/Views/Shared/RecordDetails.cshtml", new RecordDetailsViewModel("Chi tiết thành phần lương", "PayrollComponents", id,
            [new("Mã biến", row.Code), new("Tên thành phần", row.Name), new("Nhóm", PayrollDisplay.Group(row.Group)), new("Phương thức", PayrollDisplay.Source(row.Source)),
             new("Đơn vị", row.Unit), new("Giá trị mặc định", row.DefaultValue?.ToString("0.##########")), new("Công thức", row.Formula),
             new("Chữ số làm tròn", row.RoundingDigits?.ToString()), new("Bắt buộc", row.Required ? "Có" : "Không"), new("Hiện trên phiếu lương", row.ShowOnPayslip ? "Có" : "Không"),
             new("Thứ tự", row.SortOrder.ToString()), new("Mô tả", row.Description), new("Trạng thái", row.IsActive ? "Đang sử dụng" : "Ngừng sử dụng")],
            CanEdit: !PayrollCalculationService.SystemCodes.Contains(row.Code) && row.Code != "HE_SO_CONG_VUOT"));
    });
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PayrollComponentForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            var id = await setup.SaveComponent(Actor, form, ct);
            TempData["Success"] = "Đã lưu thành phần lương.";
            return this.RecordSaved(id, RedirectToAction(nameof(Index)));
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (PayrollFormulaException error) { ModelState.AddModelError("", error.Message); return View(form); }
    }
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Save([FromBody] PayrollComponentForm form, CancellationToken ct) => Execute(async () =>
    { var id = await setup.SaveComponent(Actor, form, ct); return Json(new { success = true, id }); });
}
