using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed class BiometricTestUserReset(ApplicationDbContext db,BiometricAccess access)
{
    public const string Serial="DS-K1T804AMF20260327V010421ENLA0453715";
    public sealed class Plan
    {
        public string Serial {get;set;}="";
        public List<string>? Codes {get;set;}
        public DateTimeOffset? ClearedAt {get;set;}
        public DateTimeOffset? ResumedAt {get;set;}
        public bool SourceBindingReleased {get;set;}
        public string SourceCode {get;set;}="";
        public List<HistoricalBinding> History {get;set;}=[];
    }
    public sealed record HistoricalBinding(int EmployeeId,int NumericId,DateTimeOffset From,DateTimeOffset Until);
    public static Plan? ReadPlan(string? json)
    {try{return json==null?null:JsonSerializer.Deserialize<Plan>(json);}catch(JsonException){return null;}}
    public static async Task<bool> IsHeld(ApplicationDbContext db,int deviceId,CancellationToken ct)
    {
        var latest=await db.BiometricOperations.AsNoTracking().Where(x=>x.DeviceId==deviceId&&x.Kind=="ClearTestUsers"&&x.State!="Cancelled")
            .OrderByDescending(x=>x.CreatedAt).Select(x=>new{x.State,x.ResultJson}).FirstOrDefaultAsync(ct);
        return latest!=null&&(latest.State!="Completed"||ReadPlan(latest.ResultJson)?.ResumedAt==null);
    }
    public static int[] HistoricalEmployees(Plan plan,int? code,DateTimeOffset at)
        =>plan.History.Where(x=>x.NumericId==code&&x.From<=at&&at<x.Until).Select(x=>x.EmployeeId).Distinct().Take(2).ToArray();
    public sealed record ResumeResult(int Prepared,int[] Unresolved,bool AlreadyOpen);
    public async Task<ResumeResult> Resume(string actor,Guid inventoryId,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);await access.RequireCompany(actor,"Biometrics.Register",ct);
        var device=await db.AttendanceDevices.SingleAsync(x=>x.IsupDeviceId=="MCCTEST",ct);
        if(device.SerialNumber!=Serial)throw new RequestRuleException("Serial máy test không khớp.");
        await using var commandLock=await BiometricDeviceCommandLock.Acquire(db,device.Id,ct);
        await using var transaction=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
        var reset=await db.BiometricOperations.Where(x=>x.DeviceId==device.Id&&x.Kind=="ClearTestUsers"&&x.State!="Cancelled").OrderByDescending(x=>x.CreatedAt).FirstAsync(ct);
        var plan=ReadPlan(reset.ResultJson)??throw new RequestRuleException("Không đọc được lịch sử dọn máy test.");
        if(reset.State!="Completed")throw new RequestRuleException("Cần hoàn tất dọn máy test trước khi mở lại đồng bộ.");
        if(plan.ResumedAt!=null)return new(await db.AttendanceDeviceEmployeeMappings.CountAsync(x=>x.DeviceId==device.Id&&x.State!="Cleared",ct),[],true);
        var inventory=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==inventoryId&&x.ActorUserId==actor&&x.DeviceId==device.Id&&x.Kind=="ReadUsers"&&x.State=="Completed",ct);
        if(inventory?.ResultJson==null||inventory.CreatedAt<DateTimeOffset.UtcNow.AddMinutes(-2)||JsonSerializer.Deserialize<BiometricInventory>(inventory.ResultJson)?.Users.Length!=0)
            throw new RequestRuleException("Cần đọc lại và xác nhận máy test còn 0 người dùng trước khi mở đồng bộ.");
        if(await db.BiometricOperations.AnyAsync(x=>x.DeviceId==device.Id&&(x.LeaseDeviceId!=null||x.State=="Running"||x.State=="WaitingForFinger"||x.State=="Saving"||x.State=="Verifying"),ct))
            throw new RequestRuleException("Máy test còn thao tác đang chạy.");
        var old=await db.AttendanceDeviceEmployeeMappings.Where(x=>x.DeviceId==device.Id).ToArrayAsync(ct);
        if(old.Any(x=>x.State!="Cleared"))throw new RequestRuleException("Có liên kết mới sau khi dọn máy; cần đối chiếu trước khi mở lại.");
        var now=DateTimeOffset.UtcNow;
        var people=await db.Employees.AsNoTracking().Where(x=>x.isActive).ToArrayAsync(ct);
        var globals=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.IsActive&&x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).ToArrayAsync(ct);
        var production=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().Where(x=>x.DeviceId!=device.Id&&x.State=="UserVerified").ToArrayAsync(ct);
        var prepared=new List<AttendanceDeviceEmployeeMapping>();var unresolved=new List<int>();
        foreach(var person in people)
        {
            var common=globals.Where(x=>x.EmployeeId==person.EmployeeID).Select(x=>x.DeviceEmployeeCode).Distinct().ToArray();
            var codes=common.Length>0?common:production.Where(x=>x.EmployeeId==person.EmployeeID).Select(x=>x.DeviceEmployeeCode).Distinct().ToArray();
            if(codes.Length!=1||!BiometricIdentity.TryId(codes[0],out var number)) {unresolved.Add(person.EmployeeID);continue;}
            if(globals.Any(x=>x.EmployeeId!=person.EmployeeID&&BiometricIdentity.TryId(x.DeviceEmployeeCode,out var other)&&other==number))
                throw new RequestRuleException("ID chung đang thuộc nhân viên khác; chưa mở lại đồng bộ.");
            prepared.Add(new(){DeviceId=device.Id,EmployeeId=person.EmployeeID,DeviceEmployeeCode=number.ToString(System.Globalization.CultureInfo.InvariantCulture),NumericId=number,
                IdentityName=BiometricIdentity.Name(person),State="Reserved",EffectiveFrom=now,Message="Đã giữ ID chung theo máy thật; chờ xác minh trên MCCTEST."});
        }
        if(prepared.GroupBy(x=>x.NumericId).Any(x=>x.Count()>1))throw new RequestRuleException("Có ID chung trùng giữa các nhân viên; chưa mở đồng bộ.");
        plan.ClearedAt??=reset.UpdatedAt;
        plan.History=old.Select(x=>new HistoricalBinding(x.EmployeeId,x.NumericId,x.EffectiveFrom,x.VerifiedAt??plan.ClearedAt.Value)).ToList();
        plan.ResumedAt=now;reset.ResultJson=JsonSerializer.Serialize(plan);
        reset.Message="Đã mở lại đồng bộ MCCTEST theo ID chung. Lịch sử ID trước khi dọn máy được giữ riêng để đối chiếu.";reset.UpdatedAt=now;
        db.AttendanceDeviceEmployeeMappings.RemoveRange(old);
        await db.SaveChangesAsync(ct);
        db.AttendanceDeviceEmployeeMappings.AddRange(prepared);
        EmployeeBiometricService.Audit(db,reset);
        db.AuditLogs.Add(new(){UserID=actor,Action="ResumeTestSync",EntityName="AttendanceDevice",EntityID=device.Id.ToString(),
            NewValues=JsonSerializer.Serialize(new{reset.Id,inventoryId,Prepared=prepared.Count,Unresolved=unresolved.ToArray()})});
        await db.SaveChangesAsync(ct);if(transaction!=null)await transaction.CommitAsync(ct);
        return new(prepared.Count,unresolved.ToArray(),false);
    }
    public async Task<BiometricOperation> Queue(string actor,Guid requestId,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Delete",ct);
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        var device=await db.AttendanceDevices.SingleAsync(x=>x.IsupDeviceId=="MCCTEST",ct);
        if(device.SerialNumber!=Serial)throw new RequestRuleException("Serial máy test không khớp; không tạo lệnh xóa.");
        var repeated=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==requestId,ct);
        if(repeated!=null)
        {
            if(repeated.Kind!="ClearTestUsers"||repeated.DeviceId!=device.Id)throw new RequestRuleException("Mã yêu cầu đã dùng cho thao tác khác.");
            if(repeated.State is "Failed" or "VerificationRequired")
            {
                repeated.State="Queued";repeated.AutoDispatch=true;repeated.NextAttemptAt=DateTimeOffset.UtcNow;
                repeated.Message="Đọc lại ID còn trên MCCTEST trước khi tiếp tục lệnh xóa đã yêu cầu.";
                EmployeeBiometricService.Audit(db,repeated);await db.SaveChangesAsync(ct);
            }
            return repeated;
        }
        await using var commandLock=await BiometricDeviceCommandLock.Acquire(db,device.Id,ct);
        await using var transaction=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
        if(await db.BiometricOperations.AnyAsync(x=>x.DeviceId==device.Id&&(x.LeaseDeviceId!=null||x.State=="Running"||x.State=="WaitingForFinger"||x.State=="Saving"||x.State=="Verifying"),ct))
            throw new RequestRuleException("Máy test còn phiên thu hoặc thao tác cần kết thúc trước khi xóa.");
        var pending=await db.BiometricOperations.Where(x=>x.DeviceId==device.Id&&(x.State=="Queued"||x.State=="WaitingForDevice"||x.State=="BatchRunning")).ToArrayAsync(ct);
        foreach(var old in pending)
        {
            old.State="Cancelled";old.Message="Đã hủy lệnh chờ theo yêu cầu xóa toàn bộ ID trên MCCTEST.";
            old.AutoDispatch=false;old.UpdatedAt=DateTimeOffset.UtcNow;EmployeeBiometricService.Audit(db,old);
        }
        var anchor=await db.Employees.OrderBy(x=>x.EmployeeID).Select(x=>x.EmployeeID).FirstAsync(ct);
        var operation=new BiometricOperation{ActorUserId=actor,ClientRequestId=requestId,EmployeeId=anchor,DeviceId=device.Id,Kind="ClearTestUsers",FingerSlot=0,
            ConfirmOverwrite=true,AutoDispatch=true,ExpiresAt=DateTimeOffset.MaxValue,ResultJson=JsonSerializer.Serialize(new Plan{Serial=Serial}),
            Message="Chờ MCCTEST kết nối để xóa toàn bộ người dùng trên đúng máy test. Giữ dữ liệu server."};
        db.BiometricOperations.Add(operation);EmployeeBiometricService.Audit(db,operation);
        await db.SaveChangesAsync(ct);if(transaction!=null)await transaction.CommitAsync(ct);
        return operation;
    }
}
