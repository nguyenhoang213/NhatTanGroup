using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed class DeviceUserReplacementPlan
{
    public string OldName {get;set;}="";
    public string NewName {get;set;}="";
    public string Code {get;set;}="";
    public string Serial {get;set;}="";
    public Dictionary<int,int> Versions {get;set;}=[];
    public int Unsupported {get;set;}
    public string Stage {get;set;}="Preview";
    public bool SourceBindingReleased {get;set;}
    public string SourceCode {get;set;}="";
    public List<BiometricTestUserReset.HistoricalBinding> History {get;set;}=[];
}
public sealed class ReplaceDeviceUserForm
{
    public int EmployeeId {get;set;}
    public int DeviceId {get;set;}
    public Guid PreviewId {get;set;}
    public Guid ClientRequestId {get;set;}
    public bool ConfirmReplacement {get;set;}
}
public sealed partial class EmployeeBiometricService
{
    private async Task RequireReplacement(string actor,int employeeId,int deviceId,CancellationToken ct)
    {
        foreach(var permission in new[]{"Biometrics.Sync","Biometrics.Delete","Biometrics.Register"})await access.Require(actor,employeeId,permission,deviceId,ct);
    }
    public async Task<BiometricOperationView> InspectReplacement(string actor,BiometricCommandForm form,CancellationToken ct)
    {
        await RequireReplacement(actor,form.EmployeeId,form.DeviceId,ct);
        return await Create(actor,"InspectDeviceUser",form,ct);
    }
    public async Task<object> ReplacementPreview(string actor,int employeeId,Guid id,CancellationToken ct)
    {
        var op=await db.BiometricOperations.AsNoTracking().SingleAsync(x=>x.Id==id&&x.ActorUserId==actor&&x.EmployeeId==employeeId&&x.Kind=="InspectDeviceUser",ct);
        await RequireReplacement(actor,employeeId,op.DeviceId,ct);
        if(op.State!="Completed"||op.UpdatedAt<DateTimeOffset.UtcNow.AddMinutes(-5))throw new RequestRuleException("Cần đọc lại nhân viên đang có trên máy trước khi thay.");
        var plan=JsonSerializer.Deserialize<DeviceUserReplacementPlan>(op.ResultJson!)!;
        return new{op.Id,op.DeviceId,plan.Code,plan.OldName,plan.NewName,fingerprints=plan.Versions.Keys.Count(x=>x>0),face=plan.Versions.ContainsKey(0),plan.Unsupported};
    }
    public async Task<BiometricOperationView> ReplaceDeviceUser(string actor,ReplaceDeviceUserForm form,CancellationToken ct)
    {
        await RequireReplacement(actor,form.EmployeeId,form.DeviceId,ct);
        if(!form.ConfirmReplacement||form.ClientRequestId==Guid.Empty)throw new RequestRuleException("Cần xác nhận xóa hồ sơ và toàn bộ sinh trắc học cũ trên đúng máy.");
        var prior=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==form.ClientRequestId,ct);
        if(prior!=null)
        {
            if(prior.Kind!="ReplaceDeviceUser"||prior.EmployeeId!=form.EmployeeId||prior.DeviceId!=form.DeviceId||prior.CaptureOperationId!=form.PreviewId)throw new RequestRuleException("Mã xác nhận đã dùng cho yêu cầu khác.");
            return View(prior);
        }
        var preview=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==form.PreviewId&&x.ActorUserId==actor&&x.EmployeeId==form.EmployeeId&&x.DeviceId==form.DeviceId&&x.Kind=="InspectDeviceUser"&&x.State=="Completed",ct);
        if(preview?.ResultJson==null||preview.UpdatedAt<DateTimeOffset.UtcNow.AddMinutes(-5))throw new RequestRuleException("Thông tin nhân viên cũ đã hết hạn; đọc lại trước khi xác nhận.");
        var plan=JsonSerializer.Deserialize<DeviceUserReplacementPlan>(preview.ResultJson)!;
        if(plan.OldName==plan.NewName)throw new RequestRuleException("Máy đã có đúng nhân viên; dùng đồng bộ mẫu, không xóa hồ sơ.");
        if(await access.DeviceCode(form.EmployeeId,form.DeviceId,ct)!=plan.Code)throw new RequestRuleException("ID đã thay đổi; cần đối chiếu lại.");
        var current=await db.EmployeeBiometricTemplates.Where(x=>x.EmployeeId==form.EmployeeId&&!x.IsDeleted&&!x.DeletionRequested).ToDictionaryAsync(x=>x.FingerSlot,x=>x.Revision,ct);
        if(current.Count!=plan.Versions.Count||current.Any(x=>!plan.Versions.TryGetValue(x.Key,out var revision)||revision!=x.Value))throw new RequestRuleException("Mẫu server đã thay đổi; cần đọc lại trước khi thay nhân viên.");
        var op=new BiometricOperation{ActorUserId=actor,EmployeeId=form.EmployeeId,DeviceId=form.DeviceId,DeviceEmployeeCode=plan.Code,
            Kind="ReplaceDeviceUser",ClientRequestId=form.ClientRequestId,CaptureOperationId=preview.Id,ConfirmOverwrite=true,
            ResultJson=preview.ResultJson,AutoDispatch=true,ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(5),Message="Đã xác nhận thay nhân viên trên đúng máy; đang chờ đọc lại đối chiếu trước khi xóa."};
        db.BiometricOperations.Add(op);Audit(db,op);await db.SaveChangesAsync(ct);await worker.Notify(op.Id,actor,ct);return View(op);
    }
}
