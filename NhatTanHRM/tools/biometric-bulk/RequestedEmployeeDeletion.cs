using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.Biometrics;

internal static class RequestedEmployeeDeletion
{
    private static readonly Dictionary<string,string> Requested=new()
    {
        ["NV000122"]="Chị Bình",["NV000123"]="Chị Thuỷ",["NV000124"]="Chị Chinh",
        ["NV000128"]="Nguyen Trong An",["NV000130"]="Bui Huyen Trang",["NV000131"]="Le Cong Hoang Anh",
        ["NV000133"]="Hoang Nhat Minh",["NV000135"]="Quoc Viet"
    };
    public static async Task<object> Run(ApplicationDbContext db,BiometricAccess access,ApplicationUser actor,bool finish)
    {
        await access.RequireCompany(actor.Id,"Employees.Delete",default);
        await access.RequireCompany(actor.Id,"Biometrics.Delete",default);
        new HttpContextAccessor().HttpContext=new DefaultHttpContext{User=new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier,actor.Id),new Claim(ClaimTypes.Name,actor.UserName??actor.Id)],"AuthenticatedOperator"))};
        var codes=Requested.Keys.ToArray();
        var employees=await db.Employees.Where(x=>codes.Contains(x.EmployeeCode)).ToArrayAsync();
        if(employees.Length!=Requested.Count)throw new InvalidOperationException("Requested employee set changed; inspect before continuing.");
        foreach(var employee in employees)
        {
            if(BiometricIdentity.Normalize(employee.LastName+" "+employee.FirstName)!=BiometricIdentity.Normalize(Requested[employee.EmployeeCode]))
                throw new InvalidOperationException("Employee name/code mismatch.");
            if(await db.Users.AnyAsync(x=>x.EmployeeID==employee.EmployeeID)||await db.WorkSchedules.AnyAsync(x=>x.EmployeeId==employee.EmployeeID)||
                await db.AttendanceEvents.AnyAsync(x=>x.EmployeeId==employee.EmployeeID)||await db.EmployeeContracts.AnyAsync(x=>x.EmployeeID==employee.EmployeeID))
                throw new InvalidOperationException("Employee has account, schedule, attendance or contract; no cleanup performed.");
        }
        var ids=employees.Select(x=>x.EmployeeID).ToArray();
        var deviceIds=await db.AttendanceDeviceEmployeeMappings.Where(x=>ids.Contains(x.EmployeeId)).Select(x=>x.DeviceId).Distinct().Order().ToArrayAsync();
        var locks=new List<BiometricDeviceCommandLock>();
        try
        {
            foreach(var device in deviceIds)locks.Add(await BiometricDeviceCommandLock.Acquire(db,device,default));
            await using var transaction=await db.Database.BeginTransactionAsync();
            var operations=await db.BiometricOperations.Where(x=>ids.Contains(x.EmployeeId)).ToArrayAsync();
            if(operations.Any(x=>x.LeaseDeviceId!=null||x.State is "Running" or "WaitingForFinger" or "Saving" or "Verifying"))
                throw new InvalidOperationException("A target employee has a live biometric operation; no cleanup performed.");
            if(!finish)
            {
                foreach(var employee in employees)
                {
                    if(employee.isActive)db.AuditLogs.Add(new(){UserID=actor.Id,EmployeeID=employee.EmployeeID,Action="DeleteRequested",EntityName="Employee",EntityID=employee.EmployeeID.ToString(),
                        NewValues=JsonSerializer.Serialize(new{employee.EmployeeCode,Reason="User requested employee deletion"})});
                    employee.isActive=false;
                }
                foreach(var op in operations.Where(x=>x.Kind!="Delete"&&x.State is "Queued" or "WaitingForDevice"))
                {op.State="Cancelled";op.AutoDispatch=false;op.Message="Dừng đồng bộ vì người dùng yêu cầu xóa hồ sơ.";EmployeeBiometricService.Audit(db,op);}
            }
            else
            {
                var templates=await db.EmployeeBiometricTemplates.Where(x=>ids.Contains(x.EmployeeId)).ToArrayAsync();
                if(templates.Any(x=>!x.IsDeleted||x.DeletionRequested||x.EncryptedTemplate.Length!=0))
                    throw new InvalidOperationException("Managed biometric deletion is not complete; employee references retained.");
                if(operations.Any(x=>x.State is "Queued" or "WaitingForDevice" or "BatchRunning"))
                    throw new InvalidOperationException("A target employee still has pending operations.");
                if(await db.EmployeeAttendanceCards.AnyAsync(x=>ids.Contains(x.EmployeeId)))throw new InvalidOperationException("Attendance cards need separate deletion.");
                var bindings=await db.AttendanceDeviceEmployeeMappings.Where(x=>ids.Contains(x.EmployeeId)).ToArrayAsync();
                var common=await db.AttendanceEmployeeMappings.Where(x=>ids.Contains(x.EmployeeId)).ToArrayAsync();
                foreach(var employee in employees)
                    db.AuditLogs.Add(new(){UserID=actor.Id,EmployeeID=employee.EmployeeID,Action="DeleteDependencies",EntityName="EmployeeBiometrics",EntityID=employee.EmployeeID.ToString(),
                        OldValues=JsonSerializer.Serialize(new{employee.EmployeeCode,
                            Bindings=bindings.Where(x=>x.EmployeeId==employee.EmployeeID).Select(x=>new{x.DeviceId,x.DeviceEmployeeCode,x.State,x.EffectiveFrom,x.VerifiedAt}),
                            Operations=operations.Where(x=>x.EmployeeId==employee.EmployeeID).Select(x=>new{x.Id,x.DeviceId,x.Kind,x.State,x.DeviceEmployeeCode,x.ResultJson,x.ExpectedRevision,x.CreatedAt,x.UpdatedAt,x.NativeMutationStarted}),
                            Templates=templates.Where(x=>x.EmployeeId==employee.EmployeeID).Select(x=>new{x.Id,x.FingerSlot,x.DataFormat,x.SourceDeviceId,x.Revision,x.IsDeleted})})});
                var templateIds=templates.Select(x=>x.Id).ToArray();
                db.BiometricDeviceSyncs.RemoveRange(await db.BiometricDeviceSyncs.Where(x=>templateIds.Contains(x.TemplateId)).ToArrayAsync());
                db.EmployeeBiometricTemplates.RemoveRange(templates);
                db.AttendanceDeviceEmployeeMappings.RemoveRange(bindings);
                db.AttendanceEmployeeMappings.RemoveRange(common);
                db.BiometricOperations.RemoveRange(operations);
                // AuditLogs and BiometricAudits are intentionally retained. Employee deletion
                // itself is performed separately through MVC with authorization and CSRF.
            }
            await db.SaveChangesAsync();await transaction.CommitAsync();
            return new{stage=finish?"dependencies-removed":"deletion-requested",employees=employees.Select(x=>new{x.EmployeeID,x.EmployeeCode}),auditRetained=true};
        }
        finally{for(var index=locks.Count-1;index>=0;index--)await locks[index].DisposeAsync();}
    }
}
