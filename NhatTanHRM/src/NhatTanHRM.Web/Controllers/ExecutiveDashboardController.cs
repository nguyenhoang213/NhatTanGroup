using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
namespace NhatTanHRM.Controllers;

[Authorize,AutoValidateAntiforgeryToken,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class ExecutiveDashboardController(ExecutiveDashboardService dashboard) : Controller
{
    private string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new UnauthorizedAccessException();
    private static readonly JsonSerializerOptions JsonOptions=new(JsonSerializerDefaults.Web){NumberHandling=JsonNumberHandling.WriteAsString};
    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        if(!ModelState.IsValid)return BadRequest(new{message="Bộ lọc hoặc dữ liệu không hợp lệ."});
        try{return await action();}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(RequestRuleException error){return BadRequest(new{message=error.Message});}
        catch(DbUpdateConcurrencyException){return Conflict(new{message="Cấu hình đã thay đổi ở phiên khác. Tải lại trước khi lưu."});}
        catch(DbUpdateException error) when(error.InnerException is Microsoft.Data.SqlClient.SqlException {Number:2601 or 2627})
        {return Conflict(new{message="Cấu hình vừa được tạo ở phiên khác. Vui lòng tải lại."});}
    }
    [HttpGet] public Task<IActionResult> Index(ExecutiveFilter filter,CancellationToken ct)=>Execute(async()=>View(await dashboard.Page(Actor,filter,ct)));
    [HttpGet] public Task<IActionResult> Block(string group,ExecutiveFilter filter,CancellationToken ct)=>Execute(async()=>Json(await dashboard.Block(Actor,group,filter,ct),JsonOptions));
    [HttpGet] public Task<IActionResult> Details(string metric,ExecutiveFilter filter,CancellationToken ct)=>Execute(async()=>View(await dashboard.Details(Actor,metric,filter,ct)));
    [HttpGet] public Task<IActionResult> Report(int id,ExecutiveFilter filter,CancellationToken ct)=>Execute(async()=>View("~/Views/Shared/RecordDetails.cshtml",await dashboard.ReportContent(Actor,id,filter,ct)));
    [HttpPost] public Task<IActionResult> SavePreference(ExecutivePreferenceForm form,CancellationToken ct)=>Execute(async()=>Json(new{success=true,rowVersion=await dashboard.SavePreference(Actor,form,ct)}));
}
