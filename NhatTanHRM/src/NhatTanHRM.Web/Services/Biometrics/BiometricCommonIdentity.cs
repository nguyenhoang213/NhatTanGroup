using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

// Adopt IDs already verified on production terminals. This never renumbers a terminal user.
public sealed class BiometricCommonIdentity(ApplicationDbContext db,BiometricAccess access)
{
    public sealed record Result(int EmployeeId,string EmployeeCode,string Code,bool Added,int RemovedReservations);
    public async Task<Result[]> AdoptProduction(string actor,bool apply,CancellationToken ct,int? employeeId=null,bool removeUnusedReservations=false,bool reserveMissing=false)
    {
        if(removeUnusedReservations&&!employeeId.HasValue)throw new RequestRuleException("Chọn rõ nhân viên trước khi bỏ ID giữ chỗ.");
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        await access.RequireCompany(actor,"Biometrics.Register",ct);
        await using var transaction=apply&&db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
        if(apply&&db.Database.IsSqlServer())
        {
            // Match command locks first; do not change a reservation underneath a native operation.
            foreach(var device in await db.AttendanceDevices.OrderBy(x=>x.Id).Select(x=>x.Id).ToArrayAsync(ct))
            {
                var resource="Biometrics.DeviceCommand."+device;
                await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={resource},@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000; IF @r<0 THROW 51110,'Biometric device command is busy.',1;",ct);
            }
            await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource='Biometrics.CommonIdentity',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000; IF @r<0 THROW 51110,'Common identity is busy.',1;",ct);
        }
        var now=DateTimeOffset.UtcNow;
        var people=await db.Employees.Where(x=>x.isActive&&(!employeeId.HasValue||x.EmployeeID==employeeId.Value)).OrderBy(x=>x.EmployeeCode).ToArrayAsync(ct);
        var devices=await db.AttendanceDevices.ToDictionaryAsync(x=>x.Id,ct);
        var bindings=await db.AttendanceDeviceEmployeeMappings.ToArrayAsync(ct);
        var globals=await db.AttendanceEmployeeMappings.Where(x=>x.IsActive&&x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).ToArrayAsync(ct);
        var candidates=new List<(Employee Person,string Code)>();
        foreach(var person in people)
        {
            var codes=bindings.Where(x=>x.EmployeeId==person.EmployeeID&&x.State=="UserVerified"&&devices[x.DeviceId].IsupDeviceId!="MCCTEST")
                .Select(x=>x.DeviceEmployeeCode).Distinct().ToArray();
            if(codes.Length==0)continue; // A newly created employee has no verified production identity yet.
            if(codes.Length!=1||!BiometricIdentity.TryId(codes[0],out _))throw new RequestRuleException("ID trên máy thật chưa thống nhất: "+person.EmployeeCode);
            var prior=globals.Where(x=>x.EmployeeId==person.EmployeeID).ToArray();
            if(prior.Length>1||prior.Length==1&&prior[0].DeviceEmployeeCode!=codes[0])throw new RequestRuleException("ID chung khác ID đã xác minh trên máy thật: "+person.EmployeeCode);
            var numeric=int.Parse(codes[0],System.Globalization.CultureInfo.InvariantCulture);
            if(globals.Any(x=>x.EmployeeId!=person.EmployeeID&&BiometricIdentity.TryId(x.DeviceEmployeeCode,out var other)&&other==numeric))
                throw new RequestRuleException("ID chung đã thuộc nhân viên khác; không đổi hoặc ghi đè.");
            candidates.Add((person,codes[0]));
        }
        if(candidates.GroupBy(x=>int.Parse(x.Code,System.Globalization.CultureInfo.InvariantCulture)).Any(x=>x.Count()>1))
            throw new RequestRuleException("Nhiều nhân viên dùng cùng ID trên các máy thật; chưa áp dụng phương án.");
        var results=new List<Result>();
        foreach(var candidate in candidates)
        {
            var person=candidate.Person;
            var added=!globals.Any(x=>x.EmployeeId==person.EmployeeID);
            var obsolete=removeUnusedReservations?
                bindings.Where(x=>x.EmployeeId==person.EmployeeID&&x.DeviceEmployeeCode!=candidate.Code&&x.State=="Reserved"&&x.VerifiedAt==null).ToArray():[];
            foreach(var binding in obsolete)
            {
                if(await db.BiometricOperations.AnyAsync(x=>x.EmployeeId==person.EmployeeID&&x.DeviceId==binding.DeviceId&&
                    (x.LeaseDeviceId!=null||x.State=="Running"||x.State=="WaitingForFinger"||x.State=="Saving"||x.State=="Verifying"||
                     x.DeviceEmployeeCode==binding.DeviceEmployeeCode&&x.NativeMutationStarted),ct)||
                    await db.AttendanceEvents.AnyAsync(x=>x.EmployeeId==person.EmployeeID&&x.DeviceId==binding.DeviceId&&x.DeviceEmployeeCode==binding.DeviceEmployeeCode,ct))
                    throw new RequestRuleException("ID cũ có phiên hoặc dữ liệu cần đối chiếu; chưa xóa liên kết.");
            }
            results.Add(new(person.EmployeeID,person.EmployeeCode,candidate.Code,added,obsolete.Length));
            if(!apply)continue;
            if(added)
            {
                db.AttendanceEmployeeMappings.Add(new(){EmployeeId=person.EmployeeID,DeviceEmployeeCode=candidate.Code,IsActive=true,EffectiveFrom=now});
                if(reserveMissing)
                {
                    var numeric=int.Parse(candidate.Code,System.Globalization.CultureInfo.InvariantCulture);
                    foreach(var device in devices.Values.Where(x=>x.IsActive&&x.IsRegistered&&x.IsupDeviceId!=null))
                    {
                        if(bindings.Any(x=>x.DeviceId==device.Id&&(x.EmployeeId==person.EmployeeID||x.NumericId==numeric)))continue;
                        db.AttendanceDeviceEmployeeMappings.Add(new(){EmployeeId=person.EmployeeID,DeviceId=device.Id,DeviceEmployeeCode=candidate.Code,NumericId=numeric,
                            IdentityName=BiometricIdentity.Name(person),FromLegacyMapping=true,EffectiveFrom=now,Message="Đã giữ ID chung; chờ máy xác minh đúng người trước khi đồng bộ."});
                    }
                }
                db.AuditLogs.Add(new(){EmployeeID=person.EmployeeID,UserID=actor,Action="AdoptCommonId",EntityName="AttendanceEmployeeMapping",
                    NewValues=System.Text.Json.JsonSerializer.Serialize(new{person.EmployeeID,DeviceEmployeeCode=candidate.Code,Source="VerifiedProductionDevices"})});
            }
            foreach(var binding in obsolete)
            {
                db.AuditLogs.Add(new(){EmployeeID=person.EmployeeID,UserID=actor,Action="ReleaseReservedId",EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),
                    OldValues=System.Text.Json.JsonSerializer.Serialize(new{binding.DeviceId,binding.DeviceEmployeeCode,binding.State}),
                    NewValues=System.Text.Json.JsonSerializer.Serialize(new{commonId=candidate.Code,nativeDeletion=false})});
                db.AttendanceDeviceEmployeeMappings.Remove(binding);
            }
        }
        if(apply){await db.SaveChangesAsync(ct);if(transaction!=null)await transaction.CommitAsync(ct);}
        return results.ToArray();
    }
}
