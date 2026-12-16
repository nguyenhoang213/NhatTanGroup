using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

internal static class BiometricImportIdentity
{
    public static async Task<AttendanceDeviceEmployeeMapping> Bind(ApplicationDbContext db,Employee employee,AttendanceDevice device,
        DeviceUser user,string actor,bool identityConfirmed,CancellationToken ct)
    {
        if(!BiometricIdentity.TryId(user.Code,out var numeric)||string.IsNullOrWhiteSpace(user.Name)||user.Name.Length>100)
            throw new RequestRuleException("ID hoặc tên trên máy không hợp lệ; không nhập nhân viên này.");
        await using var tx=db.Database.IsRelational()&&db.Database.CurrentTransaction==null?await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted,ct):null;
        if(db.Database.IsSqlServer())
        {
            var resource="Biometrics.DeviceIdentity."+device.Id;
            await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={resource},@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=15000; IF @r<0 THROW 51110,'Device identity is busy.',1;",ct);
        }
        var binding=await db.AttendanceDeviceEmployeeMappings.SingleOrDefaultAsync(x=>x.DeviceId==device.Id&&x.EmployeeId==employee.EmployeeID,ct);
        if(binding!=null&&(binding.NumericId!=numeric||binding.DeviceEmployeeCode!=user.Code))
            throw new RequestRuleException("Nhân viên đã có ID khác trên máy này. Không đổi ID hoặc nhập đè.");
        if(await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceId==device.Id&&x.NumericId==numeric&&x.EmployeeId!=employee.EmployeeID,ct))
            throw new RequestRuleException("ID trên máy đã thuộc nhân viên khác trong hệ thống. Không nhập đè.");
        var name=BiometricIdentity.Normalize(user.Name);
        var matches=name==BiometricIdentity.Normalize(employee.LastName+" "+employee.FirstName)||name==BiometricIdentity.Normalize(BiometricIdentity.Name(employee))||
            binding!=null&&BiometricIdentity.Owns(binding,user);
        if(!matches&&!identityConfirmed)throw new RequestRuleException("Tên trên máy chưa khớp hồ sơ. Cần xác nhận rõ liên kết nhân viên trước khi lấy dữ liệu.");
        var before=binding==null?null:JsonSerializer.Serialize(new{binding.DeviceEmployeeCode,binding.AcceptedLegacyName,binding.State});
        if(binding==null)
        {
            binding=new(){DeviceId=device.Id,EmployeeId=employee.EmployeeID,NumericId=numeric,DeviceEmployeeCode=user.Code,
                IdentityName=BiometricIdentity.Name(employee),AcceptedLegacyName=user.Name,Message="Đã đối chiếu danh sách trên máy; chờ Worker xác minh lại trước khi lấy mẫu."};
            db.AttendanceDeviceEmployeeMappings.Add(binding);
        }
        else if(!BiometricIdentity.Owns(binding,user))binding.AcceptedLegacyName=user.Name;
        await db.SaveChangesAsync(ct);
        db.AuditLogs.Add(new(){EmployeeID=employee.EmployeeID,UserID=actor,Action="ImportIdentity",EntityName="AttendanceDeviceEmployeeMapping",EntityID=binding.Id.ToString(),
            OldValues=before,NewValues=JsonSerializer.Serialize(new{binding.DeviceId,binding.EmployeeId,binding.DeviceEmployeeCode,binding.AcceptedLegacyName,identityConfirmed}),
            Description="Đối chiếu ID hiện có để lấy dữ liệu từ máy; không cấp ID mới và không thay đổi dữ liệu trên thiết bị."});
        await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);return binding;
    }
}
