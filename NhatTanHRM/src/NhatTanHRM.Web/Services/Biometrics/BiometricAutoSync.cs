using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed class BiometricAutoSync(ApplicationDbContext db,BiometricAccess access)
{
    public static readonly string[] RemovedStates=["Deleted","NeverApplied","ReplacedExternally"];
    public async Task<bool> NeverApplied(EmployeeBiometricTemplate template,int deviceId,CancellationToken ct)
    {
        var verified=await db.BiometricDeviceSyncs.AnyAsync(x=>x.TemplateId==template.Id&&x.DeviceId==deviceId&&x.EncryptedVerifiedTemplate!=null,ct);
        // An older revision may have reached the device even if the current one did not.
        return !verified&&!await db.BiometricOperations.AnyAsync(x=>x.EmployeeId==template.EmployeeId&&(x.FingerSlot==template.FingerSlot||x.Kind=="ReplaceDeviceUser")&&
            x.DeviceId==deviceId&&x.NativeMutationStarted&&(x.Kind=="Save"||x.Kind=="Sync"||x.Kind=="ReplaceDeviceUser"),ct);
    }
    public async Task<bool> CompleteDeletion(EmployeeBiometricTemplate template,CancellationToken ct)
    {
        if(template.IsDeleted)return true;
        if(await db.BiometricDeviceSyncs.AnyAsync(x=>x.TemplateId==template.Id&&!RemovedStates.Contains(x.State),ct))return false;
        template.IsDeleted=true;template.DeletionRequested=false;template.EncryptedTemplate=[];template.Revision++;
        await db.SaveChangesAsync(ct);return true;
    }
    public async Task Enqueue(BiometricOperation source,EmployeeBiometricTemplate fingerprint,CancellationToken ct,bool skipSource=false)
    {
        var (employee,_)=await access.Require(source.ActorUserId,source.EmployeeId,"Biometrics.Sync",null,ct);
        var devices=await db.AttendanceDevices.AsNoTracking().Where(d=>d.IsActive&&d.IsRegistered&&d.IsupDeviceId!=null).ToListAsync(ct);
        foreach(var device in devices)
        {
            if(skipSource&&device.Id==source.DeviceId)continue;
            if(device.IsupDeviceId=="MCCTEST"&&await BiometricTestUserReset.IsHeld(db,device.Id,ct))continue;
            if(!await access.Allows(source.ActorUserId,"Biometrics.Sync",employee,device,ct))continue;
            if(await db.BiometricOperations.AnyAsync(x=>x.ParentOperationId==source.Id&&x.DeviceId==device.Id&&x.Kind=="Sync",ct))continue;
            var sync=await db.BiometricDeviceSyncs.SingleOrDefaultAsync(x=>x.TemplateId==fingerprint.Id&&x.DeviceId==device.Id,ct);
            if(sync==null){sync=new(){TemplateId=fingerprint.Id,DeviceId=device.Id};db.BiometricDeviceSyncs.Add(sync);}
            var destinationCode=await access.DeviceCode(source.EmployeeId,device.Id,ct);
            sync.DeviceEmployeeCode=destinationCode;sync.Revision=fingerprint.Revision;
            sync.State="Pending";
            var op=new BiometricOperation {ActorUserId=source.ActorUserId,ClientRequestId=Guid.NewGuid(),EmployeeId=source.EmployeeId,
                DeviceId=device.Id,DeviceEmployeeCode=destinationCode,FingerSlot=source.FingerSlot,Kind="Sync",ParentOperationId=source.Id,
                AutoDispatch=true,ExpectedRevision=fingerprint.Revision,ExpiresAt=DateTimeOffset.MaxValue,
                ConfirmOverwrite=source.Kind=="Save"&&device.Id==source.DeviceId&&source.ConfirmOverwrite,
                Message="Tự động đồng bộ sau khi lưu. Máy offline sẽ chờ kết nối; không tự ghi đè mẫu khác."};
            db.BiometricOperations.Add(op);EmployeeBiometricService.Audit(db,op);
        }
        await db.SaveChangesAsync(ct);
    }
    public async Task EnqueuePulledSample(BiometricOperation pull,EmployeeBiometricTemplate template,CancellationToken ct)
    {
        // A pull can contain eleven slots; each needs its own parent because the existing
        // child index allows only one command kind per parent/device. No schema change.
        var request=new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("pulled-sample|"+pull.Id+"|"+template.FingerSlot)).AsSpan(0,16));
        var parent=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.ActorUserId==pull.ActorUserId&&x.ClientRequestId==request,ct);
        if(parent==null)
        {
            parent=new(){ActorUserId=pull.ActorUserId,ClientRequestId=request,EmployeeId=pull.EmployeeId,DeviceId=pull.DeviceId,FingerSlot=template.FingerSlot,
                Kind="AutoSyncSample",State="Completed",ExpectedRevision=template.Revision,ExpiresAt=DateTimeOffset.MaxValue,
                ResultJson=System.Text.Json.JsonSerializer.Serialize(new{sourcePullOperationId=pull.Id,template.Id,template.FingerSlot,template.Revision}),
                Message="Đã lấy và xác minh mẫu từ máy nguồn; lập lệnh phân phối sang các máy khác."};
            db.BiometricOperations.Add(parent);EmployeeBiometricService.Audit(db,parent);
        }
        await Enqueue(parent,template,ct,skipSource:true);
    }
    public async Task EnqueuePulledCard(BiometricOperation source,EmployeeAttendanceCard card,CancellationToken ct)
    {
        var (employee,_)=await access.Require(source.ActorUserId,source.EmployeeId,"Biometrics.Sync",null,ct);
        if(!employee.isActive)throw new RequestRuleException("Nhân viên đã ngừng hoạt động; không phân phối thẻ.");
        foreach(var device in await db.AttendanceDevices.AsNoTracking().Where(x=>x.IsActive&&x.IsRegistered&&x.IsupDeviceId!=null&&x.Id!=source.DeviceId).ToArrayAsync(ct))
        {
            if(!await access.Allows(source.ActorUserId,"Biometrics.Sync",employee,device,ct))continue;
            if(device.IsupDeviceId=="MCCTEST"&&await BiometricTestUserReset.IsHeld(db,device.Id,ct))continue;
            var request=new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("pulled-card|"+source.Id+"|"+card.Id+"|"+device.Id)).AsSpan(0,16));
            if(await db.BiometricOperations.AnyAsync(x=>x.ActorUserId==source.ActorUserId&&x.ClientRequestId==request,ct))continue;
            var sync=await db.AttendanceCardDeviceSyncs.SingleOrDefaultAsync(x=>x.CardId==card.Id&&x.DeviceId==device.Id,ct);
            if(sync==null){sync=new(){CardId=card.Id,DeviceId=device.Id};db.AttendanceCardDeviceSyncs.Add(sync);}
            sync.Revision=card.Revision;sync.State="Pending";
            var op=new BiometricOperation{ActorUserId=source.ActorUserId,EmployeeId=source.EmployeeId,DeviceId=device.Id,CardId=card.Id,
                ClientRequestId=request,Kind="CardSync",ExpectedRevision=card.Revision,AutoDispatch=true,ExpiresAt=DateTimeOffset.MaxValue,
                ResultJson=System.Text.Json.JsonSerializer.Serialize(new{sourceReadOperationId=source.Id}),
                Message="Tự động đồng bộ thẻ đã xác minh từ máy nguồn; không chuyển chủ thẻ trên máy đích."};
            db.BiometricOperations.Add(op);EmployeeBiometricService.Audit(db,op);
        }
        await db.SaveChangesAsync(ct);
    }
    public async Task EnqueueDeletion(BiometricOperation source,EmployeeBiometricTemplate template,CancellationToken ct)
    {
        var (employee,_)=await access.Require(source.ActorUserId,source.EmployeeId,"Biometrics.Delete",null,ct);
        var pending=await db.BiometricOperations.Where(x=>x.EmployeeId==source.EmployeeId&&x.FingerSlot==source.FingerSlot&&x.Kind=="Sync"&&
            (x.State=="Queued"||x.State=="WaitingForDevice")).ToListAsync(ct);
        foreach(var op in pending){op.State="Superseded";op.Message="Đã yêu cầu xóa mẫu; hủy đồng bộ phiên bản này.";EmployeeBiometricService.Audit(db,op);}
        var rows=await db.BiometricDeviceSyncs.Where(x=>x.TemplateId==template.Id&&!RemovedStates.Contains(x.State)).ToListAsync(ct);
        var sourceNeedsDevice=false;
        foreach(var row in rows)
        {
            var device=await db.AttendanceDevices.AsNoTracking().SingleAsync(x=>x.Id==row.DeviceId,ct);
            if (!device.IsActive || !device.IsRegistered)
            {
                row.State="DeviceStopped";
                row.Message="Máy đã dừng hoạt động; không lập lệnh tự động. Chưa xác nhận xóa dữ liệu trên máy.";
                continue;
            }
            if(!await access.Allows(source.ActorUserId,"Biometrics.Delete",employee,device,ct))continue;
            if(await NeverApplied(template,row.DeviceId,ct))
            {row.State="NeverApplied";continue;}
            if(row.DeviceId==source.DeviceId){sourceNeedsDevice=true;continue;}
            if(await db.BiometricOperations.AnyAsync(x=>x.ParentOperationId==source.Id&&x.DeviceId==row.DeviceId&&x.Kind=="Delete",ct))continue;
            var deletion=new BiometricOperation {ActorUserId=source.ActorUserId,ClientRequestId=Guid.NewGuid(),EmployeeId=source.EmployeeId,
                DeviceId=row.DeviceId,DeviceEmployeeCode=row.DeviceEmployeeCode,FingerSlot=source.FingerSlot,Kind="Delete",ParentOperationId=source.Id,
                AutoDispatch=true,ExpectedRevision=template.Revision,ExpiresAt=DateTimeOffset.MaxValue,Message="Xóa mẫu đã quản lý; chờ thiết bị xác nhận."};
            db.BiometricOperations.Add(deletion);row.State="DeletionPending";EmployeeBiometricService.Audit(db,deletion);
        }
        await db.SaveChangesAsync(ct);
        if(await CompleteDeletion(template,ct))
        {
            source.State="Completed";source.Message="Mẫu chưa từng gửi đến thiết bị; đã hủy đồng bộ và xóa dữ liệu mã hóa trung tâm.";
            EmployeeBiometricService.Audit(db,source);await db.SaveChangesAsync(ct);
        }
        else if(!sourceNeedsDevice)
        {
            source.State="Completed";source.Message="Đã ghi nhận yêu cầu xóa trên các máy đã nhận mẫu. Bỏ qua máy chưa từng nhận mẫu; máy offline sẽ chờ kết nối lại.";
            EmployeeBiometricService.Audit(db,source);await db.SaveChangesAsync(ct);
        }
    }
}
