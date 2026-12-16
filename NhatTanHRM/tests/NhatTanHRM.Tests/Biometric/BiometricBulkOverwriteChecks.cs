using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Tests.Biometric;

internal static class BiometricBulkOverwriteChecks
{
    public static async Task Run(Action<bool,string> check)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("bulk-overwrite-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        var store=new Store{State=new(new("actor",true,null,1,true,false,42,true,1,2),new(DataScopeV2.All,42,1,2,new HashSet<int>()),permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1)};
        var access=new BiometricAccess(db,new AuthorizationEngineV2(store));var notifier=new Notifier();var service=new EmployeeBiometricService(db,access,notifier);
        db.Employees.Add(new(){EmployeeID=42,EmployeeCode="RAM42",LastName="Nhân viên",FirstName="RAM",isActive=true});
        db.AttendanceDevices.Add(new(){Id=1,Name="Máy RAM",IsupDeviceId="RAM",IsActive=true,IsRegistered=true});
        db.AttendanceEmployeeMappings.Add(new(){EmployeeId=42,DeviceEmployeeCode="42",IsActive=true,EffectiveFrom=DateTimeOffset.UtcNow.AddDays(-1)});
        for(var slot=1;slot<=2;slot++)db.EmployeeBiometricTemplates.Add(new(){EmployeeId=42,FingerSlot=slot,Revision=1,EncryptedTemplate=[1,2,3,4]});
        var profile=new BiometricOperation{ActorUserId="actor",EmployeeId=42,DeviceId=1,Kind="SyncUser",ClientRequestId=Guid.NewGuid(),State="Completed",DeviceEmployeeCode="42"};
        var first=new BiometricOperation{ActorUserId="actor",EmployeeId=42,DeviceId=1,Kind="Sync",FingerSlot=1,ExpectedRevision=1,ClientRequestId=Guid.NewGuid(),State="OverwriteConfirmationRequired",DeviceEmployeeCode="42"};
        var second=new BiometricOperation{ActorUserId="actor",EmployeeId=42,DeviceId=1,Kind="Sync",FingerSlot=2,ExpectedRevision=1,ClientRequestId=Guid.NewGuid(),State="OverwriteConfirmationRequired",DeviceEmployeeCode="42"};
        var plan=new BiometricBulkPlan{Fingerprints=true,Jobs=[new(){EmployeeId=42,Kind="SyncUser",OperationId=profile.Id,RequestId=profile.ClientRequestId,State="Completed"},new(){EmployeeId=42,Kind="Sync",Slot=1,Revision=1,OperationId=first.Id,RequestId=first.ClientRequestId,State=first.State},new(){EmployeeId=42,Kind="Sync",Slot=2,Revision=1,OperationId=second.Id,RequestId=second.ClientRequestId,State=second.State}]};
        var batch=new BiometricOperation{ActorUserId="actor",EmployeeId=42,DeviceId=1,Kind="BulkSync",ClientRequestId=Guid.NewGuid(),State="Partial",ResultJson=JsonSerializer.Serialize(plan)};
        db.BiometricOperations.AddRange(profile,first,second,batch);await db.SaveChangesAsync();
        async Task Reject(Func<Task> action,string name){var rejected=false;try{await action();}catch(Exception e)when(e is RequestRuleException or UnauthorizedAccessException){rejected=true;}check(rejected,name);}
        await Reject(()=>service.ConfirmBulkOverwrite("other",batch.Id,first.Id,Guid.NewGuid(),default),"Bulk replacement rejects another actor");
        await Reject(()=>service.ConfirmBulkOverwrite("actor",batch.Id,profile.Id,Guid.NewGuid(),default),"Only a conflicting template row can request replacement");
        var sample=await db.EmployeeBiometricTemplates.SingleAsync(x=>x.FingerSlot==1);sample.Revision=2;await db.SaveChangesAsync();
        await Reject(()=>service.ConfirmBulkOverwrite("actor",batch.Id,first.Id,Guid.NewGuid(),default),"A changed server revision invalidates the displayed replacement choice");
        sample.Revision=1;sample.DeletionRequested=true;await db.SaveChangesAsync();
        await Reject(()=>service.ConfirmBulkOverwrite("actor",batch.Id,first.Id,Guid.NewGuid(),default),"Pending deletion cannot be bypassed through bulk replacement");
        sample.DeletionRequested=false;await db.SaveChangesAsync();
        var mapping=await db.AttendanceEmployeeMappings.SingleAsync();mapping.DeviceEmployeeCode="99";await db.SaveChangesAsync();
        await Reject(()=>service.ConfirmBulkOverwrite("actor",batch.Id,first.Id,Guid.NewGuid(),default),"A changed device identity invalidates replacement consent");
        mapping.DeviceEmployeeCode="42";await db.SaveChangesAsync();
        var request=Guid.NewGuid();var result=JsonSerializer.SerializeToElement(await service.ConfirmBulkOverwrite("actor",batch.Id,first.Id,request,default));var id=result.GetProperty("ids")[0].GetGuid();
        var confirmed=JsonSerializer.Deserialize<BiometricBulkPlan>((await db.BiometricOperations.FindAsync(id))!.ResultJson!)!;
        check(confirmed.Jobs.Single(x=>x.Slot==1&&x.Kind=="Sync").ConfirmOverwrite&&!confirmed.Jobs.Single(x=>x.Slot==2).ConfirmOverwrite,
            "Replacement consent is persisted only for the selected device employee and slot");
        check(confirmed.Jobs.Single(x=>x.Kind=="SyncUser").OperationId==profile.Id&&confirmed.Jobs.Single(x=>x.Slot==2).OperationId==second.Id,
            "Replacement retains successful profiles and other conflicts without resubmitting them");
        var replay=JsonSerializer.SerializeToElement(await service.ConfirmBulkOverwrite("actor",batch.Id,first.Id,request,default));
        check(replay.GetProperty("ids")[0].GetGuid()==id,"Lost replacement response returns the same durable confirmation batch");
        await Reject(()=>service.ConfirmBulkOverwrite("actor",batch.Id,second.Id,request,default),"A replacement request ID cannot change the selected conflict");
        await Reject(()=>service.ConfirmBulkOverwrite("actor",batch.Id,second.Id,Guid.NewGuid(),default),"Replacement cannot start a competing batch for the device");
        await new BiometricBulkCoordinator(db,access,notifier).Advance(id,default);
        var selectedRequest=confirmed.Jobs.Single(x=>x.Slot==1&&x.Kind=="Sync").RequestId;
        var dispatched=await db.BiometricOperations.SingleAsync(x=>x.ClientRequestId==selectedRequest);
        check(dispatched.ConfirmOverwrite&&dispatched.ExpectedRevision==1&&dispatched.FingerSlot==1&&dispatched.DeviceEmployeeCode=="42",
            "Coordinator forwards explicit consent with the fixed revision to the existing audited sync command");
        check(await db.BiometricOperations.CountAsync(x=>x.Kind=="Sync"&&x.FingerSlot==2)==1,"Confirming one finger never grants consent or dispatches another conflict");
        dispatched.State="Failed";await db.SaveChangesAsync();await new BiometricBulkCoordinator(db,access,notifier).Advance(id,default);
        var retry=JsonSerializer.SerializeToElement(await service.RetryBulk("actor",id,Guid.NewGuid(),default));var retryId=retry.GetProperty("ids")[0].GetGuid();
        var retried=JsonSerializer.Deserialize<BiometricBulkPlan>((await db.BiometricOperations.FindAsync(retryId))!.ResultJson!)!;
        check(retried.Jobs.All(x=>!x.ConfirmOverwrite)&&retried.ConfirmationSourceOperationId==null,"Generic retry clears replacement consent instead of reusing it silently");
    }
    private sealed class Store:IAuthorizationStoreV2
    {public AuthorizationStateV2? State;public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default)=>Task.FromResult(id==State?.Account.UserId?State:null);}
    private sealed class Notifier:IBiometricWorkerClient
    {public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>Task.FromResult(true);}
}
