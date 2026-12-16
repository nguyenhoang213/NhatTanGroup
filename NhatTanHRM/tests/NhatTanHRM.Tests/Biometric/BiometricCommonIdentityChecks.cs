using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Tests.Biometric;

public static class BiometricCommonIdentityChecks
{
    private sealed class Store(AuthorizationStateV2 state):IAuthorizationStoreV2
    {public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default)=>Task.FromResult<AuthorizationStateV2?>(state);}
    public static async Task Run(Action<bool,string> check)
    {
        var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        var state=new AuthorizationStateV2(new("actor",true,null,1,true,false,42,true,1,2),new(DataScopeV2.All,42,1,2,new HashSet<int>()),
            permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1);
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("common-id-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        db.Employees.Add(new(){EmployeeID=42,EmployeeCode="SYNTHETIC",FirstName="Fixture",LastName="Synthetic",isActive=true});
        db.AttendanceDevices.AddRange(new AttendanceDevice{Id=9,Name="Production",IsupDeviceId="SYNTHETIC"},new AttendanceDevice{Id=11,Name="Other production",IsupDeviceId="OTHER"},new AttendanceDevice{Id=22,Name="Test",IsupDeviceId="MCCTEST"});
        db.AttendanceDeviceEmployeeMappings.AddRange(new AttendanceDeviceEmployeeMapping{EmployeeId=42,DeviceId=9,DeviceEmployeeCode="61",NumericId=61,State="UserVerified",VerifiedAt=DateTimeOffset.UtcNow},
            new AttendanceDeviceEmployeeMapping{EmployeeId=42,DeviceId=11,DeviceEmployeeCode="2",NumericId=2},new AttendanceDeviceEmployeeMapping{EmployeeId=42,DeviceId=22,DeviceEmployeeCode="74",NumericId=74});
        await db.SaveChangesAsync();
        var service=new BiometricCommonIdentity(db,new BiometricAccess(db,new AuthorizationEngineV2(new Store(state))));
        var preview=await service.AdoptProduction("actor",false,default,42,true);
        check(preview.Single().Code=="61"&&preview.Single().RemovedReservations==2&&await db.AttendanceEmployeeMappings.CountAsync()==0&&await db.AttendanceDeviceEmployeeMappings.CountAsync()==3,
            "Common ID preview uses the verified production ID without changing data");
        await service.AdoptProduction("actor",true,default,42,true);
        check((await db.AttendanceEmployeeMappings.SingleAsync()).DeviceEmployeeCode=="61"&&await db.AttendanceDeviceEmployeeMappings.CountAsync()==1,
            "Adopting the common ID removes only the explicitly selected unused reservations");
        check((await db.AttendanceDeviceEmployeeMappings.SingleAsync()).State=="UserVerified"&&await db.AuditLogs.CountAsync(x=>x.Action=="ReleaseReservedId")==2,
            "Verified production identity is retained and removed reservations remain in audit");
        var maxAction=db.Model.FindEntityType(typeof(AuditLog))!.FindProperty(nameof(AuditLog.Action))!.GetMaxLength()!.Value;
        check((await db.AuditLogs.Select(x=>x.Action).ToListAsync()).All(x=>x.Length<=maxAction),"Identity audit action names fit the persisted model limit");
        var repeated=await service.AdoptProduction("actor",true,default,42,true);
        check(!repeated.Single().Added&&repeated.Single().RemovedReservations==0&&await db.AttendanceEmployeeMappings.CountAsync()==1,"Common ID adoption is idempotent");
        foreach(var device in await db.AttendanceDevices.ToArrayAsync()){device.IsActive=true;device.IsRegistered=true;}
        db.Employees.Add(new(){EmployeeID=43,EmployeeCode="SYNTHETIC43",FirstName="Second",LastName="Synthetic",isActive=true});
        db.AttendanceDeviceEmployeeMappings.Add(new(){EmployeeId=43,DeviceId=9,DeviceEmployeeCode="62",NumericId=62,State="UserVerified",VerifiedAt=DateTimeOffset.UtcNow});
        await db.SaveChangesAsync();await service.AdoptProduction("actor",true,default,43,false,true);
        check(await db.AttendanceDeviceEmployeeMappings.CountAsync(x=>x.EmployeeId==43&&x.NumericId==62)==3&&await db.AttendanceDeviceEmployeeMappings.CountAsync(x=>x.EmployeeId==43&&x.State=="Reserved")==2,
            "Adoption reserves the chosen ID on missing devices before attendance fallback can misattribute it");
        db.AttendanceDeviceEmployeeMappings.Add(new(){EmployeeId=42,DeviceId=22,DeviceEmployeeCode="74",NumericId=74,State="UserVerified",VerifiedAt=DateTimeOffset.UtcNow});
        await db.SaveChangesAsync();
        await service.AdoptProduction("actor",true,default,42,true);
        check(await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceId==22&&x.State=="UserVerified"),"A verified test identity is never deleted as an unused reservation");
        db.AttendanceDeviceEmployeeMappings.Add(new(){EmployeeId=42,DeviceId=11,DeviceEmployeeCode="77",NumericId=77});
        db.BiometricOperations.Add(new(){EmployeeId=42,DeviceId=11,DeviceEmployeeCode="77",NativeMutationStarted=true,Kind="Sync",State="Failed",ActorUserId="actor",ClientRequestId=Guid.NewGuid()});
        await db.SaveChangesAsync();
        try{await service.AdoptProduction("actor",true,default,42,true);throw new Exception("Uncertain native reservation was removed");}
        catch(RequestRuleException){check(await db.AttendanceDeviceEmployeeMappings.AnyAsync(x=>x.DeviceEmployeeCode=="77"),"A reservation with an uncertain native write is preserved for reconciliation");}
    }
}
