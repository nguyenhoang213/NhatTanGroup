using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class BiometricCommandProcessor
{
    private async Task ReplaceDeviceUser(BiometricOperation op,Employee employee,AttendanceDevice device,long generation,BiometricDeviceCapability cap,CancellationToken ct)
    {
        foreach(var permission in new[]{"Biometrics.Sync","Biometrics.Register","Biometrics.Delete"})await access.Require(op.ActorUserId,op.EmployeeId,permission,device.Id,ct);
        if(!employee.isActive)throw new RequestRuleException("Nhân viên đã ngừng hoạt động.");
        var binding=await db.AttendanceDeviceEmployeeMappings.SingleOrDefaultAsync(x=>x.DeviceId==device.Id&&x.EmployeeId==employee.EmployeeID,ct);
        if(binding==null||binding.DeviceEmployeeCode!=op.DeviceEmployeeCode||string.IsNullOrWhiteSpace(device.SerialNumber))throw new RequestRuleException("ID hoặc danh tính máy chưa được xác định; cần đối chiếu trước khi thay.");
        var id=device.IsupDeviceId!;var desired=BiometricIdentity.Name(employee);
        var templates=await db.EmployeeBiometricTemplates.Where(x=>x.EmployeeId==op.EmployeeId&&!x.IsDeleted&&!x.DeletionRequested).ToArrayAsync(ct);
        if(op.Kind=="InspectDeviceUser")
        {
            var old=transport.ReadUser(id,generation,binding.DeviceEmployeeCode)??throw new RequestRuleException("ID chưa có nhân viên trên máy; dùng Đồng bộ thông tin nhân viên.");
            var preview=new DeviceUserReplacementPlan{OldName=old.Name,NewName=desired,Code=binding.DeviceEmployeeCode,Serial=device.SerialNumber,
                Versions=templates.ToDictionary(x=>x.FingerSlot,x=>x.Revision),Unsupported=templates.Count(x=>!BiometricCompatibility.Allows(x,cap))};
            op.ResultJson=JsonSerializer.Serialize(preview);await State(op,"Completed","Đã đọc tên người đang giữ ID trên máy; chưa xóa hoặc thay dữ liệu.",ct);return;
        }
        var plan=JsonSerializer.Deserialize<DeviceUserReplacementPlan>(op.ResultJson??"")??throw new RequestRuleException("Thiếu xác nhận thay nhân viên.");
        if(!op.ConfirmOverwrite||plan.Code!=binding.DeviceEmployeeCode||plan.NewName!=desired||plan.Serial!=device.SerialNumber||templates.Length!=plan.Versions.Count||
            templates.Any(x=>!plan.Versions.TryGetValue(x.FingerSlot,out var rev)||rev!=x.Revision))throw new RequestRuleException("Hồ sơ, ID hoặc mẫu đã thay đổi; cần đọc lại và xác nhận trước khi xóa.");
        var samples=new List<(EmployeeBiometricTemplate Template,byte[] Data)>();
        try
        {
            // Ensure the new samples can be decrypted before removing anything native.
            foreach(var template in templates.Where(x=>BiometricCompatibility.Allows(x,cap)))samples.Add((template,protector.Unprotect(op.EmployeeId,template.FingerSlot,template.EncryptedTemplate)));
            foreach(var sample in samples)
            {
                // Make a racing central deletion aware of this destination before
                // native writes, and check each source template's RowVersion.
                db.Entry(sample.Template).Property(x=>x.Revision).IsModified=true;
                if(!await db.BiometricDeviceSyncs.AnyAsync(x=>x.DeviceId==device.Id&&x.TemplateId==sample.Template.Id,ct))
                    db.BiometricDeviceSyncs.Add(new(){DeviceId=device.Id,TemplateId=sample.Template.Id,DeviceEmployeeCode=plan.Code,Revision=sample.Template.Revision,State="Pending"});
            }
            await db.SaveChangesAsync(ct);
            if(plan.Stage is "Preview" or "DeleteRequested")
            {
                var current=transport.ReadUser(id,generation,plan.Code);
                if(current!=null&&current.Name!=plan.OldName)throw new RequestRuleException("Tên người giữ ID trên máy đã thay đổi sau xác nhận; chưa xóa.");
                if(current==null&&plan.Stage=="Preview")throw new RequestRuleException("Hồ sơ cũ đã biến mất sau khi đọc; cần kiểm tra lại trước khi thay.");
                if(current!=null)
                {
                    plan.Stage="DeleteRequested";op.ResultJson=JsonSerializer.Serialize(plan);op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
                    transport.DeleteUserForReplacement(id,generation,plan.Code,plan.OldName,plan.Serial);
                }
                var until=DateTimeOffset.UtcNow.AddSeconds(20);
                while(transport.ReadUser(id,generation,plan.Code)!=null&&DateTimeOffset.UtcNow<until)await Task.Delay(500,ct);
                if(transport.ReadUser(id,generation,plan.Code)!=null)throw new RequestRuleException("Máy chưa xác nhận xóa hồ sơ cũ; chưa tạo người mới.");
                var at=DateTimeOffset.UtcNow;
                if(BiometricIdentity.Owns(binding,new(plan.Code,plan.OldName)))plan.History.Add(new(op.EmployeeId,binding.NumericId,binding.EffectiveFrom,at));
                plan.Stage="OldAbsent";plan.SourceCode=plan.Code;plan.SourceBindingReleased=true;
                binding.State="Reserved";binding.IdentityName=desired;binding.AcceptedLegacyName=null;binding.EffectiveFrom=at;binding.VerifiedAt=null;
                foreach(var row in await db.BiometricDeviceSyncs.Where(x=>x.DeviceId==device.Id&&x.Fingerprint.EmployeeId==op.EmployeeId).ToArrayAsync(ct))
                {row.State="Pending";row.EncryptedVerifiedTemplate=null;row.Message="Đã xóa hồ sơ cũ; chờ xác minh mẫu của nhân viên mới.";}
                foreach(var row in await db.AttendanceCardDeviceSyncs.Where(x=>x.DeviceId==device.Id&&x.Card.EmployeeId==op.EmployeeId).ToArrayAsync(ct))
                {row.State="Pending";row.VerifiedAt=null;row.Message="Hồ sơ cũ đã xóa; thẻ của nhân viên mới cần đồng bộ lại.";}
                db.AuditLogs.Add(new(){EmployeeID=op.EmployeeId,UserID=op.ActorUserId,Action="ReplaceDeviceUser",EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),
                    OldValues=JsonSerializer.Serialize(new{plan.OldName,plan.Code}),NewValues=JsonSerializer.Serialize(new{plan.NewName,DeviceId=device.Id,AllOldCredentialsDeleted=true})});
                op.ResultJson=JsonSerializer.Serialize(plan);await db.SaveChangesAsync(ct);
            }
            var identities=new BiometricDeviceIdentity(db,transport);
            await identities.EnsureUser(binding,device,generation,ct);
            plan.Stage="NewCreated";op.ResultJson=JsonSerializer.Serialize(plan);await db.SaveChangesAsync(ct);
            foreach(var sample in samples)
            {
                await db.Entry(sample.Template).ReloadAsync(ct);
                if(sample.Template.IsDeleted||sample.Template.DeletionRequested||sample.Template.Revision!=plan.Versions[sample.Template.FingerSlot])throw new RequestRuleException("Mẫu server đang thay đổi hoặc xóa; không ghi phiên bản cũ.");
                var status=transport.Inspect(id,generation,plan.Code,sample.Template.FingerSlot,sample.Data);
                if(status.Exists&&!status.Matches)throw new RequestRuleException("Mẫu tại ID mới đã thay đổi; dừng đối chiếu, không xóa lại hồ sơ.");
                if(!status.Matches)
                {
                    db.Entry(sample.Template).Property(x=>x.Revision).IsModified=true;await db.SaveChangesAsync(ct);
                    transport.Write(id,generation,plan.Code,sample.Template.FingerSlot,sample.Data,cap);
                }
                if(!transport.Inspect(id,generation,plan.Code,sample.Template.FingerSlot,sample.Data).Matches)throw new RequestRuleException("Chưa xác minh được mẫu mới trên máy; hồ sơ đã thay, cần đối chiếu lại mẫu.");
                var row=await db.BiometricDeviceSyncs.SingleOrDefaultAsync(x=>x.DeviceId==device.Id&&x.TemplateId==sample.Template.Id,ct);
                if(row==null){row=new(){DeviceId=device.Id,TemplateId=sample.Template.Id};db.BiometricDeviceSyncs.Add(row);}
                row.DeviceEmployeeCode=plan.Code;row.Revision=sample.Template.Revision;row.State="Synced";row.VerifiedAt=DateTimeOffset.UtcNow;row.EncryptedVerifiedTemplate=sample.Template.EncryptedTemplate.ToArray();
                row.Message="Đã thay nhân viên và đối chiếu đúng mẫu mới từ server.";await db.SaveChangesAsync(ct);
            }
            plan.Stage="Completed";op.ResultJson=JsonSerializer.Serialize(plan);
            var unsupported=templates.Length-samples.Count;
            await State(op,unsupported==0?"Completed":"Partial","Đã xóa hồ sơ và toàn bộ sinh trắc học cũ của "+plan.OldName+", tạo "+plan.NewName+" tại ID "+plan.Code+", xác minh "+samples.Count+" mẫu mới; "+unsupported+" mẫu server không tương thích máy này.",ct);
        }
        finally{foreach(var sample in samples)CryptographicOperations.ZeroMemory(sample.Data);}
    }
}
