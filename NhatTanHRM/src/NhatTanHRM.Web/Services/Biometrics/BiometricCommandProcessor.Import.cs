using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class BiometricCommandProcessor
{
    private static readonly ConcurrentDictionary<string,SemaphoreSlim> pullSampleGates=new();
    private async Task ReadInventory(BiometricOperation op,AttendanceDevice device,long generation,CancellationToken ct)
    {
        await access.RequireCompany(op.ActorUserId,"Biometrics.Sync",ct);
        await access.RequireCompany(op.ActorUserId,"Biometrics.Register",ct);
        var users=transport.ListUsers(device.IsupDeviceId!,generation);
        if(transport.Generation(device.IsupDeviceId!)!=generation)throw new RequestRuleException("Máy đã đổi phiên kết nối khi đọc danh sách. Đọc lại trước khi nhập.");
        if(users.Count>5000)throw new RequestRuleException("Máy có hơn 5.000 người dùng. Cần chia phạm vi nhập; chưa lưu danh sách rút gọn hoặc nhập thiếu.");
        op.ResultJson=JsonSerializer.Serialize(new BiometricInventory {Users=users.ToArray()});
        await State(op,"Completed","Đã đọc "+users.Count+" người dùng từ máy. Chưa tạo hồ sơ hoặc lấy mẫu; đối chiếu danh sách trước khi nhập.",ct);
    }

    private async Task PullFromDevice(BiometricOperation op,Employee employee,AttendanceDevice device,long generation,BiometricDeviceCapability cap,CancellationToken ct)
    {
        await access.Require(op.ActorUserId,employee.EmployeeID,"Biometrics.Sync",device.Id,ct);
        if(!employee.isActive)throw new RequestRuleException("Nhân viên đã ngừng hoạt động.");
        var plan=op.ResultJson==null?null:JsonSerializer.Deserialize<BiometricPullPlan>(op.ResultJson);
        if(plan==null||plan.ExpectedRevisions.Count is <1 or >11||plan.ExpectedRevisions.Keys.Any(x=>x is <0 or >10)||
            plan.ExpectedStoredRevisions.Count!=plan.ExpectedRevisions.Count)
            throw new RequestRuleException("Yêu cầu lấy dữ liệu không hợp lệ. Mở lại trang và chọn dữ liệu cần lấy.");
        var identities=new BiometricDeviceIdentity(db,transport);
        var binding=await identities.Existing(employee,device,generation,op.ActorUserId,ct);
        op.DeviceEmployeeCode=binding.DeviceEmployeeCode;await db.SaveChangesAsync(ct);
        foreach(var pair in plan.ExpectedRevisions.OrderBy(x=>x.Key))
        {
            ct.ThrowIfCancellationRequested();
            if(plan.Results.TryGetValue(pair.Key,out var done)&&done.State is "Imported" or "Unchanged" or "NoData" or "Unsupported")continue;
            if(transport.Generation(device.IsupDeviceId!)!=generation)throw new RequestRuleException("Máy đã đổi phiên; các mẫu đã nhập vẫn được giữ. Đọc lại máy trước khi tiếp tục.");
            await access.Require(op.ActorUserId,employee.EmployeeID,"Biometrics.Register",device.Id,ct);
            await access.Require(op.ActorUserId,employee.EmployeeID,"Biometrics.Sync",device.Id,ct);
            await identities.Verify(binding,device,generation,ct);
            var slot=pair.Key;
            try
            {
                if(slot==0&&!cap.FaceCaptureSupported&&!cap.FaceEnrollmentSupported||
                    slot>0&&(!cap.CaptureSupported&&!cap.EnrollmentSupported||slot<cap.FingerMin||slot>cap.FingerMax))
                    plan.Results[slot]=new(slot,"Unsupported","Máy chưa xác nhận hỗ trợ đọc loại dữ liệu này; không thay mẫu trung tâm.");
                else
                {
                    using var incoming=transport.Read(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode,slot);
                    if(incoming==null)plan.Results[slot]=new(slot,"NoData","Không có mẫu ở vị trí này trên máy; giữ nguyên hồ sơ trung tâm.");
                    else
                    {
                        if(slot>0&&incoming.Format!="Fingerprint"||slot==0&&incoming.Format is not ("FaceJpeg" or "FaceModel"))
                            throw new RequestRuleException("Định dạng mẫu trên máy chưa được hỗ trợ; không nhập dữ liệu này.");
                        if(!transport.Inspect(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode,slot,incoming.Template).Matches)
                            throw new RequestRuleException("Mẫu trên máy đã thay đổi trong khi đọc hoặc chưa đối chiếu được. Không lưu bản chưa xác minh.");
                        await identities.Verify(binding,device,generation,ct);
                        var key=employee.EmployeeID+"."+slot;var gate=pullSampleGates.GetOrAdd(key,_=>new(1));await gate.WaitAsync(ct);
                        try
                        {
                            await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
                            if(db.Database.IsSqlServer())
                            {
                                var resource="Biometrics.EmployeeSample."+key;
                                await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={resource},@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000; IF @r<0 THROW 51113,'Biometric sample is busy.',1;",ct);
                            }
                            var stored=await db.EmployeeBiometricTemplates.SingleOrDefaultAsync(x=>x.EmployeeId==employee.EmployeeID&&x.FingerSlot==slot,ct);
                            if(stored?.DeletionRequested==true)throw new RequestRuleException("Mẫu này đang được xóa; không khôi phục hoặc nhập đè.");
                            var revision=stored is {IsDeleted:false}?stored.Revision:0;
                            if(revision!=pair.Value||!plan.ExpectedStoredRevisions.TryGetValue(slot,out var storedRevision)||(stored?.Revision??0)!=storedRevision)
                                throw new RequestRuleException("Hồ sơ trung tâm đã đổi phiên bản sau khi gửi yêu cầu. Chưa nhập đè; tải lại để đối chiếu.");
                            var identical=false;
                            if(revision>0&&stored!.DataFormat==incoming.Format)
                            {
                                var old=protector.Unprotect(employee.EmployeeID,slot,stored.EncryptedTemplate);
                                try{identical=CryptographicOperations.FixedTimeEquals(old,incoming.Template);}
                                finally{CryptographicOperations.ZeroMemory(old);}
                            }
                            if(revision>0&&!identical&&!op.ConfirmOverwrite)throw new RequestRuleException("Trung tâm đã có mẫu khác. Cần xác nhận thay mẫu trung tâm; dữ liệu trên máy không bị thay đổi.");
                            if(!identical)
                            {
                                if(stored==null){stored=new(){EmployeeId=employee.EmployeeID,FingerSlot=slot};db.EmployeeBiometricTemplates.Add(stored);}
                                else stored.Revision++;
                                stored.EncryptedTemplate=protector.Protect(employee.EmployeeID,slot,incoming.Template);
                                stored.TemplateBytes=incoming.Template.Length;stored.Quality=incoming.Quality;stored.DataFormat=incoming.Format;
                                stored.CompatibilityKey=incoming.Format=="FaceJpeg"?"FaceJpeg":cap.CompatibilityKey;
                                stored.SourceDeviceId=device.Id;stored.RegisteredAt=DateTimeOffset.UtcNow;stored.RegisteredBy=op.ActorUserId;
                                stored.IsDeleted=false;stored.DeletionRequested=false;
                                foreach(var old in await db.BiometricDeviceSyncs.Where(x=>x.TemplateId==stored.Id&&!BiometricAutoSync.RemovedStates.Contains(x.State)).ToArrayAsync(ct))old.State="Outdated";
                                await db.SaveChangesAsync(ct);
                            }
                            var sync=await db.BiometricDeviceSyncs.SingleOrDefaultAsync(x=>x.TemplateId==stored!.Id&&x.DeviceId==device.Id,ct);
                            if(sync==null){sync=new(){TemplateId=stored!.Id,DeviceId=device.Id};db.BiometricDeviceSyncs.Add(sync);}
                            sync.DeviceEmployeeCode=binding.DeviceEmployeeCode;sync.Revision=stored!.Revision;sync.State="Synced";sync.VerifiedAt=DateTimeOffset.UtcNow;
                            sync.EncryptedVerifiedTemplate=stored.EncryptedTemplate.ToArray();sync.Message="Đã lấy từ máy và đối chiếu lại đúng ID, nhân viên, vị trí và mẫu.";
                            plan.Results[slot]=new(slot,identical?"Unchanged":"Imported",identical?"Mẫu đã trùng trung tâm; không tạo thêm phiên bản.":"Đã lưu mẫu mã hóa từ máy vào hệ thống.");
                            op.ResultJson=JsonSerializer.Serialize(plan);op.Message="Đã xử lý "+plan.Results.Count+"/"+plan.ExpectedRevisions.Count+" vị trí từ máy.";
                            op.UpdatedAt=DateTimeOffset.UtcNow;EmployeeBiometricService.Audit(db,op);await db.SaveChangesAsync(ct);
                            await autoSync.EnqueuePulledSample(op,stored,ct);
                            if(tx!=null)await tx.CommitAsync(ct);
                        }
                        finally{gate.Release();}
                    }
                }
            }
            catch(RequestRuleException error){plan.Results[slot]=new(slot,"Failed",error.Message);}
            op.ResultJson=JsonSerializer.Serialize(plan);await db.SaveChangesAsync(ct);
        }
        var imported=plan.Results.Values.Count(x=>x.State=="Imported");var unchanged=plan.Results.Values.Count(x=>x.State=="Unchanged");
        var failed=plan.Results.Values.Count(x=>x.State=="Failed");
        await State(op,failed==0?"Completed":"Partial","Đã lấy "+imported+" mẫu, "+unchanged+" mẫu đã trùng; "+failed+" vị trí cần đối chiếu. Đã lập lệnh đồng bộ mẫu đã xác minh sang các máy khác; không tự ghi đè mẫu khác ở máy đích.",ct);
    }
}
