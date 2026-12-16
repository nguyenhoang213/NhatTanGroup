using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Tests.Biometric;

internal static class BiometricImportChecks
{
    public static async Task Run(Action<bool,string> check)
    {
        var count=0;void Check(bool value,string name){check(value,name);count++;}
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("pull-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        var person=new Employee {EmployeeID=1,EmployeeCode="NV000001",LastName="Nguyễn Như",FirstName="Hoàng",BranchID=1,isActive=true};
        db.AddRange(person,new AttendanceDevice {Id=1,IsupDeviceId="T1",Name="Synthetic source",BranchId=1,IsActive=true,IsRegistered=true},
            new AttendanceDevice {Id=2,IsupDeviceId="T2",Name="Synthetic other device",BranchId=1,IsActive=true,IsRegistered=true});
        db.AttendanceDeviceEmployeeMappings.Add(new(){DeviceId=1,EmployeeId=1,NumericId=6,DeviceEmployeeCode="6",IdentityName=BiometricIdentity.Name(person),AcceptedLegacyName="Hoang",State="UserVerified"});
        await db.SaveChangesAsync();
        var store=new Store();var access=new BiometricAccess(db,new AuthorizationEngineV2(store));
        var protection=new BiometricTemplateProtector(new EphemeralDataProtectionProvider());var transport=new Device();
        transport.Users["6"]="Hoang";transport.Samples[("6",1)]=new([1,2,3,4],"Fingerprint");transport.Samples[("6",0)]=new([5,6,7,8],"FaceModel");
        var web=new EmployeeBiometricService(db,access,new Notifier());
        var processor=new BiometricCommandProcessor(db,access,protection,transport,new BiometricAutoSync(db,access));
        BiometricPullForm Form()=>new(){EmployeeId=1,DeviceId=1,ClientRequestId=Guid.NewGuid(),Fingerprints=true,Face=true};
        async Task<BiometricOperationView> Execute(BiometricPullForm form)
        {var started=await web.Pull("actor",form,default);await processor.Run(started.Id,"actor",Guid.NewGuid(),default);return await web.Status("actor",form.EmployeeId,started.Id,default);}
        var request=Form();var imported=await Execute(request);
        Check(imported.State=="Completed"&&await db.EmployeeBiometricTemplates.CountAsync(x=>!x.IsDeleted)==2,"Pull imports stored fingerprints and faces for an explicitly mapped employee");
        Check(transport.Mutations==0,"Pull never captures, creates users, writes or deletes anything on a terminal");
        var finger=await db.EmployeeBiometricTemplates.SingleAsync(x=>x.FingerSlot==1);
        Check(finger.EncryptedTemplate.Length>4&&!finger.EncryptedTemplate.SequenceEqual(new byte[]{1,2,3,4})&&finger.SourceDeviceId==1,"Imported source bytes are encrypted and their source device is retained");
        Check(await db.BiometricOperations.CountAsync(x=>x.Kind=="Sync"&&x.DeviceId==2)==2&&!await db.BiometricOperations.AnyAsync(x=>x.Kind=="Sync"&&x.DeviceId==1),"Pull queues each imported slot to other devices without writing back to its source");
        Check(await db.BiometricDeviceSyncs.Where(x=>x.DeviceId==1).AllAsync(x=>x.State=="Synced"&&x.EncryptedVerifiedTemplate!=null)&&
            await db.BiometricDeviceSyncs.Where(x=>x.DeviceId==2).AllAsync(x=>x.State=="Pending"&&x.EncryptedVerifiedTemplate==null),"Verified source stays synchronized while destinations await actual native verification");
        var repeated=await web.Pull("actor",request,default);
        Check(repeated.Id==imported.Id&&finger.Revision==1,"Lost-response replay returns the same pull operation without another template revision");
        var unchanged=await Execute(Form());
        Check(unchanged.State=="Completed"&&finger.Revision==1,"Reading an identical source again does not increment the central revision");
        var snapshot=finger.EncryptedTemplate.ToArray();transport.Samples[("6",1)]=new([9,9,9,9],"Fingerprint");
        var conflict=await Execute(Form());
        Check(conflict.State=="Partial"&&finger.Revision==1&&finger.EncryptedTemplate.SequenceEqual(snapshot),"A different terminal sample cannot overwrite central data without consent");
        var managedCopy=await db.BiometricDeviceSyncs.SingleAsync(x=>x.TemplateId==finger.Id&&x.DeviceId==2);
        managedCopy.DeviceEmployeeCode="6";managedCopy.State="Synced";managedCopy.Revision=1;managedCopy.EncryptedVerifiedTemplate=snapshot.ToArray();await db.SaveChangesAsync();
        var overwrite=Form();overwrite.ConfirmOverwrite=true;var replaced=await Execute(overwrite);
        Check(replaced.State=="Completed"&&finger.Revision==2&&(await db.BiometricDeviceSyncs.SingleAsync(x=>x.TemplateId==finger.Id&&x.DeviceId==2)).State=="Pending", "Explicit central replacement increments revision and queues destinations while retaining older verified copies");
        Check(transport.Mutations==0,"Central overwrite consent still performs no terminal mutation");
        var subset=Form();subset.Slots=[1];subset.Face=false;
        var selected=await web.Pull("actor",subset,default);
        var selectedPlan=JsonSerializer.Deserialize<BiometricPullPlan>((await db.BiometricOperations.FindAsync(selected.Id))!.ResultJson!)!;
        Check(selectedPlan.ExpectedRevisions.Keys.SequenceEqual(new[]{1}),"An explicitly selected pull snapshots only the authorized finger slots");
        var invalid=Form();invalid.Slots=[11];var invalidRejected=false;
        try{await web.Pull("actor",invalid,default);}catch(RequestRuleException){invalidRejected=true;}
        Check(invalidRejected,"Out-of-range selected slots cannot enter an import plan");
        subset.Slots=[2];var slotReplayRejected=false;
        try{await web.Pull("actor",subset,default);}catch(RequestRuleException){slotReplayRejected=true;}
        Check(slotReplayRejected,"A pull request replay cannot change its selected slots");
        transport.Samples.TryRemove(("6",1),out _);await Execute(Form());
        Check(finger.Revision==2&&!finger.IsDeleted,"A missing terminal sample never deletes or empties the central one");
        transport.Samples[("6",1)]=new([4,3,2,1],"Fingerprint");
        var stale=await web.Pull("actor",Form(),default);finger.Revision++;await db.SaveChangesAsync();
        await processor.Run(stale.Id,"actor",Guid.NewGuid(),default);
        Check((await web.Status("actor",1,stale.Id,default)).State=="Partial"&&finger.Revision==3,"A revision changed after enqueue is not overwritten by a stale import");
        finger.DeletionRequested=true;await db.SaveChangesAsync();
        var frozen=false;try{await web.Pull("actor",Form(),default);}catch(RequestRuleException){frozen=true;}
        Check(frozen,"Pending deletion prevents a pull from silently restoring a sample");
        finger.DeletionRequested=false;finger.IsDeleted=true;finger.EncryptedTemplate=[];
        foreach(var sync in await db.BiometricDeviceSyncs.Where(x=>x.TemplateId==finger.Id).ToArrayAsync()) {sync.State="Deleted";sync.EncryptedVerifiedTemplate=null;}
        await db.SaveChangesAsync();await Execute(Form());
        Check(!finger.IsDeleted&&finger.Revision==4&&(await db.BiometricDeviceSyncs.SingleAsync(x=>x.TemplateId==finger.Id&&x.DeviceId==2)).State=="Pending", "Pull restores a central sample with a new revision and queues destination copies for fresh verification");
        var privateResult=false;try{await web.PullResults("another-user",1,imported.Id,default);}catch(UnauthorizedAccessException){privateResult=true;}
        Check(privateResult,"Another actor cannot access a pull operation's results");
        Check(!JsonSerializer.Serialize(await db.BiometricOperations.FindAsync(imported.Id)).Contains("ExpectedRevisions")&&!JsonSerializer.Serialize(imported).Contains("fingerData"),"Public operation serialization omits internal import plans and all source template bytes");

        transport.Users["7"]="Pham Thi Lan";transport.Users["8"]="Le Van Minh";
        transport.Samples[("7",2)]=new([7,7,7,7],"Fingerprint");transport.Samples[("8",3)]=new([8,8,8,8],"Fingerprint");
        var listing=await web.ReadUsers("actor",new(){EmployeeId=1,DeviceId=1,ClientRequestId=Guid.NewGuid()},default);
        await processor.Run(listing.Id,"actor",Guid.NewGuid(),default);
        var preview=await web.InventoryPreview("actor",1,listing.Id,default);
        Check(preview.Single(x=>x.Code=="6").EmployeeId==1&&!preview.Single(x=>x.Code=="6").RequiresConfirmation,"Inventory recognizes the device-specific confirmed short name without requesting another alias confirmation");
        Check(preview.Single(x=>x.Code=="7").CanCreate&&await db.Employees.CountAsync()==1,"Inventory previews unmatched people without creating any employee");
        var bulk=new BiometricImportForm {InventoryId=listing.Id,Fingerprints=true,Face=false,People=[
            new(){Code="7",EmployeeId=-1,FullName="Phạm Thị Lan",ConfirmIdentity=true},new(){Code="8",EmployeeId=-1,FullName="Lê Văn Minh",ConfirmIdentity=true}]};
        await web.ImportUsers("actor",1,bulk,default);
        var queued=await db.BiometricOperations.Where(x=>x.Kind=="Pull"&&x.EmployeeId!=1).ToArrayAsync();
        Check(await db.Employees.CountAsync()==3&&queued.Length==2&&queued.All(x=>x.ParentOperationId==null)&&queued.Select(x=>x.ClientRequestId).Distinct().Count()==2,
            "A reviewed bulk import creates two employees and independent idempotent jobs without colliding with the existing parent/device unique index");
        Check((await db.Employees.Where(x=>x.EmployeeID!=1).OrderBy(x=>x.EmployeeCode).Select(x=>x.EmployeeCode).ToArrayAsync()).SequenceEqual(new[]{"NV000002","NV000003"}),
            "Device imports use the same six-digit sequential NV business codes as manual creation");
        foreach(var op in queued)await processor.Run(op.Id,"actor",Guid.NewGuid(),default);
        Check(await db.EmployeeBiometricTemplates.CountAsync(x=>x.EmployeeId!=1&&!x.IsDeleted)==2&&transport.Mutations==0,"Bulk pull imports each selected person's existing sample without native writes");
        await web.ImportUsers("actor",1,bulk,default);
        Check(await db.Employees.CountAsync()==3&&await db.BiometricOperations.CountAsync(x=>x.Kind=="Pull"&&x.EmployeeId!=1)==2,"Replaying a bulk apply creates neither duplicate employees nor duplicate jobs");
        var renamed=await db.Employees.SingleAsync(x=>x.EmployeeCode=="NV000002");renamed.EmployeeCode="NV000010";await db.SaveChangesAsync();
        await web.ImportUsers("actor",1,bulk,default);
        Check(await db.Employees.CountAsync()==3&&await db.BiometricOperations.CountAsync(x=>x.Kind=="Pull"&&x.EmployeeId!=1)==2,
            "Import replay after a business-code correction resolves the original device binding without another employee or job");
        Check(!await db.Users.AnyAsync(),"Creating employee profiles from a device does not create login accounts or grant roles");
        var oldFirst=person.FirstName;transport.Users["6"]="Someone Else";
        var wrong=await Execute(Form());
        Check(wrong.State=="Failed"&&person.FirstName==oldFirst&&transport.Mutations==0,"An ownership change after inventory stops import without renaming or overwriting an employee");
        transport.Users["6"]="Hoang";transport.Offline=true;
        var offline=await Execute(Form());
        Check(offline.State=="WaitingForDevice"&&finger.Revision==4&&transport.Mutations==0,"An offline race before the first generation is recorded keeps the pull durable without changing central or device data");
        transport.Offline=false;
        finger.IsDeleted=true;finger.EncryptedTemplate=[];finger.Revision++;
        var waiting=await db.BiometricOperations.FindAsync(offline.Id);waiting!.State="Queued";await db.SaveChangesAsync();
        await processor.Run(offline.Id,"actor",Guid.NewGuid(),default);
        Check(finger.IsDeleted&&finger.Revision==5&&(await web.Status("actor",1,offline.Id,default)).State=="Partial",
            "A queued pull cannot resurrect a template deleted after enqueue, even when both visible active revisions are zero");
        store.Scope=DataScopeV2.OwnBranch;
        var denied=false;try{await web.ReadUsers("actor",new(){EmployeeId=1,DeviceId=1,ClientRequestId=Guid.NewGuid()},default);}catch(UnauthorizedAccessException){denied=true;}
        Check(denied,"Reading all terminal users requires company-wide permissions even when a single employee is in scope");
        Console.WriteLine($"PASS {count} device import checks; synthetic native data and EF InMemory only.");
    }
    private sealed record Sample(byte[] Bytes,string Format);
    private sealed class Device:IBiometricDeviceTransport
    {
        public ConcurrentDictionary<string,string> Users {get;}=new();
        public ConcurrentDictionary<(string,int),Sample> Samples {get;}=new();
        public int Mutations;
        public bool Offline;
        public long Generation(string id)=>Offline?throw new RequestRuleException("Synthetic source is offline."):1;
        public BiometricDeviceCapability Probe(string id,long generation)=>new(){Online=true,Model="SYNTHETIC",Firmware="1",CompatibilityKey="SYNTHETIC/1",FingerMin=1,FingerMax=10,
            CaptureSupported=true,EnrollmentSupported=true,DeleteSupported=true,FaceCaptureSupported=true,FaceEnrollmentSupported=true,FaceDeleteSupported=true,FaceModelSupported=true,CheckedAt=DateTimeOffset.UtcNow};
        public DeviceUser? ReadUser(string id,long generation,string code)=>Users.TryGetValue(code,out var name)?new(code,name):null;
        public IReadOnlyList<DeviceUser> ListUsers(string id,long generation)=>Users.Select(x=>new DeviceUser(x.Key,x.Value)).ToArray();
        public bool UserExists(string id,long generation,string code)=>Users.ContainsKey(code);
        public CapturedBiometricTemplate? Read(string id,long generation,string code,int slot)=>Samples.TryGetValue((code,slot),out var sample)?new(sample.Bytes.ToArray(),null,sample.Format):null;
        public (bool Exists,bool Matches) Inspect(string id,long generation,string code,int slot,byte[]? expected)=>Samples.TryGetValue((code,slot),out var sample)?(true,expected!=null&&CryptographicOperations.FixedTimeEquals(expected,sample.Bytes)):(false,false);
        public void EnsureUser(string id,long generation,string code,string name){Mutations++;throw new Exception("Native mutation forbidden in pull");}
        public void Write(string id,long generation,string code,int slot,byte[] bytes,BiometricDeviceCapability cap){Mutations++;throw new Exception("Native mutation forbidden in pull");}
        public void Delete(string id,long generation,string code,int slot,BiometricDeviceCapability cap){Mutations++;throw new Exception("Native mutation forbidden in pull");}
        public CapturedBiometricTemplate Capture(string id,long generation,int slot,int timeout,Action<int>? progress=null){Mutations++;throw new Exception("Capture forbidden in pull");}
    }
    private sealed class Notifier:IBiometricWorkerClient {public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>Task.FromResult(true);}
    private sealed class Store:IAuthorizationStoreV2
    {
        public DataScopeV2 Scope=DataScopeV2.All;
        public Task<AuthorizationStateV2?> LoadAsync(string actor,CancellationToken ct=default)
        {
            var all=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
            return Task.FromResult<AuthorizationStateV2?>(new(new(actor,true,null,1,true,false,1,true,1,null),new(Scope,1,1,null,new HashSet<int>()),all,all.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
}
