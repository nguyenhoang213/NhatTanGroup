using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class BiometricCommandProcessor
{
    private List<BiometricUserIdChange.Sample> ReadIdChangeSamples(string id,long gen,string code,BiometricDeviceCapability cap)
    {
        var result=new List<BiometricUserIdChange.Sample>();
        try
        {
            if(transport.ReadCards(id,gen,code).Count!=0)throw new RequestRuleException("Hồ sơ có thẻ; cần chuyển chủ thẻ riêng trước khi đổi ID. Giữ ID cũ.");
            var slots=new List<int>();
            if(cap.CaptureSupported||cap.EnrollmentSupported)
            {
                if(cap.FingerMin<1||cap.FingerMax>10||cap.FingerMax<cap.FingerMin)throw new RequestRuleException("Chưa xác nhận đủ vị trí vân tay để chuyển ID.");
                slots.AddRange(Enumerable.Range(cap.FingerMin,cap.FingerMax-cap.FingerMin+1));
            }
            if(cap.FaceCaptureSupported||cap.FaceEnrollmentSupported||cap.FaceModelSupported)slots.Add(0);
            foreach(var slot in slots)
            {
                using var sample=transport.Read(id,gen,code,slot);
                if(sample==null)continue;
                if(!transport.Inspect(id,gen,code,slot,sample.Template).Matches)throw new RequestRuleException("Mẫu ID cũ đang thay đổi; chưa chuyển hoặc xóa.");
                result.Add(new(){Slot=slot,Format=sample.Format,Data=sample.Template.ToArray()});
            }
            return result;
        }
        catch{foreach(var sample in result)CryptographicOperations.ZeroMemory(sample.Data);throw;}
    }
    private async Task ChangeEmptyUserId(BiometricOperation op,Employee employee,AttendanceDevice device,long gen,BiometricDeviceCapability cap,CancellationToken ct)
    {
        await access.RequireCompany(op.ActorUserId,"Biometrics.Sync",ct);
        var plan=JsonSerializer.Deserialize<BiometricUserIdChange.Plan>(op.ResultJson??"")??throw new RequestRuleException("Không có phương án chuyển ID.");
        if(!BiometricIdentity.TryId(plan.TargetCode,out var number))throw new RequestRuleException("ID đích không hợp lệ.");
        if(!await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.EmployeeId==op.EmployeeId&&x.DeviceId==plan.VerifiedSourceDeviceId&&x.NumericId==number&&x.State=="UserVerified",ct))
            throw new RequestRuleException("ID nguồn đã thay đổi; chưa chuyển ID.");
        var binding=await db.AttendanceDeviceEmployeeMappings.SingleAsync(x=>x.EmployeeId==op.EmployeeId&&x.DeviceId==device.Id,ct);
        if(binding.DeviceEmployeeCode==plan.TargetCode&&!plan.DiscardOldTestProfile){await State(op,"Completed","Hồ sơ đã dùng đúng ID chung.",ct);return;}
        if(binding.DeviceEmployeeCode!=plan.SourceCode&&!(plan.DiscardOldTestProfile&&plan.SourceBindingReleased&&binding.DeviceEmployeeCode==plan.TargetCode)||await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceId==device.Id&&x.NumericId==number&&x.EmployeeId!=op.EmployeeId,ct))
            throw new RequestRuleException("ID nguồn/đích đã đổi hoặc thuộc nhân viên khác; không chuyển.");
        var id=device.IsupDeviceId!;
        if(plan.DiscardOldTestProfile)
        {
            await access.RequireCompany(op.ActorUserId,"Biometrics.Delete",ct);
            if(id!="MCCTEST"||device.SerialNumber!=BiometricTestUserReset.Serial)throw new RequestRuleException("Chỉ được bỏ ID cũ trên MCCTEST đã xác nhận.");
            var source=transport.ReadUser(id,gen,plan.SourceCode);
            var oldBinding=new AttendanceDeviceEmployeeMapping{NumericId=int.Parse(plan.SourceCode),IdentityName=binding.IdentityName,AcceptedLegacyName=binding.AcceptedLegacyName};
            if(source!=null&&!BiometricIdentity.Owns(oldBinding,source))throw new RequestRuleException("ID cũ đã thuộc người khác; không xóa.");
            if(source!=null)
            {
                op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
                transport.DeleteTestUser(id,gen,BiometricTestUserReset.Serial,plan.SourceCode);
            }
            var deadline=DateTimeOffset.UtcNow.AddSeconds(20);
            while(transport.ReadUser(id,gen,plan.SourceCode)!=null&&DateTimeOffset.UtcNow<deadline)await Task.Delay(500,ct);
            if(transport.ReadUser(id,gen,plan.SourceCode)!=null)throw new RequestRuleException("Máy test chưa xác nhận xóa ID cũ; chờ đối chiếu.");
            BiometricUserIdChange.ReleaseTestBinding(plan,binding,DateTimeOffset.UtcNow);
            binding.Message="Đã xác nhận xóa ID cũ trên máy test; giữ ID chung, chưa xác minh hồ sơ và mẫu tại ID mới.";
            foreach(var row in await db.BiometricDeviceSyncs.Where(x=>x.DeviceId==device.Id&&x.Fingerprint.EmployeeId==op.EmployeeId).ToArrayAsync(ct))
            {row.DeviceEmployeeCode=plan.TargetCode;row.State="Pending";row.EncryptedVerifiedTemplate=null;row.Message=binding.Message;}
            op.ResultJson=JsonSerializer.Serialize(plan);op.DeviceEmployeeCode=plan.TargetCode;op.PendingEncryptedTemplate=null;
            await State(op,"Completed","Đã đọc lại xác nhận xóa ID "+plan.SourceCode+" của nhân viên trên MCCTEST; giữ ID chung "+plan.TargetCode+" và mẫu trung tâm.",ct);return;
        }
        var samples=new List<BiometricUserIdChange.Sample>();
        try
        {
            if(plan.ProfileJson==null||op.PendingEncryptedTemplate==null)
            {
                if(transport.ReadUser(id,gen,plan.TargetCode)!=null)throw new RequestRuleException("ID đích đã có hồ sơ trước khi chuyển; cần đối chiếu chủ sở hữu, không nhận theo tên trùng.");
                var user=transport.ReadUser(id,gen,plan.SourceCode)??throw new RequestRuleException("Chưa đọc được hồ sơ ID cũ.");
                if(!BiometricIdentity.Owns(binding,user))throw new RequestRuleException("ID cũ không khớp chủ sở hữu.");
                plan.ProfileJson=transport.ReadEmptyUserProfile(id,gen,plan.SourceCode,user.Name);
                samples=ReadIdChangeSamples(id,gen,plan.SourceCode,cap);
                if(op.Kind=="ChangeEmptyUserId"&&samples.Count>0)throw new RequestRuleException("Yêu cầu chuyển hồ sơ trống gặp dữ liệu sinh trắc; giữ ID cũ.");
                var serialized=JsonSerializer.SerializeToUtf8Bytes(samples);
                try{op.PendingEncryptedTemplate=protector.Protect(op.EmployeeId,0,serialized);}
                finally{CryptographicOperations.ZeroMemory(serialized);}
                op.ResultJson=JsonSerializer.Serialize(plan);await db.SaveChangesAsync(ct);
            }
            else
            {
                var serialized=protector.Unprotect(op.EmployeeId,0,op.PendingEncryptedTemplate);
                try{samples=JsonSerializer.Deserialize<List<BiometricUserIdChange.Sample>>(serialized)??throw new RequestRuleException("Không đọc được mẫu đang chuyển.");}
                finally{CryptographicOperations.ZeroMemory(serialized);}
            }
            op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
            transport.CreateEmptyUserCopy(id,gen,plan.TargetCode,plan.ProfileJson);
            foreach(var sample in samples)
            {
                if(sample.Slot==0&&(sample.Format!="FaceModel"||!cap.FaceModelSupported))throw new RequestRuleException("Chưa đối chiếu được định dạng khuôn mặt để chuyển ID; giữ ID cũ.");
                var current=transport.Inspect(id,gen,plan.TargetCode,sample.Slot,sample.Data);
                if(current.Exists&&!current.Matches)throw new RequestRuleException("ID đích có mẫu khác; không ghi đè, giữ ID cũ.");
                if(!current.Matches)
                {
                    try{transport.Write(id,gen,plan.TargetCode,sample.Slot,sample.Data,cap);}
                    catch(DeviceFingerprintDuplicateException duplicate)
                    {
                        if(sample.Slot==0||duplicate.ExistingEmployeeCode!=plan.SourceCode||!cap.DeleteSupported||
                            !transport.Inspect(id,gen,plan.SourceCode,sample.Slot,sample.Data).Matches||
                            transport.Inspect(id,gen,plan.TargetCode,sample.Slot,sample.Data).Exists)
                            throw;
                        var owner=transport.ReadUser(id,gen,plan.SourceCode);
                        if(owner==null||!BiometricIdentity.Owns(binding,owner))throw new RequestRuleException("Chủ ID cũ đã đổi; chưa chuyển mẫu.");
                        // The device explicitly identifies this owned source as the
                        // duplicate. Its complete encrypted bundle was committed above.
                        transport.Delete(id,gen,plan.SourceCode,sample.Slot,cap);
                        if(transport.Inspect(id,gen,plan.SourceCode,sample.Slot,sample.Data).Exists)throw new RequestRuleException("Chưa xác nhận gỡ mẫu khỏi ID cũ; dừng chuyển.");
                        try
                        {
                            transport.Write(id,gen,plan.TargetCode,sample.Slot,sample.Data,cap);
                            if(!transport.Inspect(id,gen,plan.TargetCode,sample.Slot,sample.Data).Matches)throw new RequestRuleException("Chưa xác minh mẫu ở ID mới.");
                        }
                        catch
                        {
                            // Keep the source usable if the target did not receive it.
                            if(!transport.Inspect(id,gen,plan.TargetCode,sample.Slot,sample.Data).Matches)
                            {
                                if(!transport.Inspect(id,gen,plan.SourceCode,sample.Slot,sample.Data).Exists)transport.Write(id,gen,plan.SourceCode,sample.Slot,sample.Data,cap);
                                if(!transport.Inspect(id,gen,plan.SourceCode,sample.Slot,sample.Data).Matches)throw new RequestRuleException("Cần khôi phục mẫu từ bản mã hóa đang chuyển; chưa xóa hồ sơ ID cũ.");
                                throw;
                            }
                        }
                    }
                    catch(RequestRuleException)
                    {
                        // Some firmware responses are ambiguous. Only exact readback
                        // permits continuing; otherwise retain the original profile.
                        if(!transport.Inspect(id,gen,plan.TargetCode,sample.Slot,sample.Data).Matches)throw;
                    }
                }
                if(!transport.Inspect(id,gen,plan.TargetCode,sample.Slot,sample.Data).Matches)throw new RequestRuleException("Chưa xác nhận mẫu ở ID mới; giữ ID cũ.");
            }
            if(transport.ReadUser(id,gen,plan.SourceCode)!=null)
            {
                var latest=ReadIdChangeSamples(id,gen,plan.SourceCode,cap);
                try
                {
                    if(latest.Any(x=>!samples.Any(s=>s.Slot==x.Slot&&s.Format==x.Format&&CryptographicOperations.FixedTimeEquals(s.Data,x.Data))))
                        throw new RequestRuleException("ID cũ có mẫu mới trong lúc chuyển; chưa xóa ID cũ.");
                }
                finally{foreach(var sample in latest)CryptographicOperations.ZeroMemory(sample.Data);}
            }
            transport.DeleteEmptyUserCopy(id,gen,plan.SourceCode,plan.ProfileJson);
            var until=DateTimeOffset.UtcNow.AddSeconds(20);
            while(transport.ReadUser(id,gen,plan.SourceCode)!=null&&DateTimeOffset.UtcNow<until)await Task.Delay(500,ct);
            if(transport.ReadUser(id,gen,plan.SourceCode)!=null)throw new RequestRuleException("Chưa xác nhận xóa ID cũ; chưa đổi liên kết server.");
            transport.CreateEmptyUserCopy(id,gen,plan.TargetCode,plan.ProfileJson);
            foreach(var sample in samples)
                if(!transport.Inspect(id,gen,plan.TargetCode,sample.Slot,sample.Data).Matches)throw new RequestRuleException("Mẫu ở ID mới cần đối chiếu lại; bản mã hóa đang chuyển được giữ trên server.");
            var now=DateTimeOffset.UtcNow;plan.History.Add(new(op.EmployeeId,binding.NumericId,binding.EffectiveFrom,now));
            var prior=binding.DeviceEmployeeCode;
            binding.DeviceEmployeeCode=plan.TargetCode;binding.NumericId=number;binding.State="UserVerified";binding.EffectiveFrom=now;binding.VerifiedAt=now;
            binding.Message="Đã chuyển hồ sơ và mẫu sang ID chung, đọc lại xác nhận.";
            op.ResultJson=JsonSerializer.Serialize(plan);op.DeviceEmployeeCode=plan.TargetCode;op.PendingEncryptedTemplate=null;
            foreach(var sync in await db.BiometricDeviceSyncs.Where(x=>x.DeviceId==device.Id&&x.Fingerprint.EmployeeId==op.EmployeeId).ToArrayAsync(ct))
            {sync.DeviceEmployeeCode=plan.TargetCode;sync.State="Pending";sync.EncryptedVerifiedTemplate=null;sync.Message="Đã chuyển ID; chờ xác nhận phiên bản mẫu trung tâm.";}
            db.AuditLogs.Add(new(){EmployeeID=op.EmployeeId,UserID=op.ActorUserId,Action="ChangeDeviceId",EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),
                OldValues=JsonSerializer.Serialize(new{code=prior}),NewValues=JsonSerializer.Serialize(new{code=plan.TargetCode,sourceDevice=plan.VerifiedSourceDeviceId,samples=samples.Count})});
            await State(op,"Completed","Đã chuyển ID "+prior+" sang "+plan.TargetCode+", xác minh "+samples.Count+" mẫu; giữ lịch sử ID cũ.",ct);
        }
        finally{foreach(var sample in samples)CryptographicOperations.ZeroMemory(sample.Data);}
    }
}
