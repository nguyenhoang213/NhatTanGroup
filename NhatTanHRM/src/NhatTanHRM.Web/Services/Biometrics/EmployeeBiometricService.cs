using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class EmployeeBiometricService(ApplicationDbContext db, BiometricAccess access, IBiometricWorkerClient worker)
{
    public static BiometricOperationView View(BiometricOperation op) => new(op.Id,op.Kind,op.State,op.Message,op.EmployeeId,
        op.DeviceId,op.FingerSlot,op.Quality,op.TemplateBytes,FingerSlots.InProgress(op.State),op.UpdatedAt);
    public static void Audit(ApplicationDbContext db, BiometricOperation op)
        => db.BiometricAudits.Add(new() {OperationId=op.Id,EmployeeId=op.EmployeeId,DeviceId=op.DeviceId,FingerSlot=op.FingerSlot,
            ActorUserId=op.ActorUserId,Action=op.Kind,State=op.State,Message=op.Message});

    public async Task<object> Profile(string actor, int employeeId, CancellationToken ct)
    {
        var (employee,_) = await access.Require(actor,employeeId,"Biometrics.View",null,ct);
        var devices = await Devices(actor,employeeId,ct);
        var allowedIds = devices.Select(x=>x.Id).ToArray();
        var fingers = await db.EmployeeBiometricTemplates.AsNoTracking().Where(x=>x.EmployeeId==employeeId && !x.IsDeleted).OrderBy(x=>x.FingerSlot).ToListAsync(ct);
        var fingerIds = fingers.Select(x=>x.Id).ToArray();
        var syncs = await db.BiometricDeviceSyncs.AsNoTracking().Where(x=>fingerIds.Contains(x.TemplateId)&&allowedIds.Contains(x.DeviceId))
            .Select(x=>new {x.TemplateId,x.DeviceId,x.DeviceEmployeeCode,x.Revision,x.State,x.Message,x.VerifiedAt}).ToListAsync(ct);
        var pending=await db.BiometricOperations.AsNoTracking().Where(x=>x.EmployeeId==employeeId&&x.ActorUserId==actor&&x.Kind=="Capture"&&x.LeaseDeviceId!=null)
            .OrderByDescending(x=>x.CreatedAt).FirstOrDefaultAsync(ct);
        string? mappedCode=null;
        try{mappedCode=await access.DeviceCode(employeeId,ct);}catch(RequestRuleException){ }
        var canRegister=await access.Allows(actor,"Biometrics.Register",employee,null,ct);
        var canDelete=await access.Allows(actor,"Biometrics.Delete",employee,null,ct);
        var canSync=await access.Allows(actor,"Biometrics.Sync",employee,null,ct);
        var records=fingers.Select(x=>new {x.Id,x.FingerSlot,fingerName=FingerSlots.Name(x.FingerSlot),x.SourceDeviceId,
            sourceDevice=devices.FirstOrDefault(d=>d.Id==x.SourceDeviceId)?.Name??"Thiết bị ngoài phạm vi",x.RegisteredAt,x.Revision,x.Quality,
            x.TemplateBytes,x.CompatibilityKey,x.DataFormat,x.DeletionRequested,devices=syncs.Where(s=>s.TemplateId==x.Id).Select(s=>new {s.DeviceId,s.DeviceEmployeeCode,s.State,s.Message,s.Revision,s.VerifiedAt})}).ToArray();
        return new {
            employeeId,employeeCode=employee.EmployeeCode,employeeName=employee.LastName+" "+employee.FirstName,deviceEmployeeCode=mappedCode,
            canRegister,canDelete,canSync,canReplaceDeviceUser=canRegister&&canDelete&&canSync,
            canHistory=await access.Allows(actor,"Biometrics.History",employee,null,ct),
            fingerprints=records.Where(x=>x.FingerSlot>0),face=records.SingleOrDefault(x=>x.FingerSlot==0),
            cardCount=await db.EmployeeAttendanceCards.AsNoTracking().CountAsync(x=>x.EmployeeId==employeeId&&!x.IsDeleted,ct),
            devices,activeCapture=pending==null?null:View(pending)
        };
    }

    public async Task<BiometricDeviceView[]> Devices(string actor,int employeeId,CancellationToken ct)
    {
        var (employee,_) = await access.Require(actor,employeeId,"Biometrics.View",null,ct);
        var devices = await db.AttendanceDevices.AsNoTracking().Include(x=>x.Branch).Where(x=>x.IsActive&&x.IsRegistered&&x.IsupDeviceId!=null).ToListAsync(ct);
        var caps = await db.BiometricDeviceCapabilities.AsNoTracking().ToDictionaryAsync(x=>x.DeviceId,ct);
        var bindings=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().Where(x=>x.EmployeeId==employeeId).ToDictionaryAsync(x=>x.DeviceId,ct);
        var operations=await db.BiometricOperations.AsNoTracking().Where(x=>x.EmployeeId==employeeId&&(x.Kind=="Sync"||x.Kind=="SyncUser"||x.Kind=="Save"||x.Kind=="Delete"||x.Kind=="Pull"||x.Kind=="ReplaceDeviceUser"))
            .OrderByDescending(x=>x.UpdatedAt).Take(1000).Select(x=>new{x.DeviceId,x.State,x.Message,x.Kind,x.FingerSlot}).ToListAsync(ct);
        var result = new List<BiometricDeviceView>();
        foreach(var device in devices)
        {
            if(!await access.Allows(actor,"Biometrics.View",employee,device,ct)) continue;
            caps.TryGetValue(device.Id,out var cap);
            // A live CMS session and a fresh biometric probe are separate facts. After a Worker
            // restart the terminal can reconnect before its biometric capabilities are re-probed.
            var online=device.IsupOnline&&device.IsupLastSeenAt>=DateTimeOffset.UtcNow.AddSeconds(-90)||
                cap is {Online:true}&&cap.CheckedAt>=DateTimeOffset.UtcNow.AddSeconds(-20);
            // The Worker probes the current authenticated session and invalidates it on reconnect.
            // Registry firmware may lag (especially in the isolated trial, which does not update it).
            // Every command probes again before side effects; template compatibility uses that result.
            var fresh=cap is {Online:true}&&online&&cap.CheckedAt>=DateTimeOffset.UtcNow.AddSeconds(-20)&&!string.IsNullOrWhiteSpace(cap.Model)&&!string.IsNullOrWhiteSpace(cap.Firmware);
            result.Add(new(device.Id,device.Name,device.IsupDeviceId!,fresh?cap!.Model:device.Model,device.IpAddress,device.BranchId,
                device.Branch?.BranchName??"Chưa gán chi nhánh",online,online&&fresh&&cap!.CaptureSupported,
                online&&fresh&&cap!.EnrollmentSupported,online&&fresh&&cap!.DeleteSupported,fresh,
                cap?.FingerMin??1,cap?.FingerMax??0,cap?.CompatibilityKey??"",cap?.Message??"Chưa kiểm tra khả năng hỗ trợ.",
                online&&fresh&&cap!.FaceCaptureSupported,online&&fresh&&cap!.FaceEnrollmentSupported,online&&fresh&&cap!.FaceDeleteSupported)
            {
                EmployeeDeviceCode=bindings.GetValueOrDefault(device.Id)?.State=="Cleared"?null:bindings.GetValueOrDefault(device.Id)?.DeviceEmployeeCode,
                CanSync=await access.Allows(actor,"Biometrics.Sync",employee,device,ct),
                IdentityState=bindings.GetValueOrDefault(device.Id)?.State??"Unassigned",
                LastSyncState=operations.FirstOrDefault(x=>x.DeviceId==device.Id)?.State??"",
                LastSyncKind=operations.FirstOrDefault(x=>x.DeviceId==device.Id)?.Kind??"",
                LastSyncFingerSlot=operations.FirstOrDefault(x=>x.DeviceId==device.Id)?.FingerSlot??0,
                LastSyncMessage=operations.FirstOrDefault(x=>x.DeviceId==device.Id)?.Message??bindings.GetValueOrDefault(device.Id)?.Message??"Chưa đồng bộ nhân viên trên máy này."
            });
        }
        return result.OrderBy(x=>x.BranchName).ThenBy(x=>x.Name).ToArray();
    }

    public async Task<BiometricOperationView> Create(string actor,string kind,BiometricCommandForm form,CancellationToken ct)
    {
        if(form.ActivateAttendanceAccess&&kind!="SyncUser")throw new RequestRuleException("Chỉ xác nhận quyền đầu đọc khi đồng bộ thông tin nhân viên.");
        if(form.ClientRequestId==Guid.Empty || form.FingerSlot is <0 or >10 || form.TimeoutSeconds is <3 or >30)
            throw new RequestRuleException("Dữ liệu hoặc mã yêu cầu không hợp lệ.");
        var (employee,device)=await access.Require(actor,form.EmployeeId,FingerSlots.Permission(kind),form.DeviceId,ct);
        if(kind=="Save")await access.Require(actor,form.EmployeeId,"Biometrics.Sync",null,ct);
        var repeated=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==form.ClientRequestId,ct);
        if(repeated!=null)
        {
            if(repeated.Kind!=kind||repeated.EmployeeId!=form.EmployeeId||repeated.DeviceId!=form.DeviceId||repeated.FingerSlot!=form.FingerSlot||
               repeated.CaptureOperationId!=form.CaptureOperationId||repeated.ConfirmOverwrite!=form.ConfirmOverwrite||repeated.DeleteAll!=form.DeleteAll||
               (kind=="SyncUser"&&repeated.ResultJson=="{\"activateAttendanceAccess\":true}")!=form.ActivateAttendanceAccess)
                throw new RequestRuleException("Mã yêu cầu đã được dùng cho thao tác khác.");
            if(repeated.State=="Queued") await worker.Notify(repeated.Id,actor,ct);
            return View(repeated);
        }
        if(device is not {IsActive:true,IsRegistered:true} || string.IsNullOrWhiteSpace(device.IsupDeviceId))
            throw new RequestRuleException("Thiết bị chưa được đăng ký ISUP hoặc đã ngừng hoạt động.");
        // Deletion is durable, including retries of never-applied/offline devices.
        // The Worker probes and verifies ownership/bytes before any native deletion.
        if(kind is "Capture" or "Save")
        {
            var cap=await db.BiometricDeviceCapabilities.AsNoTracking().SingleOrDefaultAsync(x=>x.DeviceId==device.Id,ct);
            if(cap is not {Online:true}||cap.CheckedAt<DateTimeOffset.UtcNow.AddSeconds(-20))throw new RequestRuleException("Thiết bị chưa được Worker xác nhận online. Hãy kiểm tra lại thiết bị.");
        }
        if(kind=="Capture" && !employee.isActive) throw new RequestRuleException("Nhân viên đã ngừng hoạt động.");
        var mapping=kind is "Probe" or "ReadUsers" or "Cancel" or "Discard" or "ConfirmStopped"?"":await access.DeviceCode(employee.EmployeeID,device.Id,ct);
        BiometricOperation? capture=null;
        var completedLocally=false;
        if(kind is "Save" or "Cancel" or "Discard" or "ConfirmStopped")
        {
            capture=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.Id==form.CaptureOperationId&&x.Kind=="Capture"&&
                x.ActorUserId==actor&&x.EmployeeId==form.EmployeeId&&x.DeviceId==form.DeviceId&&x.FingerSlot==form.FingerSlot,ct)
                ??throw new UnauthorizedAccessException();
            if(kind=="Save"&&capture.DeviceEmployeeCode!=mapping) throw new RequestRuleException("Ánh xạ chấm công đã thay đổi. Hủy phiên và thu lại.");
            if(kind!="Save") mapping=capture.DeviceEmployeeCode;
            if(kind=="Save"&&(capture.State!="Captured"||capture.ExpiresAt<DateTimeOffset.UtcNow||capture.PendingEncryptedTemplate==null))
                throw new RequestRuleException("Mẫu thu đã hết hạn hoặc phiên chưa hoàn tất.");
            if(kind=="Cancel") capture.CancelRequested=true;
            if(kind=="Cancel"&&capture.State=="Queued")
            {capture.State="Cancelled";capture.LeaseDeviceId=null;capture.Message="Đã hủy trước khi gửi lệnh thu.";completedLocally=true;}
            else if(kind is "Cancel" or "Discard"&&capture.State=="Captured")
            {capture.PendingEncryptedTemplate=null;capture.LeaseDeviceId=null;capture.State=kind=="Cancel"?"Cancelled":"Discarded";capture.Message="Phiên thu đã kết thúc; mẫu chờ đã được loại bỏ.";completedLocally=true;}
            else if(kind=="ConfirmStopped"&&capture.State=="StopUnconfirmed"&&form.ConfirmOverwrite)
            {capture.PendingEncryptedTemplate=null;capture.LeaseDeviceId=null;capture.State="StoppedByOperator";capture.Message="Người vận hành xác nhận trực tiếp thiết bị đã thoát chế độ thu.";completedLocally=true;}
            if(completedLocally){capture.UpdatedAt=DateTimeOffset.UtcNow;Audit(db,capture);}
        }
        var fingerprint=await db.EmployeeBiometricTemplates.SingleOrDefaultAsync(x=>x.EmployeeId==form.EmployeeId&&x.FingerSlot==form.FingerSlot,ct);
        var revision=fingerprint is {IsDeleted:false}?fingerprint.Revision:0;
        if(fingerprint?.DeletionRequested==true&&(kind is "Capture" or "Save" or "Sync"||kind=="Delete"&&form.DeleteAll))
            throw new RequestRuleException("Mẫu đang được xóa trên các máy. Chờ hoàn tất hoặc xử lý các máy còn lỗi trước khi tiếp tục.");
        if(kind=="Capture"&&form.ExpectedRevision!=revision) throw new DbUpdateConcurrencyException();
        if(kind is "Sync" or "Delete" && (fingerprint is not {IsDeleted:false}||form.ExpectedRevision!=revision))
            throw new RequestRuleException("Vân tay đã thay đổi. Tải lại trước khi thao tác.");
        var op=new BiometricOperation {ClientRequestId=form.ClientRequestId,ActorUserId=actor,EmployeeId=form.EmployeeId,
            DeviceId=form.DeviceId,DeviceEmployeeCode=mapping,Kind=kind,FingerSlot=form.FingerSlot,CaptureOperationId=capture?.Id,
            ConfirmOverwrite=form.ConfirmOverwrite,ExpectedRevision=capture?.ExpectedRevision??revision,TimeoutSeconds=form.TimeoutSeconds,
            LeaseDeviceId=kind=="Capture"?form.DeviceId:null,DeleteAll=kind=="Delete"&&form.DeleteAll};
        if(kind is "Sync" or "SyncUser" or "Delete" or "InspectDeviceUser"){op.AutoDispatch=true;op.ExpiresAt=DateTimeOffset.MaxValue;}
        if(kind is "Probe" or "ReadUsers")op.AutoDispatch=true;
        if(form.ActivateAttendanceAccess)op.ResultJson="{\"activateAttendanceAccess\":true}";
        if(op.DeleteAll){fingerprint!.DeletionRequested=true;op.AutoDispatch=true;op.ExpiresAt=DateTimeOffset.MaxValue;}
        if(completedLocally){op.State="Completed";op.Message=capture!.Message;}
        await using(var transaction=op.DeleteAll&&db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null)
        {
            db.BiometricOperations.Add(op);Audit(db,op);await db.SaveChangesAsync(ct);
            if(op.DeleteAll)await new BiometricAutoSync(db,access).EnqueueDeletion(op,fingerprint!,ct);
            if(transaction!=null)await transaction.CommitAsync(ct);
        }
        if(op.State=="Completed")return View(op);
        // A failed notification leaves an auditable Queued operation. Retry with the same request id.
        if(!await worker.Notify(op.Id,actor,ct)) return View(op) with {Message="Chưa liên lạc được Worker. Dùng Thử lại với cùng mã yêu cầu."};
        return View(op);
    }

    public async Task<BiometricOperationView> Status(string actor,int employeeId,Guid id,CancellationToken ct)
    {
        await access.Require(actor,employeeId,"Biometrics.View",null,ct);
        var op=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.EmployeeId==employeeId&&x.ActorUserId==actor,ct)
            ??throw new UnauthorizedAccessException();
        await access.Require(actor,employeeId,FingerSlots.Permission(op.Kind),op.DeviceId,ct);
        return View(op);
    }
    public async Task<object> History(string actor,int employeeId,CancellationToken ct)
    {
        await access.Require(actor,employeeId,"Biometrics.History",null,ct);
        var allowed=(await Devices(actor,employeeId,ct)).Select(x=>x.Id).ToArray();
        return await db.BiometricAudits.AsNoTracking().Where(x=>x.EmployeeId==employeeId&&allowed.Contains(x.DeviceId)).OrderByDescending(x=>x.Id).Take(100)
            .Select(x=>new {x.Id,x.OperationId,x.DeviceId,x.FingerSlot,x.ActorUserId,x.Action,x.State,x.Message,x.At}).ToListAsync(ct);
    }
}
