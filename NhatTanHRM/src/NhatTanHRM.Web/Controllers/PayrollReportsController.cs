using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.Payroll;

namespace NhatTanHRM.Controllers;

[Authorize,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PayrollReportsController(PayrollReportingService reporting):PayrollSetupControllerBase
{
    [HttpGet]public Task<IActionResult> Index([FromQuery]PayrollReportFilter filter,CancellationToken ct)=>Execute(async()=>
    {
        try{return View(await reporting.Report(Actor,filter,ct));}
        catch(PayrollFormulaException e)
        {var range=PayrollReportingService.Range(filter);return View(new PayrollReportPage(filter,range.From,range.Until,[],[],0,1,0,0,0,0){Options=await reporting.Options(Actor,filter,ct),Error=e.Message});}
    });
    [HttpGet]public Task<IActionResult> Export([FromQuery]PayrollReportFilter filter,CancellationToken ct)=>Execute(async()=>File(await reporting.Export(Actor,filter,ct),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","BaoCaoTienLuong.xlsx"));
}
