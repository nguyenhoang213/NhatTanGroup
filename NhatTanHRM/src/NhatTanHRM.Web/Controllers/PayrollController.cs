using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

[Authorize,ResponseCache(NoStore = true,Location = ResponseCacheLocation.None)]
public sealed class PayrollController(PayrollBatchService payroll) : PayrollSetupControllerBase
{
    [HttpGet] public Task<IActionResult> Index(int? year,int? month,int? branchId,CancellationToken ct) => Execute(async () =>
    {
        var today = PayrollSetupService.Today;
        return View(await payroll.Page(Actor,AttendanceClosingService.Month(year ?? today.Year,month ?? today.Month),branchId,ct));
    });
    [HttpGet] public Task<IActionResult> Detail(long id,CancellationToken ct) => Execute(async () => PartialView("_Detail",await payroll.Detail(Actor,id,ct)));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Initialize([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Initialize(Actor,command,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Calculate([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Calculate(Actor,command,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Manual([FromBody] PayrollManualCommand command,CancellationToken ct) => Run(() => payroll.Manual(Actor,command,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Submit([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Submit(Actor,command,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Approve([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Decide(Actor,command,true,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Return([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Decide(Actor,command,false,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Withdraw([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Withdraw(Actor,command,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Reopen([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Reopen(Actor,command,ct));
    [HttpPost,ValidateAntiForgeryToken] public Task<IActionResult> Release([FromBody] PayrollBatchCommand command,CancellationToken ct) => Run(() => payroll.Release(Actor,command,ct));
    [HttpGet]public Task<IActionResult> Inquiries(int? branchId,CancellationToken ct)=>Execute(async()=>View(await payroll.Inquiries(Actor,branchId,ct)));
    [HttpPost,ValidateAntiForgeryToken]public Task<IActionResult> Respond([FromBody]PayrollInquiryResponseForm form,CancellationToken ct)=>Run(()=>payroll.Respond(Actor,form,ct));
    [HttpGet]public Task<IActionResult> Export(int branchId,int year,int month,CancellationToken ct)=>Execute(async()=>File(await payroll.ExportBatch(Actor,branchId,AttendanceClosingService.Month(year,month),ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","BangLuong.xlsx"));
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(6*1024*1024)]public Task<IActionResult> ImportPreview(IFormFile file,int branchId,CancellationToken ct)=>Execute(async()=>Json(await payroll.PreviewBatchImport(Actor,file,branchId,ct)));
    [HttpPost,ValidateAntiForgeryToken]public Task<IActionResult> ImportConfirm([FromBody]PayrollSalaryImportConfirm form,CancellationToken ct)=>Run(()=>payroll.ConfirmBatchImport(Actor,form.Token,ct));
    private Task<IActionResult> Run(Func<Task> action) => Execute(async () => { await action(); return Json(new { success = true }); });
}
