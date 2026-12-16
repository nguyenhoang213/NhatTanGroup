using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Models.AuthorizationV2;
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class AttendanceDeviceActivityChecks
{
    public static async Task RunAsync(Action<string,bool> check)
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("device-activity-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        using var scope = db.SuspendAuthorizationScopeV2();
        var device = new AttendanceDevice {Id=9,Name="RAM device",Code="RAM9",IsActive=true,IsRegistered=true,IsupDeviceId="RAM-ISUP",IsupKeyCiphertext="unchanged-key"};
        var queued = new BiometricOperation {DeviceId=9,EmployeeId=42,Kind="Sync",State="Queued",AutoDispatch=true};
        var offline = new BiometricOperation {DeviceId=9,EmployeeId=42,Kind="Delete",State="WaitingForDevice",AutoDispatch=true};
        var batch = new BiometricOperation {DeviceId=9,EmployeeId=42,Kind="BulkSync",State="BatchRunning"};
        var completed = new BiometricOperation {DeviceId=9,EmployeeId=42,Kind="Sync",State="Completed",AutoDispatch=true};
        var other = new BiometricOperation {DeviceId=10,EmployeeId=42,Kind="Sync",State="Queued",AutoDispatch=true};
        db.AttendanceDevices.Add(device);
        db.BiometricOperations.AddRange(queued,offline,batch,completed,other);
        db.AttendanceEvents.Add(new AttendanceEvent {Id=12,DeviceId=9,EmployeeId=42,RawPayload="unchanged-punch",OccurredAt=DateTimeOffset.UtcNow});
        db.EmployeeBiometricTemplates.Add(new EmployeeBiometricTemplate {Id=3,EmployeeId=42,FingerSlot=1,SourceDeviceId=9,EncryptedTemplate=[1,2,3]});
        db.BiometricDeviceCapabilities.Add(new BiometricDeviceCapability {DeviceId=9,Online=true});
        await db.SaveChangesAsync();
        var activity = new AttendanceDeviceActivity(db);
        device.IsActive=false;device.Version=Guid.NewGuid();
        var count=await activity.SaveAsync(device,"operator",default);
        check("Stopping a device cancels only its queued, offline and batch commands",count==3&&new[]{queued,offline,batch}.All(o=>o.State=="Cancelled"&&!o.AutoDispatch&&o.CancelRequested));
        check("Stopping preserves finished history and commands on other devices",completed.State=="Completed"&&other.State=="Queued"&&other.AutoDispatch);
        check("Stopping retains registration, encryption key, received punches and biometric data",device.IsRegistered&&device.IsupDeviceId=="RAM-ISUP"&&device.IsupKeyCiphertext=="unchanged-key"&&(await db.AttendanceEvents.SingleAsync()).RawPayload=="unchanged-punch"&&(await db.EmployeeBiometricTemplates.SingleAsync()).EncryptedTemplate.SequenceEqual(new byte[]{1,2,3}));
        check("Stopping records an activity audit and each cancelled command",await db.AuditLogs.CountAsync(a=>a.EntityName==nameof(AttendanceDevice))==1&&await db.BiometricAudits.CountAsync()==3&&!await db.BiometricDeviceCapabilities.AnyAsync(c=>c.Online));
        device.IsActive=true;device.Version=Guid.NewGuid();
        await activity.SaveAsync(device,"operator",default);
        check("Restarting never automatically replays cancelled commands",device.IsActive&&new[]{queued,offline,batch}.All(o=>o.State=="Cancelled"&&!o.AutoDispatch));
        var endpoint=EndpointRegistryV2.Find("Attendance","SetDeviceActive","POST");
        check("Device activity has an explicit existing Attendance authorization mapping",endpoint!=null&&EndpointRegistryV2.Template(endpoint)?.Operation=="DeviceActivity");
        check("Device activity changes require POST and anti-forgery",typeof(AttendanceController).GetMethod("SetDeviceActive") is {} action&&action.IsDefined(typeof(HttpPostAttribute),false)&&action.IsDefined(typeof(ValidateAntiForgeryTokenAttribute),false));
        device.BranchId=8;
        await db.SaveChangesAsync();
        var context=new DefaultHttpContext {User=new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,"operator")],"test"))};
        var accessor=new HttpContextAccessor {HttpContext=context};
        foreach(var allowed in new[]{false,true})
        {
            var permission=new PermissionService(db,accessor,null!,new AuthorizationEngineV2(new Store(allowed)));
            var controller=new AttendanceController(db,permission,new EphemeralDataProtectionProvider()) {ControllerContext=new ControllerContext {HttpContext=context}};
            var result=await controller.SetDeviceActive(device.Id,false,device.Version,default);
            check(allowed?"Device stop cannot cross its assigned branch scope":"Device stop denies an account without device edit permission",result is ForbidResult&&device.IsActive);
        }
    }
    private sealed class Store(bool allowed):IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default)
        {
            var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
            return Task.FromResult<AuthorizationStateV2?>(new(new(id,true,null,1,true,false,42,true,7,null),new(DataScopeV2.OwnBranch,42,7,null,new HashSet<int>()),permissions,
                allowed?permissions.Keys.ToHashSet():new HashSet<string>(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
}
