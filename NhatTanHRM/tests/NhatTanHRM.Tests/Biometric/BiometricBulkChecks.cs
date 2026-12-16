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

internal static class BiometricBulkChecks
{
    public static async Task Run(Action<bool,string> check)
    {
        var options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("bulk-"+Guid.NewGuid()).Options;
        ApplicationDbContext Context()=>new(options,new HttpContextAccessor());
        var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        var store=new Store{State=new(new("bulk-user",true,null,1,true,false,42,true,1,2),new(DataScopeV2.All,42,1,2,new HashSet<int>()),permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1)};
        var notifier=new Notifier();
        BiometricAccess Access(ApplicationDbContext db)=>new(db,new AuthorizationEngineV2(store));
        EmployeeBiometricService Service(ApplicationDbContext db)=>new(db,Access(db),notifier);
        await using(var db=Context())
        {
            db.Employees.AddRange(new Employee{EmployeeID=42,EmployeeCode="NV000042",FirstName="Lan",LastName="Nguyễn",BranchID=1,isActive=true},new Employee{EmployeeID=43,EmployeeCode="NV000043",FirstName="Mai",LastName="Trần",BranchID=1,isActive=true},new Employee{EmployeeID=44,EmployeeCode="NV000044",FirstName="Inactive",isActive=false});
            for(var i=1;i<=2;i++)db.AttendanceDevices.Add(new(){Id=i,Name="RAM "+i,BranchId=1,IsupDeviceId="RAM"+i,IsupOnline=i==1,IsupLastSeenAt=DateTimeOffset.UtcNow});
            db.EmployeeBiometricTemplates.AddRange(new EmployeeBiometricTemplate{EmployeeId=42,FingerSlot=1,Revision=1,CompatibilityKey="RAM/1",EncryptedTemplate=[1,2]},new EmployeeBiometricTemplate{EmployeeId=42,FingerSlot=0,Revision=1,DataFormat="FaceModel",CompatibilityKey="RAM/1",EncryptedTemplate=[1,2]});
            db.BiometricDeviceCapabilities.Add(new(){DeviceId=1,Model="RAM",EnrollmentSupported=true,CompatibilityKey="RAM/1",FingerMin=1,FingerMax=10});
            db.EmployeeAttendanceCards.Add(new(){EmployeeId=42,Number="000123",Revision=1});
            await db.SaveChangesAsync();
        }
        var form=new BiometricBulkForm{DeviceId=1,ClientRequestId=Guid.NewGuid()};
        await using(var db=Context())
        {
            var skipped=new BiometricBulkPlan{Jobs=[new(){EmployeeId=42,Kind="Sync",Slot=1,Revision=1,State="SkippedIncompatible"},new(){EmployeeId=42,Kind="Sync",Slot=0,Revision=1,State="SkippedIncompatible"}]};
            var cap=await db.BiometricDeviceCapabilities.SingleAsync();cap.Model="OTHER";cap.CompatibilityKey="OTHER/1";await db.SaveChangesAsync();
            check(await BiometricBulkCoordinator.ReconsiderFingerprints(db,1,skipped,false,default)==1&&skipped.Jobs.All(x=>x.State=="SkippedIncompatible"),
                "Completed batch status offers retry for cross-model fingerprints without rewriting historical rows");
            await BiometricBulkCoordinator.ReconsiderFingerprints(db,1,skipped,true,default);
            check(skipped.Jobs[0].State=="Planned"&&skipped.Jobs[1].State=="SkippedIncompatible",
                "Running or retried batches reconsider skipped fingerprints while retaining face-model restrictions");
            cap.Model="RAM";cap.CompatibilityKey="RAM/1";await db.SaveChangesAsync();
        }
        async Task<Guid[]> Start(BiometricBulkForm value)
        {await using var db=Context();var result=JsonSerializer.SerializeToElement(await Service(db).StartBulk("bulk-user",value,default));return result.GetProperty("ids").EnumerateArray().Select(x=>x.GetGuid()).ToArray();}
        async Task Reject(Func<Task> action,string name)
        {var rejected=false;try{await action();}catch(Exception e)when(e is RequestRuleException or UnauthorizedAccessException){rejected=true;}check(rejected,name);}
        var simultaneous=await Task.WhenAll(Start(form),Start(form));var id=simultaneous[0].Single();
        check(simultaneous[1].Single()==id,"Concurrent bulk starts and request replay share one parent");
        BiometricBulkPlan plan;
        await using(var db=Context())
        {
            var parent=await db.BiometricOperations.SingleAsync();plan=JsonSerializer.Deserialize<BiometricBulkPlan>(parent.ResultJson!)!;
            check(!parent.AutoDispatch&&parent.State=="BatchRunning"&&plan.Jobs.Count(x=>x.Kind=="SyncUser")==2,"Bulk parent queues only active employees and never goes to native Worker");
            check(plan.Jobs.Single(x=>x.Kind=="Sync"&&x.Slot==0).State=="SkippedIncompatible"&&plan.Jobs.Any(x=>x.Kind=="CardSync"),"Bulk snapshots revisions and excludes unsupported face writes");
            await Reject(()=>Service(db).StartBulk("bulk-user",new(){DeviceId=1,ClientRequestId=form.ClientRequestId,Cards=false},default),"Replay cannot change bulk options");
            await Reject(()=>Service(db).StartBulk("bulk-user",new(){DeviceId=1,ClientRequestId=Guid.NewGuid(),Face=false},default),"An active batch with different options is explicitly rejected");
            await Reject(()=>Service(db).BulkStatus("other-user",id,default),"Other actors cannot read a batch");
            await Reject(()=>Service(db).RetryBulk("bulk-user",id,Guid.NewGuid(),default),"A running batch cannot be retried");
        }
        async Task Advance(Guid batch)
        {await using var db=Context();await new BiometricBulkCoordinator(db,Access(db),notifier).Advance(batch,default);}
        notifier.OnNotify=async()=>{await using var db=Context();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(2));await using var gate=await BiometricDeviceCommandLock.Acquire(db,1,timeout.Token);};
        await Advance(id);
        check(notifier.Calls==2,"IPC happens after checkpoint commit and device lock release");
        notifier.OnNotify=null;
        await using(var db=Context())
        {
            var children=await db.BiometricOperations.Where(x=>x.Kind=="SyncUser").ToArrayAsync();
            foreach(var child in children){child.State=child.EmployeeId==42?"Completed":"Failed";child.Message="RAM result";}
            // Emulate a committed child whose parent checkpoint was lost before restart.
            var sample=plan.Jobs.Single(x=>x.Kind=="Sync"&&x.Slot==1);
            db.BiometricOperations.Add(new(){ActorUserId="bulk-user",EmployeeId=42,DeviceId=1,Kind="Sync",FingerSlot=1,ClientRequestId=sample.RequestId,ExpectedRevision=1,State="OverwriteConfirmationRequired"});
            await db.SaveChangesAsync();
        }
        await Advance(id);await Advance(id);
        await using(var db=Context())
        {
            check(await db.BiometricOperations.CountAsync(x=>x.Kind=="Sync")==1,"Resume recovers a committed child by request ID without duplicate template commands");
            foreach(var child in await db.BiometricOperations.Where(x=>x.Kind=="CardSync").ToArrayAsync())child.State="Completed";
            await db.SaveChangesAsync();
        }
        await Advance(id);
        var retryId=Guid.NewGuid();Guid retry;
        await using(var db=Context())
        {
            check((await db.BiometricOperations.FindAsync(id))!.State=="Partial","Bulk finishes with explicit partial results when identity or sample needs review");
            var historical=JsonSerializer.Deserialize<BiometricBulkPlan>((await db.BiometricOperations.FindAsync(id))!.ResultJson!)!;
            historical.Jobs.First(x=>x.State=="Failed").State="Completed";
            var adoptionRequest=Guid.NewGuid();var before=await db.BiometricOperations.CountAsync(x=>x.Kind!="BulkSync");
            var adopted=await Service(db).AdoptBulkHistory("bulk-user",1,adoptionRequest,historical,default);
            check((await db.BiometricOperations.FindAsync(adopted))!.State=="Partial"&&before==await db.BiometricOperations.CountAsync(x=>x.Kind!="BulkSync"),"Historical adoption uses persisted outcomes and never redispatches old children");
            check(await Service(db).AdoptBulkHistory("bulk-user",1,adoptionRequest,historical,default)==adopted,"Historical adoption is idempotent");
            historical.Jobs[0].OperationId=Guid.NewGuid();
            await Reject(()=>Service(db).AdoptBulkHistory("bulk-user",1,Guid.NewGuid(),historical,default),"Historical adoption rejects mismatched operation IDs");
            var result=JsonSerializer.SerializeToElement(await Service(db).RetryBulk("bulk-user",id,retryId,default));retry=result.GetProperty("ids")[0].GetGuid();
            var parent=await db.BiometricOperations.FindAsync(retry);var retried=JsonSerializer.Deserialize<BiometricBulkPlan>(parent!.ResultJson!)!;
            check(retried.Jobs.Where(x=>x.State=="Completed").All(x=>x.OperationId!=null)&&retried.Jobs.Count(x=>x.State=="Planned")==2,"Retry retains successful children and resets only problem rows");
            var replay=JsonSerializer.SerializeToElement(await Service(db).RetryBulk("bulk-user",id,retryId,default));
            check(replay.GetProperty("ids")[0].GetGuid()==retry,"Lost retry response returns the same retry batch");
        }
        await Advance(retry);
        await using(var db=Context())
        {
            check(await db.BiometricOperations.CountAsync(x=>x.Kind=="SyncUser"&&x.EmployeeId==42)==1,"Retry does not resend a successful employee profile");
            check(!await db.BiometricOperations.AnyAsync(x=>x.ConfirmOverwrite),"Bulk and retry never grant overwrite consent");
            foreach(var child in await db.BiometricOperations.Where(x=>x.Kind!="BulkSync"&&x.State=="Queued").ToArrayAsync())child.State="Completed";
            await db.SaveChangesAsync();
        }
        await Advance(retry);
        await using(var db=Context())
        {
            foreach(var child in await db.BiometricOperations.Where(x=>x.Kind!="BulkSync"&&x.State=="Queued").ToArrayAsync())child.State="Completed";
            await db.SaveChangesAsync();
        }
        await Advance(retry);
        // Revision changes are rejected before child creation, without substituting new data.
        var revisionBatch=(await Start(new(){DeviceId=1,ClientRequestId=Guid.NewGuid(),Face=false,Cards=false})).Single();
        await Advance(revisionBatch);
        await using(var db=Context())
        {
            foreach(var child in await db.BiometricOperations.Where(x=>x.Kind=="SyncUser"&&x.State=="Queued").ToArrayAsync())child.State="Completed";
            (await db.EmployeeBiometricTemplates.SingleAsync(x=>x.FingerSlot==1)).Revision++;
            await db.SaveChangesAsync();
        }
        await Advance(revisionBatch);
        await using(var db=Context())
        {
            var changed=JsonSerializer.Deserialize<BiometricBulkPlan>((await db.BiometricOperations.FindAsync(revisionBatch))!.ResultJson!)!;
            check(changed.Jobs.Single(x=>x.Kind=="Sync").State=="SubmitFailed","A central revision change blocks the original bulk sample instead of sending a different revision");
        }
        var offline=(await Start(new(){DeviceId=2,ClientRequestId=Guid.NewGuid(),Fingerprints=false,Face=false,Cards=false})).Single();
        await Advance(offline);
        await using(var db=Context())
        {
            foreach(var child in await db.BiometricOperations.Where(x=>x.DeviceId==2&&x.Kind=="SyncUser").ToArrayAsync())child.State="WaitingForDevice";
            await db.SaveChangesAsync();
        }
        await Advance(offline);
        await using(var db=Context())check((await db.BiometricOperations.FindAsync(offline))!.State=="BatchRunning","Offline devices keep durable pending children");
        store.State=store.State! with{Scope=new(DataScopeV2.OwnBranch,42,1,2,new HashSet<int>())};
        await Advance(offline);
        await using(var db=Context())
        {
            check((await db.BiometricOperations.FindAsync(offline))!.State=="Failed","Background dispatch rechecks actor scope after revocation");
            await Reject(()=>Service(db).StartBulk("bulk-user",new(){ClientRequestId=Guid.NewGuid()},default),"Branch-only permission cannot bulk sync the company");
        }
    }
    private sealed class Store:IAuthorizationStoreV2
    {public AuthorizationStateV2? State;public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default)=>Task.FromResult(id==State?.Account.UserId?State:null);}
    private sealed class Notifier:IBiometricWorkerClient
    {public int Calls;public Func<Task>? OnNotify;public async Task<bool> Notify(Guid id,string actor,CancellationToken ct){Calls++;if(OnNotify!=null)await OnNotify();return true;}}
}
