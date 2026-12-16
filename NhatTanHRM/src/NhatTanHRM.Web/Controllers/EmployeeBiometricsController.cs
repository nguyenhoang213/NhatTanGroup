using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Controllers;

[Authorize,AutoValidateAntiforgeryToken,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class EmployeeBiometricsController(EmployeeBiometricService service):Controller
{
    private string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)??throw new UnauthorizedAccessException();
    [HttpPost] public Task<IActionResult> InspectReplacement(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.InspectReplacement(Actor,form,ct));
    [HttpGet] public Task<IActionResult> ReplacementPreview(int employeeId,Guid id,CancellationToken ct)=>Run(()=>service.ReplacementPreview(Actor,employeeId,id,ct));
    [HttpPost] public Task<IActionResult> ReplaceDeviceUser(ReplaceDeviceUserForm form,CancellationToken ct)=>Run(async()=>await service.ReplaceDeviceUser(Actor,form,ct));
    [HttpGet] public async Task<IActionResult> BulkSync(int deviceId,CancellationToken ct)
    {
        try{return View(await service.BulkPage(Actor,deviceId,ct));}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(RequestRuleException error){TempData["Error"]=error.Message;return RedirectToAction("Index","Attendance");}
    }
    [HttpPost] public Task<IActionResult> StartBulkSync(BiometricBulkForm form,CancellationToken ct)=>Run(()=>service.StartBulk(Actor,form,ct));
    [HttpGet] public Task<IActionResult> BulkSyncStatus(Guid id,CancellationToken ct)=>Run(()=>service.BulkStatus(Actor,id,ct));
    [HttpPost] public Task<IActionResult> RetryBulkSync(Guid id,Guid clientRequestId,CancellationToken ct)=>Run(()=>service.RetryBulk(Actor,id,clientRequestId,ct));
    [HttpPost] public Task<IActionResult> ConfirmBulkOverwrite(Guid id,Guid operationId,Guid clientRequestId,CancellationToken ct)=>Run(()=>service.ConfirmBulkOverwrite(Actor,id,operationId,clientRequestId,ct));
    private async Task<IActionResult> Run(Func<Task<object>> action)
    {
        if(!ModelState.IsValid)return BadRequest(new {message="Dữ liệu không hợp lệ."});
        try{return Json(await action());}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(RequestRuleException e){return BadRequest(new{message=e.Message});}
        catch(DbUpdateConcurrencyException){return Conflict(new{message="Dữ liệu đã thay đổi. Vui lòng tải lại."});}
        catch(DbUpdateException e) when(e.InnerException is Microsoft.Data.SqlClient.SqlException {Number:2601 or 2627})
        {return Conflict(new{message=ControllerContext.ActionDescriptor.ActionName.Contains("Card",StringComparison.Ordinal)?"Số thẻ hoặc yêu cầu vừa được đăng ký đồng thời. Tải lại để đối chiếu; không ghi đè chủ thẻ.":"Thiết bị đang có phiên thu hoặc yêu cầu đã được gửi. Vui lòng tải lại trạng thái."});}
    }
    [HttpGet] public Task<IActionResult> Cards(int employeeId,CancellationToken ct)=>Run(()=>service.Cards(Actor,employeeId,ct));
    [HttpPost] public Task<IActionResult> SaveCard(SaveAttendanceCardForm form,CancellationToken ct)=>Run(()=>service.SaveCard(Actor,form,ct));
    [HttpPost] public Task<IActionResult> ReadCards(AttendanceCardCommandForm form,CancellationToken ct)=>Run(async()=>await service.CardCommand(Actor,"CardRead",form,ct));
    [HttpPost] public Task<IActionResult> SyncCard(AttendanceCardCommandForm form,CancellationToken ct)=>Run(async()=>await service.CardCommand(Actor,"CardSync",form,ct));
    [HttpPost] public Task<IActionResult> DeleteCard(DeleteAttendanceCardForm form,CancellationToken ct)=>Run(()=>service.DeleteCard(Actor,form,ct));
    [HttpPost] public Task<IActionResult> RetryDeleteCard(AttendanceCardCommandForm form,CancellationToken ct)=>Run(async()=>await service.CardCommand(Actor,"CardDelete",form,ct));
    [HttpGet]
    public async Task<IActionResult> Import(int? employeeId,int? deviceId,CancellationToken ct)
    {
        try{return View(await service.ImportPage(Actor,employeeId,deviceId,ct));}
        catch(UnauthorizedAccessException){return Forbid();}
        catch(RequestRuleException error){TempData["Error"]=error.Message;return RedirectToAction("Index","Attendance");}
    }
    [HttpPost] public Task<IActionResult> ReadUsers(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.ReadUsers(Actor,form,ct));
    [HttpGet] public Task<IActionResult> InventoryPreview(int employeeId,Guid id,CancellationToken ct)=>Run(async()=>await service.InventoryPreview(Actor,employeeId,id,ct));
    [HttpPost,RequestSizeLimit(2*1024*1024)] public Task<IActionResult> ImportUsers(int employeeId,[FromBody] BiometricImportForm form,CancellationToken ct)=>Run(async()=>await service.ImportUsers(Actor,employeeId,form,ct));
    [HttpPost] public Task<IActionResult> Pull(BiometricPullForm form,CancellationToken ct)=>Run(async()=>await service.Pull(Actor,form,ct));
    [HttpGet] public Task<IActionResult> PullResults(int employeeId,Guid id,CancellationToken ct)=>Run(()=>service.PullResults(Actor,employeeId,id,ct));
    [HttpGet] public Task<IActionResult> Profile(int employeeId,CancellationToken ct)=>Run(()=>service.Profile(Actor,employeeId,ct));
    [HttpGet] public Task<IActionResult> Devices(int employeeId,CancellationToken ct)=>Run(async()=>await service.Devices(Actor,employeeId,ct));
    [HttpGet] public Task<IActionResult> Status(int employeeId,Guid id,CancellationToken ct)=>Run(async()=>await service.Status(Actor,employeeId,id,ct));
    [HttpGet] public Task<IActionResult> History(int employeeId,CancellationToken ct)=>Run(()=>service.History(Actor,employeeId,ct));
    [HttpPost] public Task<IActionResult> Probe(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"Probe",form,ct));
    [HttpPost] public Task<IActionResult> Capture(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"Capture",form,ct));
    [HttpPost] public Task<IActionResult> Save(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"Save",form,ct));
    [HttpPost] public Task<IActionResult> Sync(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"Sync",form,ct));
    [HttpPost] public Task<IActionResult> SyncUser(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"SyncUser",form,ct));
    [HttpPost,RequestSizeLimit(6*1024*1024)]
    public Task<IActionResult> UploadFace(FaceUploadForm form,[FromServices] BiometricTemplateProtector protector,CancellationToken ct)
        =>Run(async()=>await service.UploadFace(Actor,form,protector,ct));
    [HttpPost] public Task<IActionResult> Delete(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"Delete",form,ct));
    [HttpPost] public Task<IActionResult> Cancel(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"Cancel",form,ct));
    [HttpPost] public Task<IActionResult> Discard(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"Discard",form,ct));
    [HttpPost] public Task<IActionResult> ConfirmStopped(BiometricCommandForm form,CancellationToken ct)=>Run(async()=>await service.Create(Actor,"ConfirmStopped",form,ct));
}
