using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PayrollTemplatesController(PayrollSetupService setup) : PayrollSetupControllerBase
{
    [HttpGet] public Task<IActionResult> Index(CancellationToken ct) => Execute(async () => View(await setup.Templates(Actor, ct)));
    [HttpGet] public Task<IActionResult> Edit(long? id, bool copy, CancellationToken ct) => Execute(async () => View(await setup.TemplateEditor(Actor, id, copy, ct)));
    [HttpGet] public Task<IActionResult> Details(long id, CancellationToken ct) => Execute(async () => View(await setup.TemplateEditor(Actor, id, false, ct, readOnly: true)));
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Save([FromBody] PayrollTemplateForm form, CancellationToken ct) => Execute(async () =>
    { var id = await setup.SaveTemplate(Actor, form, ct); return Json(new { success = true, id }); });
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Preview([FromBody] PayrollFormulaPreviewForm form, CancellationToken ct) => Execute(async () => Json(await setup.PreviewFormula(Actor, form, ct)));
}
