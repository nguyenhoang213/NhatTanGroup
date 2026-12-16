using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

// Worker-only orchestration. The Web registers neither this processor nor a device transport.
public sealed partial class BiometricCommandProcessor(ApplicationDbContext db,BiometricAccess access,
    BiometricTemplateProtector protector,IBiometricDeviceTransport transport,BiometricAutoSync autoSync)
{
    private async Task State(BiometricOperation op,string state,string message,CancellationToken ct)
    {
        op.State=state;op.Message=message;op.UpdatedAt=DateTimeOffset.UtcNow;
        EmployeeBiometricService.Audit(db,op);await db.SaveChangesAsync(ct);
    }
    public async Task Run(Guid id,string actor,Guid instance,CancellationToken ct)
    {
        using var operationScope=transport.BeginOperation(ct);
        var op=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.Id==id&&x.ActorUserId==actor,ct);
        if(op==null||op.State!="Queued")return;
        await using var deviceLock=await BiometricDeviceCommandLock.Acquire(db,op.DeviceId,ct);
        await db.Entry(op).ReloadAsync(ct);
        if(op.State!="Queued")return;
        var captureStarted=false;
        var captureEnded=false;
        try
        {
            var (employee,device)=await access.Require(actor,op.EmployeeId,FingerSlots.Permission(op.Kind),op.DeviceId,ct);
            if(op.ExpiresAt<DateTimeOffset.UtcNow)throw new RequestRuleException("Yêu cầu đã hết hạn.");
            if(device is not {IsActive:true,IsRegistered:true}||string.IsNullOrWhiteSpace(device.IsupDeviceId))throw new RequestRuleException("Thiết bị không hoạt động.");
            if(!employee.isActive&&op.Kind is "Sync" or "SyncUser" or "Save" or "Capture" or "CardSync" or "ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser")throw new RequestRuleException("Nhân viên đã ngừng hoạt động; không ghi dữ liệu xuống máy.");
            if(device.IsupDeviceId=="MCCTEST"&&op.Kind is not ("ClearTestUsers" or "Probe" or "ReadUsers")&&
                await BiometricTestUserReset.IsHeld(db,device.Id,ct))
                throw new RequestRuleException("MCCTEST đang được dọn hoặc đã xóa toàn bộ ID theo yêu cầu. Dừng ghi lại dữ liệu vào máy test; cần mở lại đồng bộ rõ ràng sau khi đối chiếu ID chung.");
            op.WorkerInstanceId=instance;
            await State(op,"Running","Worker đang kiểm tra yêu cầu.",ct);
            if(op.Kind is "Cancel" or "Discard" or "ConfirmStopped")
            {await EndCapture(op,ct);return;}
            if(op.Kind=="Delete")
            {
                var deleting=await db.EmployeeBiometricTemplates.SingleOrDefaultAsync(x=>x.EmployeeId==op.EmployeeId&&x.FingerSlot==op.FingerSlot,ct);
                if(deleting is {IsDeleted:false}&&deleting.Revision==op.ExpectedRevision&&await autoSync.NeverApplied(deleting,op.DeviceId,ct))
                {
                    var untouched=await db.BiometricDeviceSyncs.SingleOrDefaultAsync(x=>x.TemplateId==deleting.Id&&x.DeviceId==op.DeviceId,ct);
                    if(untouched!=null){untouched.State="NeverApplied";untouched.Message="Máy chưa từng nhận mẫu này từ hệ thống; không gửi lệnh xóa.";}
                    await db.SaveChangesAsync(ct);
                    await autoSync.CompleteDeletion(deleting,ct);
                    await State(op,"Completed","Đã bỏ qua máy chưa từng nhận mẫu; giữ nguyên mọi mẫu đang có trên máy.",ct);return;
                }
            }
            if(await db.BiometricOperations.AnyAsync(x=>x.LeaseDeviceId==op.DeviceId&&x.Id!=op.Id&&x.Id!=op.CaptureOperationId,ct))
                throw new RequestRuleException("Thiết bị đang có một phiên thu khác chưa kết thúc.");
            var deviceId=device.IsupDeviceId!;
            var generation=transport.Generation(deviceId);
            op.DeviceGeneration=generation;
            if(AttendanceCardNumbers.Command(op.Kind))
            {await ProcessCard(op,employee,device,generation,ct);return;}
            var cap=transport.Probe(deviceId,generation);cap.DeviceId=device.Id;
            var previousCap=await db.BiometricDeviceCapabilities.FindAsync([device.Id],ct);
            if(previousCap==null)db.BiometricDeviceCapabilities.Add(cap);
            else
            {
                var version=previousCap.RowVersion;
                db.Entry(previousCap).CurrentValues.SetValues(cap);
                previousCap.RowVersion=version;
            }
            await db.SaveChangesAsync(ct);
            if(op.Kind is "InspectDeviceUser" or "ReplaceDeviceUser")
            {await ReplaceDeviceUser(op,employee,device,generation,cap,ct);return;}
            if(op.Kind=="ClearTestUsers")
            {await ClearTestUsers(op,device,generation,ct);return;}
            if(op.Kind is "ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser")
            {await ChangeEmptyUserId(op,employee,device,generation,cap,ct);return;}
            if(op.Kind=="ReadUsers")
            {await ReadInventory(op,device,generation,ct);return;}
            if(op.Kind=="Pull")
            {await PullFromDevice(op,employee,device,generation,cap,ct);return;}
            if(op.Kind=="Probe")
            {
                // Verify the read-only prerequisites against this employee as well as feature flags.
                // Only presence metadata is retained; device responses/templates are never logged.
                string? identityMessage=null;
                try
                {
                    var code=await access.DeviceCode(op.EmployeeId,device.Id,ct);
                    if(string.IsNullOrWhiteSpace(code))throw new RequestRuleException("Chưa có ID trên máy này; Worker sẽ giữ ID riêng an toàn khi bắt đầu đồng bộ.");
                    var user=transport.ReadUser(deviceId,generation,code);
                    if(user!=null)identityMessage=" Tên đang lưu trên máy cho ID "+code+": "+user.Name[..Math.Min(user.Name.Length,100)]+". "+transport.RecognitionStatus(deviceId,generation,code,op.FingerSlot);
                    var record=transport.Inspect(deviceId,generation,code,op.FingerSlot,null);
                    cap.Message+=" Kiểm tra dữ liệu: nhân viên "+(user!=null?"đã có":"chưa có")+", mẫu tại vị trí chọn "+(record.Exists?"đã có":"chưa có")+".";
                }
                catch(RequestRuleException rule){cap.Message+=" Chưa xác nhận bước đọc dữ liệu: "+rule.Message;}
                cap.Message=cap.Message[..Math.Min(cap.Message.Length,500)];
                if(previousCap!=null)previousCap.Message=cap.Message;
                // A device capability is shared across employee profiles. Keep the actual
                // user's name only on this employee's authorized operation, never on the cap.
                var probeMessage=cap.Message+identityMessage;
                await State(op,"Completed",probeMessage[..Math.Min(probeMessage.Length,500)],ct);return;
            }
            if(op.Kind=="SyncUser"&&op.ConfirmOverwrite)await ConfirmUserName(op,employee,device,generation,ct);
            var identities=new BiometricDeviceIdentity(db,transport);
            var binding=await identities.Reserve(employee,device,generation,ct);
            if(op.NativeMutationStarted&&!string.IsNullOrEmpty(op.DeviceEmployeeCode)&&op.DeviceEmployeeCode!=binding.DeviceEmployeeCode)
                throw new RequestRuleException("ID của lệnh đã gửi khác ID đang giữ. Dừng để đối chiếu, không ghi sang ID khác.");
            op.DeviceEmployeeCode=binding.DeviceEmployeeCode;
            await db.SaveChangesAsync(ct);
            if(op.Kind=="SyncUser")
            {
                op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
                await identities.EnsureUser(binding,device,generation,ct);
                if(op.ResultJson=="{\"activateAttendanceAccess\":true}")
                {
                    if(!employee.isActive)throw new RequestRuleException("Nhân viên đã ngừng hoạt động; không cấp quyền đầu đọc.");
                    await identities.Verify(binding,device,generation,ct);
                    var owner=transport.ReadUser(deviceId,generation,binding.DeviceEmployeeCode)??throw new RequestRuleException("Chưa đọc được chủ sở hữu ID.");
                    db.AuditLogs.Add(new(){EmployeeID=op.EmployeeId,UserID=actor,Action="ActivateRequested",EntityName="DeviceAttendanceAccess",EntityID=device.Id+":"+binding.DeviceEmployeeCode});
                    await db.SaveChangesAsync(ct);
                    transport.ActivateAttendanceAccess(deviceId,generation,binding.DeviceEmployeeCode,owner.Name);
                    db.AuditLogs.Add(new(){EmployeeID=op.EmployeeId,UserID=actor,Action="ActivateConfirmed",EntityName="DeviceAttendanceAccess",EntityID=device.Id+":"+binding.DeviceEmployeeCode});
                }
                var desiredName=BiometricIdentity.Name(employee);
                var currentUser=transport.ReadUser(deviceId,generation,binding.DeviceEmployeeCode)??throw new RequestRuleException("Chưa đọc lại được nhân viên trên máy.");
                if(currentUser.Name!=desiredName)
                {
                    await identities.Verify(binding,device,generation,ct);
                    binding.AcceptedLegacyName=currentUser.Name;binding.IdentityName=desiredName;
                    db.AuditLogs.Add(new(){EmployeeID=op.EmployeeId,UserID=actor,Action="RenameRequested",EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),
                        OldValues=System.Text.Json.JsonSerializer.Serialize(new{name=currentUser.Name}),NewValues=System.Text.Json.JsonSerializer.Serialize(new{name=desiredName})});
                    await db.SaveChangesAsync(ct);
                    transport.RenameUser(deviceId,generation,binding.DeviceEmployeeCode,currentUser.Name,desiredName);
                    await identities.Verify(binding,device,generation,ct);
                    db.AuditLogs.Add(new(){EmployeeID=op.EmployeeId,UserID=actor,Action="RenameConfirmed",EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),
                        NewValues=System.Text.Json.JsonSerializer.Serialize(new{deviceId=op.DeviceId,binding.DeviceEmployeeCode,name=desiredName})});
                }
                await State(op,"Completed","Đã xác minh thông tin nhân viên trên máy với ID "+binding.DeviceEmployeeCode+". Không thay nhân viên hoặc quyền truy cập đang có.",ct);
                return;
            }
            var face=op.FingerSlot==0;
            if(op.Kind=="Capture"&&(face?!cap.FaceCaptureSupported:!cap.CaptureSupported||op.FingerSlot<cap.FingerMin||op.FingerSlot>cap.FingerMax))
                throw new RequestRuleException(face?"Thiết bị không hỗ trợ thu khuôn mặt.":"Thiết bị không hỗ trợ thu vị trí ngón tay này.");
            if(!face&&(op.FingerSlot<cap.FingerMin||op.FingerSlot>cap.FingerMax))throw new RequestRuleException("Chưa xác nhận được giới hạn vị trí ngón tay trên máy đích.");
            if(op.Kind=="Capture")
            {
                if(!employee.isActive)throw new RequestRuleException("Nhân viên đã ngừng hoạt động.");
                var userExists=transport.UserExists(deviceId,generation,op.DeviceEmployeeCode);
                var remote=userExists?transport.Inspect(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,null):(false,false);
                await db.Entry(op).ReloadAsync(ct);
                if(op.CancelRequested){op.LeaseDeviceId=null;await State(op,"Cancelled","Đã hủy trước khi gửi lệnh thu.",ct);return;}
                await State(op,"WaitingForFinger",face?"Nhìn thẳng vào camera thiết bị và làm theo hướng dẫn. Mẫu đã có sẽ cần xác nhận trước khi thay thế.":remote.Item1?"Đặt ngón tay lên cảm biến. Vị trí này đã có mẫu trên máy; cần xác nhận ghi đè khi lưu.":
                    userExists?"Đặt ngón tay lên cảm biến, làm theo hướng dẫn trên máy.":"Đặt ngón tay lên cảm biến. Nhân viên sẽ được thêm vào máy khi bạn xác nhận lưu.",ct);
                captureStarted=true;
                using var result=transport.Capture(deviceId,generation,op.FingerSlot,op.TimeoutSeconds,progress=>
                {
                    db.Entry(op).Reload();
                    if(op.CancelRequested)throw new RequestRuleException("Đã yêu cầu hủy, chưa xác nhận thiết bị kết thúc thu.");
                    op.Message=$"Thiết bị báo tiến độ thu khuôn mặt: {progress}%.";op.UpdatedAt=DateTimeOffset.UtcNow;db.SaveChanges();
                });
                captureEnded=true;
                await db.Entry(op).ReloadAsync(ct);
                if(op.CancelRequested){op.LeaseDeviceId=null;await State(op,"Cancelled","Thiết bị đã trả kết quả cuối; mẫu đã bị loại bỏ theo yêu cầu hủy.",ct);return;}
                if(transport.Generation(deviceId)!=generation)throw new RequestRuleException("Thiết bị đã kết nối lại. Không sử dụng mẫu của phiên cũ.");
                op.PendingEncryptedTemplate=protector.Protect(op.EmployeeId,op.FingerSlot,result.Template);
                op.TemplateBytes=result.Template.Length;op.Quality=result.Quality;op.CompatibilityKey=cap.CompatibilityKey;
                op.DataFormat=result.Format;
                op.ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(10);
                await State(op,"Captured","Đã thu thành công. Chọn Lưu vân tay hoặc Thu thập lại. Mẫu chờ xác nhận hết hạn sau 10 phút.",ct);
                return;
            }
            if(op.Kind!="Delete"&&(face?!cap.FaceEnrollmentSupported:!cap.EnrollmentSupported))throw new RequestRuleException("Chưa xác nhận thiết bị hỗ trợ ghi loại sinh trắc học này.");
            var fingerprint=await db.EmployeeBiometricTemplates.SingleOrDefaultAsync(x=>x.EmployeeId==op.EmployeeId&&x.FingerSlot==op.FingerSlot,ct);
            if(fingerprint?.DeletionRequested==true&&op.Kind!="Delete")throw new RequestRuleException("Mẫu đang được xóa; không gửi thêm lệnh đăng ký hoặc đồng bộ.");
            BiometricOperation? capture=null;
            if(op.Kind=="Save")
            {
                await access.Require(actor,op.EmployeeId,"Biometrics.Sync",null,ct);
                capture=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.Id==op.CaptureOperationId&&x.Kind=="Capture"&&x.ActorUserId==actor&&
                    x.EmployeeId==op.EmployeeId&&x.DeviceId==op.DeviceId&&x.FingerSlot==op.FingerSlot,ct)??throw new UnauthorizedAccessException();
                if(capture.State!="Captured"||capture.PendingEncryptedTemplate==null||capture.ExpiresAt<DateTimeOffset.UtcNow)
                    throw new RequestRuleException("Mẫu chờ đã hết hạn hoặc đã được dùng.");
                if(capture.CompatibilityKey!=cap.CompatibilityKey)throw new RequestRuleException("Firmware đã thay đổi. Cần thu lại vân tay.");
                var currentRevision=fingerprint is {IsDeleted:false}?fingerprint.Revision:0;
                if(currentRevision!=capture.ExpectedRevision)throw new DbUpdateConcurrencyException();
                if(currentRevision>0&&!op.ConfirmOverwrite)throw new RequestRuleException("Cần xác nhận thay thế mẫu vân tay đã lưu.");
                using var staged=new CapturedBiometricTemplate(protector.Unprotect(op.EmployeeId,op.FingerSlot,capture.PendingEncryptedTemplate),capture.Quality);
                var existing=transport.Inspect(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,staged.Template);
                if(existing.Item1&&!existing.Item2&&!op.ConfirmOverwrite)
                {await State(op,"OverwriteConfirmationRequired","Máy đã có mẫu khác ở vị trí này. Chưa ghi đè; cần xác nhận riêng.",ct);return;}
                // Commit the confirmed central revision and every destination job together.
                // A crash cannot leave a saved sample without its automatic synchronization jobs.
                await using var transaction=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
                if(fingerprint==null){fingerprint=new(){EmployeeId=op.EmployeeId,FingerSlot=op.FingerSlot};db.EmployeeBiometricTemplates.Add(fingerprint);}
                else fingerprint.Revision++;
                fingerprint.IsDeleted=false;fingerprint.EncryptedTemplate=protector.Protect(op.EmployeeId,op.FingerSlot,staged.Template);
                fingerprint.SourceDeviceId=op.DeviceId;fingerprint.CompatibilityKey=capture.CompatibilityKey;fingerprint.TemplateBytes=capture.TemplateBytes;
                fingerprint.Quality=capture.Quality;fingerprint.RegisteredAt=DateTimeOffset.UtcNow;fingerprint.RegisteredBy=actor;
                fingerprint.DataFormat=capture.DataFormat;
                var prior=await db.BiometricDeviceSyncs.Where(x=>x.TemplateId==fingerprint.Id&&x.State!="Deleted").ToListAsync(ct);
                foreach(var row in prior)row.State="Outdated";
                capture.PendingEncryptedTemplate=null;capture.LeaseDeviceId=null;capture.State="Saved";capture.UpdatedAt=DateTimeOffset.UtcNow;
                EmployeeBiometricService.Audit(db,capture);
                // Persist the user-confirmed encrypted sample before any remote mutation, so an uncertain
                // write can be reconciled/retried without losing the template after a process crash.
                await State(op,"Saving","Đã lưu mẫu mã hóa; đang ghi vào thiết bị và chờ đọc lại xác nhận.",ct);
                await autoSync.Enqueue(op,fingerprint,ct);
                op.ExpectedRevision=fingerprint.Revision;
                await db.SaveChangesAsync(ct);
                if(transaction!=null)await transaction.CommitAsync(ct);
            }
            if(fingerprint is not {IsDeleted:false}||op.Kind!="Save"&&fingerprint.Revision!=op.ExpectedRevision)
                throw new RequestRuleException("Mẫu trung tâm đã thay đổi. Tải lại trạng thái trước khi thao tác.");
            if(op.Kind!="Delete"&&!BiometricCompatibility.Allows(fingerprint,cap))
                throw new RequestRuleException(fingerprint.FingerSlot>0?"Máy chưa hỗ trợ định dạng vân tay hoặc vị trí ngón được chọn.":"Chưa xác nhận tương thích mẫu khuôn mặt giữa nguồn và máy đích.");
            var sync=await db.BiometricDeviceSyncs.SingleOrDefaultAsync(x=>x.TemplateId==fingerprint.Id&&x.DeviceId==op.DeviceId,ct);
            if(sync==null){sync=new(){Fingerprint=fingerprint,DeviceId=op.DeviceId};db.BiometricDeviceSyncs.Add(sync);}
            sync.DeviceEmployeeCode=op.DeviceEmployeeCode;sync.Revision=fingerprint.Revision;sync.State=op.Kind=="Delete"?"Deleting":"Applying";
            await db.SaveChangesAsync(ct);
            var expectedCipher=op.Kind=="Delete"&&sync.EncryptedVerifiedTemplate!=null?sync.EncryptedVerifiedTemplate:fingerprint.EncryptedTemplate;
            using var sample=new CapturedBiometricTemplate(protector.Unprotect(op.EmployeeId,op.FingerSlot,expectedCipher),fingerprint.Quality);
            var before=transport.Inspect(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,sample.Template);
            // Recheck grants immediately before side effects, not just when the request was queued.
            await access.Require(actor,op.EmployeeId,FingerSlots.Permission(op.Kind),op.DeviceId,ct);
            if(op.Kind!="Delete"&&await db.EmployeeBiometricTemplates.AsNoTracking().AnyAsync(x=>x.Id==fingerprint.Id&&x.DeletionRequested,ct))
                throw new RequestRuleException("Đã có yêu cầu xóa mẫu. Không gửi lệnh ghi mới.");
            if(op.Kind=="Delete")
            {
                if(before.Item1&&!before.Item2)
                {
                    // The managed bytes are no longer in this slot. Preserve the replacement
                    // and finish removing only this central sample and its managed copies.
                    sync.State="ReplacedExternally";sync.Message="Máy đang có mẫu khác; giữ nguyên mẫu đó, không gửi lệnh xóa.";
                    sync.VerifiedAt=DateTimeOffset.UtcNow;sync.EncryptedVerifiedTemplate=null;
                    await db.SaveChangesAsync(ct);await autoSync.CompleteDeletion(fingerprint,ct);
                    await State(op,"Completed","Bản mẫu đã quản lý không còn ở vị trí này. Giữ nguyên mẫu khác trên máy; đã kết thúc xử lý bản cũ.",ct);return;
                }
                if(before.Item1)
                {
                    if(face?!cap.FaceDeleteSupported:!cap.DeleteSupported)throw new RequestRuleException("Thiết bị không hỗ trợ xóa riêng mẫu này.");
                    await identities.Verify(binding,device,generation,ct);op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);transport.Delete(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,cap);
                }
            }
            else if(!before.Item2)
            {
                if(before.Item1&&!op.ConfirmOverwrite)
                {sync.State="Conflict";await State(op,"OverwriteConfirmationRequired","Máy đích đã có mẫu khác. Chưa ghi đè; cần xác nhận rõ máy đích.",ct);return;}
                if(before.Item1&&!(face?cap.FaceEnrollmentSupported:cap.OverwriteSupported)&&!cap.DeleteSupported)
                    throw new RequestRuleException("Firmware không hỗ trợ thay thế hoặc xóa riêng mẫu đang có.");
                op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
                if(await db.EmployeeBiometricTemplates.AsNoTracking().AnyAsync(x=>x.Id==fingerprint.Id&&x.DeletionRequested,ct))
                    throw new RequestRuleException("Đã có yêu cầu xóa mẫu; không gửi lệnh ghi mới.");
                if(before.Item1&&!face&&!cap.OverwriteSupported)
                {
                    // Consent is scoped to this employee, slot and device; preserve the last verified
                    // encrypted version until the replacement has been verified successfully.
                    await identities.Verify(binding,device,generation,ct);
                    transport.Delete(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,cap);
                    if(transport.Inspect(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,null).Exists)
                        throw new RequestRuleException("Chưa xác nhận xóa riêng mẫu cũ; không ghi mẫu thay thế.");
                }
                await identities.EnsureUser(binding,device,generation,ct);
                await identities.Verify(binding,device,generation,ct);
                if(!await db.EmployeeBiometricTemplates.AsNoTracking().AnyAsync(x=>x.Id==fingerprint.Id&&x.Revision==op.ExpectedRevision&&!x.DeletionRequested&&!x.IsDeleted,ct))
                {await State(op,"Superseded","Mẫu đã thay đổi trong khi chuẩn bị ghi; không gửi phiên bản cũ.",ct);return;}
                transport.Write(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,sample.Template,cap);
            }
            await State(op,"Verifying","Đang đọc lại đúng mã nhân viên và vị trí ngón tay từ thiết bị.",ct);
            var verified=false;
            var until=DateTimeOffset.UtcNow.AddSeconds(20);
            do
            {
                var check=transport.Inspect(deviceId,generation,op.DeviceEmployeeCode,op.FingerSlot,sample.Template);
                verified=op.Kind=="Delete"?!check.Item1:transport.UserExists(deviceId,generation,op.DeviceEmployeeCode)&&check.Item2;
                if(!verified)await Task.Delay(750,ct);
            }while(!verified&&DateTimeOffset.UtcNow<until);
            if(!verified){sync.State="VerificationRequired";await State(op,"VerificationRequired","Chưa xác nhận kết quả trên máy. Không báo thành công; có thể thử lại an toàn.",ct);return;}
            sync.State=op.Kind=="Delete"?"Deleted":"Synced";sync.VerifiedAt=DateTimeOffset.UtcNow;
            sync.Message=op.Kind=="Delete"?"Đã xác nhận xóa đúng mẫu trên máy.":"Đã đọc lại đúng ID, nhân viên và mẫu sinh trắc học.";
            sync.EncryptedVerifiedTemplate=op.Kind=="Delete"?null:fingerprint.EncryptedTemplate.ToArray();
            if(op.Kind=="Delete"){await db.SaveChangesAsync(ct);await autoSync.CompleteDeletion(fingerprint,ct);}
            await State(op,"Completed",op.Kind=="Delete"?"Đã đọc lại và xác nhận vị trí vân tay không còn trên thiết bị.":"Đã đọc lại đúng mẫu, đúng mã nhân viên và vị trí ngón tay trên thiết bị.",ct);
        }
        catch(Exception error) when(error is not OperationCanceledException)
        {
            // Never log device payloads, SDK exception text, templates or ciphertext.
            // A rejected SQL RowVersion must not be retried by the error-state SaveChanges.
            // Reload a clean graph so that reporting the conflict cannot repeat stale mutations.
            if(error is DbUpdateException||AttendanceCardNumbers.Command(op.Kind))
            {
                var operationId=op.Id;
                db.ChangeTracker.Clear();
                op=await db.BiometricOperations.SingleAsync(x=>x.Id==operationId,ct);
            }
            await db.Entry(op).ReloadAsync(ct);
            if(op.State is "Cancelled" or "Discarded" or "StoppedByOperator" or "Expired")return;
            if(error is DeviceCaptureEndedException)captureEnded=true;
            if(op.Kind=="Capture"&&captureEnded&&op.CancelRequested)
            {op.LeaseDeviceId=null;await State(op,"Cancelled","Thiết bị đã xác nhận phiên thu kết thúc, không giữ mẫu.",ct);return;}
            if(op.Kind=="Capture"&&captureStarted&&!captureEnded)
            {
                var detail=error is RequestRuleException rule?rule.Message:error.GetType().Name;
                if(error is InvalidOperationException&&System.Text.RegularExpressions.Regex.Match(error.Message,@"^SDK error ([0-9]+)\.$") is {Success:true} nativeError)
                    detail="SDK "+nativeError.Groups[1].Value;
                var message="Chưa xác nhận cảm biến đã dừng. Hủy trực tiếp tại máy; chỉ xác nhận kết thúc khi máy đã thoát chế độ thu. Chi tiết: "+detail;
                await State(op,"StopUnconfirmed",message[..Math.Min(message.Length,500)],ct);
            }
            else
            {
                op.LeaseDeviceId=null;
                // Only a confirmed loss/change of the ISUP session permits automatic retry.
                // The next attempt probes capabilities and inspects the exact slot before writing.
                // An ambiguous SDK timeout on a still-live session requires explicit reconciliation.
                var disconnected=false;
                if(op.AutoDispatch&&(op.Kind is "Sync" or "SyncUser" or "Delete" or "Pull" or "CardRead" or "CardSync" or "CardDelete" or "ClearTestUsers" or "ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser")&&error is not (UnauthorizedAccessException or DbUpdateConcurrencyException))
                {
                    var target=await db.AttendanceDevices.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==op.DeviceId,ct);
                    if(target is {IsActive:true,IsRegistered:true}&&!string.IsNullOrWhiteSpace(target.IsupDeviceId))
                    {
                        try{var current=transport.Generation(target.IsupDeviceId);disconnected=op.DeviceGeneration.HasValue&&current!=op.DeviceGeneration;}
                        catch(RequestRuleException){disconnected=true;}
                    }
                }
                if(disconnected)
                {
                    op.NextAttemptAt=DateTimeOffset.UtcNow.AddSeconds(30);
                    await State(op,"WaitingForDevice","Mất phiên kết nối thiết bị; chờ kết nối lại rồi đọc đối chiếu trước khi tiếp tục.",ct);
                    var waiting=await db.BiometricDeviceSyncs.SingleOrDefaultAsync(x=>x.DeviceId==op.DeviceId&&x.Fingerprint.EmployeeId==op.EmployeeId&&x.Fingerprint.FingerSlot==op.FingerSlot,ct);
                    if(waiting!=null&&op.Kind is not ("SyncUser" or "Pull" or "CardRead" or "CardSync" or "CardDelete" or "ClearTestUsers" or "ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser")){waiting.State="WaitingForDevice";waiting.Message=op.Message;await db.SaveChangesAsync(ct);}
                    return;
                }
                var message=error is DeviceFingerprintDuplicateException duplicate?duplicate.Message:error is FaceImageVerificationUnavailableException faceReadback?faceReadback.Message:error is RequestRuleException rule?rule.Message:error is UnauthorizedAccessException?"Quyền truy cập đã thay đổi hoặc tài nguyên ngoài phạm vi.":
                    error is DbUpdateConcurrencyException?"Dữ liệu đã thay đổi đồng thời. Tải lại để đối chiếu.":"Không xác nhận được thao tác do lỗi thiết bị hoặc kết nối. Không tự động thử lại lệnh ghi. Loại lỗi: "+error.GetType().Name+".";
                if(error is System.Security.Cryptography.CryptographicException)message="Không giải mã được mẫu sinh trắc bằng kho khóa của Worker hiện tại. Mẫu có thể được lưu bằng kho khóa Windows hoặc Linux khác. Giữ nguyên mẫu trên hệ thống; cần cấu hình kho khóa tương thích trước khi đồng bộ lại.";
                if(error.InnerException is Microsoft.Data.SqlClient.SqlException{Number:2601 or 2627})message="ID hoặc yêu cầu vừa được cấp đồng thời. Dừng ghi để đối chiếu; không thay ID đã giữ.";
                if(error is InvalidOperationException&&System.Text.RegularExpressions.Regex.Match(error.Message,@"^SDK error ([0-9]+)\.$") is {Success:true} sdkError)
                    message="Thiết bị trả lỗi SDK "+sdkError.Groups[1].Value+". Chưa xác nhận thao tác; có thể kiểm tra lại kết nối.";
                await State(op,error is FaceImageVerificationUnavailableException?"VerificationRequired":"Failed",message,ct);
                if(op.CardId!=null){var cardSync=await db.AttendanceCardDeviceSyncs.SingleOrDefaultAsync(x=>x.CardId==op.CardId&&x.DeviceId==op.DeviceId,ct);if(cardSync!=null){cardSync.State="VerificationRequired";cardSync.Message=message;await db.SaveChangesAsync(ct);}}
                var sync=await db.BiometricDeviceSyncs.Include(x=>x.Fingerprint).SingleOrDefaultAsync(x=>x.DeviceId==op.DeviceId&&
                    x.Fingerprint.EmployeeId==op.EmployeeId&&x.Fingerprint.FingerSlot==op.FingerSlot,ct);
                if(sync!=null&&op.Kind is not ("SyncUser" or "Pull" or "ReadUsers" or "CardRead" or "CardSync" or "CardDelete" or "ClearTestUsers" or "ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser"))
                {
                    var cap=await db.BiometricDeviceCapabilities.AsNoTracking().SingleOrDefaultAsync(x=>x.DeviceId==op.DeviceId,ct);
                    if(error is UnauthorizedAccessException)sync.State="NotAuthorized";
                    else if(error is FaceImageVerificationUnavailableException)sync.State="VerificationRequired";
                    else if(cap!=null&&op.Kind!="Delete"&&!BiometricCompatibility.Allows(sync.Fingerprint,cap))sync.State="Incompatible";
                    else if(sync.State is "Applying" or "Deleting" or "Pending" or "WaitingForDevice")sync.State="VerificationRequired";
                    sync.Message=message;await db.SaveChangesAsync(ct);
                }
            }
        }
    }
    private async Task EndCapture(BiometricOperation op,CancellationToken ct)
    {
        var capture=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.Id==op.CaptureOperationId&&x.ActorUserId==op.ActorUserId&&
            x.EmployeeId==op.EmployeeId&&x.DeviceId==op.DeviceId&&x.FingerSlot==op.FingerSlot&&x.Kind=="Capture",ct)??throw new UnauthorizedAccessException();
        if(op.Kind=="Cancel")
        {
            capture.CancelRequested=true;
            if(capture.State=="Captured")
            {capture.PendingEncryptedTemplate=null;capture.LeaseDeviceId=null;capture.State="Cancelled";capture.Message="Đã loại bỏ mẫu; thiết bị đã hoàn tất phiên thu.";}
            else if(capture.State=="Queued")
            {capture.State="Cancelled";capture.LeaseDeviceId=null;capture.Message="Đã hủy trước khi gửi lệnh thiết bị.";}
            EmployeeBiometricService.Audit(db,capture);
            await State(op,"Completed",capture.State=="Cancelled"?"Đã hủy phiên đã kết thúc hoặc chưa bắt đầu.":"Đã yêu cầu hủy; chưa xác nhận thiết bị dừng. Mọi mẫu trả về muộn sẽ bị loại bỏ.",ct);
        }
        else if(op.Kind=="Discard"&&capture.State=="Captured")
        {capture.PendingEncryptedTemplate=null;capture.LeaseDeviceId=null;capture.State="Discarded";EmployeeBiometricService.Audit(db,capture);await State(op,"Completed","Đã loại bỏ mẫu thu. Có thể thu lại.",ct);}
        else if(op.Kind=="ConfirmStopped"&&capture.State=="StopUnconfirmed"&&op.ConfirmOverwrite)
        {capture.PendingEncryptedTemplate=null;capture.LeaseDeviceId=null;capture.State="StoppedByOperator";capture.Message="Người vận hành xác nhận trực tiếp thiết bị đã thoát chế độ thu.";EmployeeBiometricService.Audit(db,capture);await State(op,"Completed",capture.Message,ct);}
        else throw new RequestRuleException("Phiên chưa ở trạng thái cho phép kết thúc. Không xác nhận hủy khi thiết bị có thể còn đang thu.");
    }
}
