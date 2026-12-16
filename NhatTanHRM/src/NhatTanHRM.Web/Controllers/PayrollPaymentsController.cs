using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

[Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PayrollPaymentsController(PayrollBatchService payroll):PayrollSetupControllerBase
{
    [HttpGet]public Task<IActionResult> Index(int? year,int? month,int? branchId,CancellationToken ct)=>Execute(async()=>{var today=PayrollSetupService.Today;return View(await payroll.PaymentPage(Actor,AttendanceClosingService.Month(year??today.Year,month??today.Month),branchId,ct));});
    [HttpPost,ValidateAntiForgeryToken]public Task<IActionResult> Record([FromBody]PayrollPaymentForm form,CancellationToken ct)=>Execute(async()=>Json(new{success=true,id=await payroll.Pay(Actor,form,ct)}));
    [HttpPost,ValidateAntiForgeryToken,RequestSizeLimit(6*1024*1024)]public Task<IActionResult> Attach(long paymentId,IFormFile file,CancellationToken ct)=>Execute(async()=>{await payroll.AttachReceipt(Actor,paymentId,file,ct);return Json(new{success=true});});
    [HttpGet]public Task<IActionResult> Receipt(long id,CancellationToken ct)=>Execute(async()=>{var file=await payroll.Receipt(Actor,id,ct);return PhysicalFile(file.Path,file.ContentType,file.Name);});
    [HttpGet]public Task<IActionResult> Export(int? year,int? month,int? branchId,CancellationToken ct)=>Execute(async()=>{var today=PayrollSetupService.Today;return File(await payroll.PaymentExport(Actor,AttendanceClosingService.Month(year??today.Year,month??today.Month),branchId,ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","ThanhToanLuong.xlsx");});
}
