using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

[Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class MyPayslipsController(PayrollBatchService payroll,PayrollPayslipPdf pdf):PayrollSetupControllerBase
{
    [HttpGet]public Task<IActionResult> Index(int? year,CancellationToken ct)=>Execute(async()=>View(await payroll.MyPayslips(Actor,year??PayrollSetupService.Today.Year,ct)));
    [HttpGet]public Task<IActionResult> Detail(long id,CancellationToken ct)=>Execute(async()=>View(await payroll.OwnPayslip(Actor,id,"View",ct)));
    [HttpGet]public Task<IActionResult> Pdf(long id,CancellationToken ct)=>Execute(async()=>
    {
        return File(await payroll.PayslipPdf(Actor,id,pdf,ct),"application/pdf","PhieuLuong.pdf");
    });
    [HttpPost,ValidateAntiForgeryToken]public Task<IActionResult> Acknowledge([FromBody]PayrollPayslipIdentityForm form,CancellationToken ct)=>Execute(async()=>{await payroll.Acknowledge(Actor,form.Id,ct);return Json(new{success=true});});
    [HttpPost,ValidateAntiForgeryToken]public Task<IActionResult> Inquiry([FromBody]PayrollPayslipInquiryForm form,CancellationToken ct)=>Execute(async()=>{await payroll.Ask(Actor,form,ct);return Json(new{success=true});});
}
