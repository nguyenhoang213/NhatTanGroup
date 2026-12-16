using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class BiometricCommandProcessor
{
    private async Task ConfirmUserName(BiometricOperation op,Employee employee,AttendanceDevice device,long generation,CancellationToken ct)
    {
        // Explicit confirmation applies only to this employee's unique existing
        // attendance ID. It cannot claim another reserved ID or replace biometrics.
        var common=await access.DeviceCode(employee.EmployeeID,ct);
        if(!BiometricIdentity.TryId(common,out var numeric))throw new RequestRuleException("Chưa có ID chấm công chung hợp lệ để xác nhận tên.");
        var now=DateTimeOffset.UtcNow;
        var otherCodes=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.EmployeeId!=employee.EmployeeID&&x.IsActive&&x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).Select(x=>x.DeviceEmployeeCode).ToArrayAsync(ct);
        if(otherCodes.Any(x=>BiometricIdentity.TryId(x,out var other)&&other==numeric))throw new RequestRuleException("ID chung có biểu diễn trùng với nhân viên khác; không đổi tên.");
        if(await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceId==device.Id&&x.NumericId==numeric&&x.EmployeeId!=employee.EmployeeID,ct))
            throw new RequestRuleException("ID đã liên kết nhân viên khác; không đổi tên.");
        var binding=await db.AttendanceDeviceEmployeeMappings.AsNoTracking().SingleOrDefaultAsync(x=>x.DeviceId==device.Id&&x.EmployeeId==employee.EmployeeID,ct);
        if(binding!=null&&binding.NumericId!=numeric)throw new RequestRuleException("ID riêng khác ID chung; đối chiếu liên kết trước khi xác nhận tên.");
        var matches=transport.ListUsers(device.IsupDeviceId!,generation).Where(x=>BiometricIdentity.TryId(x.Code,out var value)&&value==numeric).ToArray();
        if(matches.Length==0)return;
        if(matches.Length!=1)throw new RequestRuleException("Máy có nhiều biểu diễn của ID; không đổi tên.");
        var current=matches[0];var name=BiometricIdentity.Name(employee);
        if(current.Name==name)return;
        if(op.NativeMutationStarted&&op.DeviceEmployeeCode!=current.Code)throw new RequestRuleException("ID của lệnh đã thay đổi; không gửi lại lệnh đổi tên.");
        op.DeviceEmployeeCode=current.Code;op.NativeMutationStarted=true;
        db.AuditLogs.Add(new(){EmployeeID=employee.EmployeeID,UserID=op.ActorUserId,Action="RenameApproved",EntityName="AttendanceDeviceEmployeeMapping",EntityID=device.Id+":"+current.Code,
            OldValues=JsonSerializer.Serialize(new{current.Code,current.Name}),NewValues=JsonSerializer.Serialize(new{current.Code,Name=name})});
        await db.SaveChangesAsync(ct);
        transport.RenameUser(device.IsupDeviceId!,generation,current.Code,current.Name,name);
        db.AuditLogs.Add(new(){EmployeeID=employee.EmployeeID,UserID=op.ActorUserId,Action="RenameConfirmed",EntityName="AttendanceDeviceEmployeeMapping",EntityID=device.Id+":"+current.Code});
        await db.SaveChangesAsync(ct);
    }
}
