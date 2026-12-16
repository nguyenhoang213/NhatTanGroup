using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

[Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PayrollOverviewController(PayrollReportingService reporting):PayrollSetupControllerBase
{
    [HttpGet]public Task<IActionResult> Index(int? year,int? month,CancellationToken ct)=>Execute(async()=>{var today=PayrollSetupService.Today;return View(await reporting.Overview(Actor,AttendanceClosingService.Month(year??today.Year,month??today.Month),ct));});
}
