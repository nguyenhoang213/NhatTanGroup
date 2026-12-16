using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed class BiometricUserIdChange(ApplicationDbContext db,BiometricAccess access)
{
    public sealed class Plan
    {
        public string SourceCode {get;set;}="";
        public string TargetCode {get;set;}="";
        public int VerifiedSourceDeviceId {get;set;}
        public string? ProfileJson {get;set;}
        public bool DiscardOldTestProfile {get;set;}
        public bool SourceBindingReleased {get;set;}
        public List<BiometricTestUserReset.HistoricalBinding> History {get;set;}=[];
    }
    public sealed class Sample
    {
        public int Slot {get;set;}
        public string Format {get;set;}="Fingerprint";
        public byte[] Data {get;set;}=[];
    }
    public static void ReleaseTestBinding(Plan plan,AttendanceDeviceEmployeeMapping binding,DateTimeOffset at)
    {
        if(plan.SourceBindingReleased)return;
        if(!plan.DiscardOldTestProfile||binding.DeviceEmployeeCode!=plan.SourceCode||!BiometricIdentity.TryId(plan.TargetCode,out var numeric))throw new RequestRuleException("Phương án bỏ ID test không khớp liên kết cũ.");
        plan.History.Add(new(binding.EmployeeId,binding.NumericId,binding.EffectiveFrom,at));plan.SourceBindingReleased=true;
        binding.DeviceEmployeeCode=plan.TargetCode;binding.NumericId=numeric;binding.State="Reserved";binding.VerifiedAt=null;binding.EffectiveFrom=at;
        binding.Message="Đã bỏ liên kết ID cũ trên server theo yêu cầu; giữ ID chung. Lệnh xóa trong máy test chờ kết nối.";
    }
    public async Task<Guid[]> Queue(string actor,int employeeId,int verifiedSourceDeviceId,string expectedCode,CancellationToken ct,bool discardTest=false)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        if(discardTest)await access.RequireCompany(actor,"Biometrics.Delete",ct);
        var (employee,_)=await access.Require(actor,employeeId,"Biometrics.Sync",verifiedSourceDeviceId,ct);
        if(!employee.isActive||!BiometricIdentity.TryId(expectedCode,out var number))throw new RequestRuleException("Nhân viên hoặc ID nguồn không hợp lệ.");
        var source=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().SingleAsync(x=>x.EmployeeId==employeeId&&x.DeviceId==verifiedSourceDeviceId,ct);
        if(source.State!="UserVerified"||source.NumericId!=number)throw new RequestRuleException("Máy nguồn chưa xác minh đúng ID được chọn.");
        var devices=await db.AttendanceDevices.Where(x=>x.IsActive&&x.IsRegistered&&x.IsupDeviceId!=null).OrderBy(x=>x.Id).ToArrayAsync(ct);
        var locks=new List<BiometricDeviceCommandLock>();
        try
        {
            foreach(var device in devices)locks.Add(await BiometricDeviceCommandLock.Acquire(db,device.Id,ct));
            await using var tx=await db.Database.BeginTransactionAsync(ct);
            var now=DateTimeOffset.UtcNow;
            var globals=await db.AttendanceEmployeeMappings.Where(x=>x.IsActive&&x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).ToArrayAsync(ct);
            if(globals.Any(x=>x.EmployeeId!=employeeId&&BiometricIdentity.TryId(x.DeviceEmployeeCode,out var other)&&other==number))throw new RequestRuleException("ID nguồn đã thuộc nhân viên khác trong ánh xạ chung.");
            foreach(var old in globals.Where(x=>x.EmployeeId==employeeId&&x.DeviceEmployeeCode!=expectedCode)){old.IsActive=false;old.EffectiveTo=now;}
            if(!globals.Any(x=>x.EmployeeId==employeeId&&x.DeviceEmployeeCode==expectedCode))
                db.AttendanceEmployeeMappings.Add(new(){EmployeeId=employeeId,DeviceEmployeeCode=expectedCode,EffectiveFrom=now,IsActive=true});
            var bindings=await db.AttendanceDeviceEmployeeMappings.Where(x=>x.EmployeeId==employeeId).ToArrayAsync(ct);
            var operations=new List<Guid>();
            foreach(var device in devices)
            {
                var binding=bindings.SingleOrDefault(x=>x.DeviceId==device.Id);
                if(binding==null)
                {
                    if(await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceId==device.Id&&x.NumericId==number&&x.EmployeeId!=employeeId,ct))
                        throw new RequestRuleException("ID mới đã được giữ cho nhân viên khác trên máy đích.");
                    db.AttendanceDeviceEmployeeMappings.Add(new(){EmployeeId=employeeId,DeviceId=device.Id,NumericId=number,DeviceEmployeeCode=expectedCode,IdentityName=BiometricIdentity.Name(employee),EffectiveFrom=now});
                }
                else if(binding.NumericId!=number)
                {
                    var request=new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("change-user-id-v2|"+employeeId+"|"+device.Id+"|"+binding.DeviceEmployeeCode+"|"+expectedCode)).AsSpan(0,16));
                    var prior=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==request,ct);
                    if(prior!=null)
                    {
                        if(discardTest&&device.IsupDeviceId=="MCCTEST")
                        {
                            if(device.SerialNumber!=BiometricTestUserReset.Serial)throw new RequestRuleException("Serial máy test không khớp; chưa xóa ID cũ.");
                            var plan=JsonSerializer.Deserialize<Plan>(prior.ResultJson!)!;plan.DiscardOldTestProfile=true;
                            ReleaseTestBinding(plan,binding,now);
                            prior.ResultJson=JsonSerializer.Serialize(plan);
                            db.AuditLogs.Add(new(){EmployeeID=employeeId,UserID=actor,EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),Action="ReleaseTestId",
                                NewValues=JsonSerializer.Serialize(new{plan.SourceCode,plan.TargetCode,NativeDeletionPending=true})});
                            prior.Message="Đã xác nhận bỏ ID cũ trên MCCTEST, không chờ chuyển mẫu; giữ ID chung "+expectedCode+".";
                        }
                        if(prior.State is "Failed" or "VerificationRequired"){prior.State="Queued";prior.NextAttemptAt=now;EmployeeBiometricService.Audit(db,prior);}
                        operations.Add(prior.Id);continue;
                    }
                    var op=new BiometricOperation{EmployeeId=employeeId,DeviceId=device.Id,ActorUserId=actor,ClientRequestId=request,Kind="ChangeUserId",FingerSlot=0,
                        DeviceEmployeeCode=binding.DeviceEmployeeCode,AutoDispatch=true,ExpiresAt=DateTimeOffset.MaxValue,
                        ResultJson=JsonSerializer.Serialize(new Plan{SourceCode=binding.DeviceEmployeeCode,TargetCode=expectedCode,VerifiedSourceDeviceId=verifiedSourceDeviceId,DiscardOldTestProfile=discardTest&&device.IsupDeviceId=="MCCTEST"}),
                        Message="Đọc và bảo toàn mẫu ở ID cũ trước khi chuyển sang ID "+expectedCode+"."};
                    db.BiometricOperations.Add(op);EmployeeBiometricService.Audit(db,op);operations.Add(op.Id);
                    if(discardTest&&device.IsupDeviceId=="MCCTEST")
                    {
                        if(device.SerialNumber!=BiometricTestUserReset.Serial)throw new RequestRuleException("Serial máy test không khớp.");
                        var plan=JsonSerializer.Deserialize<Plan>(op.ResultJson!)!;ReleaseTestBinding(plan,binding,now);op.ResultJson=JsonSerializer.Serialize(plan);
                    }
                }
            }
            db.AuditLogs.Add(new(){EmployeeID=employeeId,UserID=actor,Action="ChooseCommonId",EntityName="AttendanceEmployeeMapping",EntityID=employeeId.ToString(),
                NewValues=JsonSerializer.Serialize(new{verifiedSourceDeviceId,expectedCode,Operations=operations})});
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return operations.ToArray();
        }
        finally{for(var i=locks.Count-1;i>=0;i--)await locks[i].DisposeAsync();}
    }
}
