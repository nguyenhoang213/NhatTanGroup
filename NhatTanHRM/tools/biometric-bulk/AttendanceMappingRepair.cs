using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

internal static class AttendanceMappingRepair
{
    // Explicit operator request, 08/12: five specified IDs only. No startup/backfill job.
    public static async Task<object> Run(ApplicationDbContext db,BiometricAccess access,ApplicationUser actor)
    {
        foreach(var permission in new[]{"AttendanceMappings.Edit","AttendanceEvents.Reprocess","Employees.Create","Biometrics.Sync"})
            await access.RequireCompany(actor.Id,permission,default);
        new HttpContextAccessor().HttpContext=new DefaultHttpContext{User=new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier,actor.Id),new Claim(ClaimTypes.Name,actor.UserName??actor.Id)],"AuthenticatedOperator"))};
        var locks=new List<BiometricDeviceCommandLock>();
        try
        {
            foreach(var id in new[]{9,13,16})locks.Add(await BiometricDeviceCommandLock.Acquire(db,id,default));
            await using var allocation=await EmployeeCodeAllocationLock.Acquire(db);
            await using var tx=await db.Database.BeginTransactionAsync(default(CancellationToken));
            var from=new DateTimeOffset(2026,11,1,0,0,0,TimeSpan.FromHours(7));
            var now=DateTimeOffset.UtcNow;
            var restaurant=await db.AttendanceDevices.SingleAsync(x=>x.Id==9&&x.IsActive&&x.IsRegistered);
            var people=await db.Employees.ToArrayAsync();
            var matches=people.Where(x=>BiometricIdentity.Normalize(x.LastName+" "+x.FirstName)==BiometricIdentity.Normalize("Nguyễn Văn Quang")).ToArray();
            if(matches.Length>1)throw new RequestRuleException("Có nhiều Nguyễn Văn Quang; cần đối chiếu.");
            var quang=matches.SingleOrDefault();
            if(quang==null)
            {
                quang=new(){EmployeeCode=await BusinessCodeGenerator.NextAsync(db.Employees.Select(x=>x.EmployeeCode),"NV",6),
                    LastName="Nguyễn Văn",FirstName="Quang",BranchID=restaurant.BranchId,isActive=true};
                Validator.ValidateObject(quang,new ValidationContext(quang),true);
                db.Employees.Add(quang);await db.SaveChangesAsync();
            }
            var targets=new[]{(Employee:quang.EmployeeID,Code:"165",Device:9),(Employee:1086,Code:"204",Device:13),
                (Employee:1111,Code:"205",Device:16),(Employee:1085,Code:"206",Device:13),(Employee:1155,Code:"143",Device:9)};
            var result=new List<object>();
            foreach(var target in targets)
            {
                var employee=await db.Employees.SingleAsync(x=>x.EmployeeID==target.Employee&&x.isActive);
                var mappings=await db.AttendanceEmployeeMappings.Where(x=>x.DeviceEmployeeCode==target.Code).ToArrayAsync();
                if(mappings.Any(x=>x.EmployeeId!=target.Employee&&x.IsActive&&(x.EffectiveTo==null||x.EffectiveTo>from)))throw new RequestRuleException("ID có chủ khác trong khoảng cần sửa.");
                var mapping=mappings.SingleOrDefault(x=>x.EmployeeId==target.Employee&&x.IsActive&&x.EffectiveTo==null);
                if(mapping==null)
                {
                    if(await db.AttendanceEmployeeMappings.AnyAsync(x=>x.EmployeeId==target.Employee&&x.IsActive&&x.EffectiveTo==null))throw new RequestRuleException("Nhân viên đang có ID chung khác.");
                    mapping=new(){EmployeeId=target.Employee,DeviceEmployeeCode=target.Code,EffectiveFrom=from,IsActive=true};db.AttendanceEmployeeMappings.Add(mapping);
                }
                else if(mapping.EffectiveFrom>from)
                {
                    db.AuditLogs.Add(new(){EmployeeID=target.Employee,UserID=actor.Id,EntityName="AttendanceEmployeeMapping",EntityID=mapping.Id.ToString(),Action="RepairEffectiveFrom",
                        OldValues=JsonSerializer.Serialize(new{mapping.EffectiveFrom}),NewValues=JsonSerializer.Serialize(new{EffectiveFrom=from,UserRequested=true})});
                    mapping.EffectiveFrom=from;
                }
                var numeric=int.Parse(target.Code);
                var binding=await db.AttendanceDeviceEmployeeMappings.SingleOrDefaultAsync(x=>x.DeviceId==target.Device&&x.NumericId==numeric);
                if(binding!=null&&binding.EmployeeId!=target.Employee)throw new RequestRuleException("ID nguồn đang thuộc nhân viên khác.");
                if(binding==null)
                {
                    binding=new(){DeviceId=target.Device,EmployeeId=target.Employee,NumericId=numeric,DeviceEmployeeCode=target.Code,
                        IdentityName=BiometricIdentity.Name(employee),AcceptedLegacyName="Nguyen Van Quang",EffectiveFrom=from,
                        Message="Người dùng xác nhận ID 165 là Nguyễn Văn Quang tại Nhà Hàng; chờ đọc lại thiết bị."};
                    db.AttendanceDeviceEmployeeMappings.Add(binding);
                }
                else
                {
                    if(binding.State!="UserVerified")throw new RequestRuleException("Nguồn chưa được xác minh; chưa sửa khoảng lịch sử.");
                    if(binding.EffectiveFrom>from)
                    {
                        db.AuditLogs.Add(new(){EmployeeID=target.Employee,UserID=actor.Id,EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),Action="RepairEffectiveFrom",
                            OldValues=JsonSerializer.Serialize(new{binding.EffectiveFrom}),NewValues=JsonSerializer.Serialize(new{EffectiveFrom=from,Code=target.Code,Device=target.Device})});
                        binding.EffectiveFrom=from;
                    }
                }
                var events=await db.AttendanceEvents.Where(x=>x.DeviceId==target.Device&&x.DeviceEmployeeCode==target.Code&&x.EmployeeId==null&&
                    x.Status==AttendanceEventStatus.Unmapped&&x.OccurredAt>=from).ToArrayAsync();
                foreach(var item in events)
                {
                    item.EmployeeId=target.Employee;item.Status=AttendanceEventStatus.Mapped;item.ErrorReason=null;
                    db.AttendanceEventResolutions.Add(new(){EventId=item.Id,EmployeeId=target.Employee,ActorId=actor.Id,CreatedAt=now,
                        Reason="Người dùng yêu cầu đối chiếu ID "+target.Code+" trên máy "+target.Device+"; sửa khoảng hiệu lực từ 01/11/2026."});
                }
                db.AuditLogs.Add(new(){EmployeeID=target.Employee,UserID=actor.Id,EntityName="AttendanceMappingRepair",EntityID=target.Code,Action="Reprocess",
                    NewValues=JsonSerializer.Serialize(new{target.Device,target.Code,From=from,EventIds=events.Select(x=>x.Id).ToArray(),UserConfirmed=target.Code=="165"})});
                result.Add(new{employee.EmployeeID,employee.EmployeeCode,target.Code,target.Device,Reprocessed=events.Length});
            }
            foreach(var device in await db.AttendanceDevices.Where(x=>x.IsActive&&x.IsRegistered&&x.IsupDeviceId!=null&&x.Id!=9).ToArrayAsync())
                if(!await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceId==device.Id&&(x.EmployeeId==quang.EmployeeID||x.NumericId==165)))
                    db.AttendanceDeviceEmployeeMappings.Add(new(){DeviceId=device.Id,EmployeeId=quang.EmployeeID,NumericId=165,DeviceEmployeeCode="165",
                        IdentityName=BiometricIdentity.Name(quang),EffectiveFrom=now,Message="Giữ ID chung; chưa xác minh nhân viên trên máy đích."});
            await db.SaveChangesAsync();await tx.CommitAsync();return result;
        }
        finally{for(var i=locks.Count-1;i>=0;i--)await locks[i].DisposeAsync();}
    }
}
