using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SalarySettingsController(PayrollSetupService setup) : PayrollSetupControllerBase
{
    [HttpGet]
    public Task<IActionResult> Index(DateOnly? on, string? search, int? branchId, int? departmentId, int? positionId,
        long? templateId, bool missingOnly, int page = 1, CancellationToken ct = default) => Execute(async () =>
        View(await setup.SalaryPage(Actor, on ?? PayrollSetupService.Today, search, branchId, departmentId, positionId, templateId, missingOnly, page, ct)));
    [HttpGet] public Task<IActionResult> Detail(int employeeId, CancellationToken ct, bool readOnly = false) => Execute(async () =>
    {
        ViewData["ReadOnly"] = readOnly;
        return PartialView("_Detail", await setup.SalaryDetail(Actor, employeeId, ct));
    });
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Save([FromBody] SalaryVersionForm form, CancellationToken ct) => Execute(async () =>
    { await setup.SaveSalary(Actor, form, ct); return Json(new { success = true }); });
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Bulk([FromBody] SalaryBulkForm form, CancellationToken ct) => Execute(async () =>
    { await setup.SaveBulk(Actor, form, ct); return Json(new { success = true }); });
    [HttpGet]
    public Task<IActionResult> Export(DateOnly? on, string? search, int? branchId, int? departmentId, int? positionId, long? templateId, bool missingOnly, CancellationToken ct) => Execute(async () =>
        File(await setup.ExportSalaries(Actor, on ?? PayrollSetupService.Today, search, branchId, departmentId, positionId, templateId, missingOnly, ct),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ThietLapLuong.xlsx"));
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public Task<IActionResult> ImportPreview(IFormFile file, CancellationToken ct) => Execute(async () => Json(await setup.PreviewSalaryImport(Actor, file, ct)));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> ImportConfirm([FromBody] PayrollSalaryImportConfirm form, CancellationToken ct) => Execute(async () =>
    { await setup.ConfirmSalaryImport(Actor, form.Token, ct); return Json(new { success = true }); });
}
