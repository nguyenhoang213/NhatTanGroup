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

internal static class BiometricDistributionChecks
{
    private sealed class Store:IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string actor,CancellationToken ct=default)
        {
            var p=PermissionCatalogV2.All.ToDictionary(x=>x.Code,x=>new PermissionStateV2(x.Code,x.Category,true,false,x.Dependencies));
            return Task.FromResult<AuthorizationStateV2?>(new(new(actor,true,null,1,true,false,42,true,1,null),new(DataScopeV2.All,42,1,null,new HashSet<int>()),p,p.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
    private sealed class Notifier:IBiometricWorkerClient{public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>Task.FromResult(true);}
    private sealed class Device:IBiometricDeviceTransport
    {
        public Dictionary<(string,string),string> Users=new();
        public Dictionary<(string,string,int),byte[]> Samples=new();
        public List<string> Writes=[];
        public bool RejectDuplicates,FailSecondTarget;
        public string? DuplicateOwner;
        public long Generation(string id)=>1;
        public BiometricDeviceCapability Probe(string id,long gen)=>new(){Online=true,Model=id,Firmware="1",CompatibilityKey=id+"/1",CaptureSupported=true,EnrollmentSupported=true,DeleteSupported=true,OverwriteSupported=true,FingerMin=1,FingerMax=10};
        public bool UserExists(string id,long gen,string code)=>Users.ContainsKey((id,code));
        public DeviceUser? ReadUser(string id,long gen,string code)=>Users.TryGetValue((id,code),out var name)?new(code,name):null;
        public IReadOnlyList<DeviceUser> ListUsers(string id,long gen)=>Users.Where(x=>x.Key.Item1==id).Select(x=>new DeviceUser(x.Key.Item2,x.Value)).ToArray();
        public void EnsureUser(string id,long gen,string code,string name)=>Users.TryAdd((id,code),name);
        public (bool Exists,bool Matches) Inspect(string id,long gen,string code,int slot,byte[]? expected)=>Samples.TryGetValue((id,code,slot),out var data)?(true,expected!=null&&data.SequenceEqual(expected)):(false,false);
        public CapturedBiometricTemplate? Read(string id,long gen,string code,int slot)=>Samples.TryGetValue((id,code,slot),out var data)?new(data.ToArray(),90,"Fingerprint"):null;
        public void Write(string id,long gen,string code,int slot,byte[] data,BiometricDeviceCapability cap)
        {
            if(RejectDuplicates)
            {
                var existing=Samples.FirstOrDefault(x=>x.Key.Item1==id&&x.Key.Item2!=code&&x.Value.SequenceEqual(data));
                if(existing.Value!=null)throw new DeviceFingerprintDuplicateException(DuplicateOwner??existing.Key.Item2);
            }
            if(FailSecondTarget&&code=="206"&&slot==2)throw new RequestRuleException("Synthetic target failure");
            Samples[(id,code,slot)]=data.ToArray();Writes.Add(id);
        }
        public void Delete(string id,long gen,string code,int slot,BiometricDeviceCapability cap)=>Samples.Remove((id,code,slot));
        public CapturedBiometricTemplate Capture(string id,long gen,int slot,int timeout,Action<int>? progress=null)=>throw new Exception("Unexpected capture");
        public string ReadEmptyUserProfile(string id,long gen,string code,string expectedName)
        {
            if(Users[(id,code)]!=expectedName)throw new RequestRuleException("Profile owner differs");
            return JsonSerializer.Serialize(new{name=expectedName,userType="normal"});
        }
        public void CreateEmptyUserCopy(string id,long gen,string target,string profile)
        {
            using var doc=JsonDocument.Parse(profile);var name=doc.RootElement.GetProperty("name").GetString()!;
            if(Users.TryGetValue((id,target),out var existing)&&existing!=name)throw new RequestRuleException("Target belongs to someone else");
            Users[(id,target)]=name;
        }
        public IReadOnlyList<DeviceAttendanceCard> ReadCards(string id,long gen,string code)=>[];
        public void DeleteTestUser(string id,long gen,string serial,string code)
        {
            if(id!="MCCTEST"||serial!=BiometricTestUserReset.Serial)throw new Exception("Wrong test identity");
            Users.Remove((id,code));foreach(var key in Samples.Keys.Where(x=>x.Item1==id&&x.Item2==code).ToArray())Samples.Remove(key);
        }
        public void DeleteEmptyUserCopy(string id,long gen,string source,string profile)
        {using var doc=JsonDocument.Parse(profile);ReadEmptyUserProfile(id,gen,source,doc.RootElement.GetProperty("name").GetString()!);Users.Remove((id,source));foreach(var key in Samples.Keys.Where(x=>x.Item1==id&&x.Item2==source).ToArray())Samples.Remove(key);}
    }
    public static async Task Run(Action<bool,string> check)
    {
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("distribution-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        var person=new Employee{EmployeeID=42,EmployeeCode="SYNTHETIC42",LastName="Synthetic",FirstName="Fixture",BranchID=1,isActive=true};
        db.AddRange(person,new AttendanceDevice{Id=1,IsupDeviceId="T1",Name="Source",BranchId=1},new AttendanceDevice{Id=2,IsupDeviceId="T2",Name="Destination",BranchId=1});
        db.AttendanceEmployeeMappings.Add(new(){EmployeeId=42,DeviceEmployeeCode="6",IsActive=true,EffectiveFrom=DateTimeOffset.UtcNow.AddDays(-1)});
        db.AttendanceDeviceEmployeeMappings.Add(new(){EmployeeId=42,DeviceId=1,NumericId=6,DeviceEmployeeCode="6",IdentityName=BiometricIdentity.Name(person),State="UserVerified"});
        await db.SaveChangesAsync();
        var access=new BiometricAccess(db,new AuthorizationEngineV2(new Store()));var transport=new Device();
        transport.Users[("T1","6")]=BiometricIdentity.Name(person);transport.Samples[("T1","6",1)]=[1,2,3,4];transport.Samples[("T1","6",2)]=[5,6,7,8];
        var processor=new BiometricCommandProcessor(db,access,new BiometricTemplateProtector(new EphemeralDataProtectionProvider()),transport,new BiometricAutoSync(db,access));
        var web=new EmployeeBiometricService(db,access,new Notifier());
        var form=new BiometricPullForm{EmployeeId=42,DeviceId=1,ClientRequestId=Guid.NewGuid(),Fingerprints=true,Slots=[1,2],Face=false};
        var pull=await web.Pull("actor",form,default);await processor.Run(pull.Id,"actor",Guid.NewGuid(),default);
        var children=await db.BiometricOperations.Where(x=>x.Kind=="Sync").ToArrayAsync();
        check(children.Length==2&&children.All(x=>x.DeviceId==2&&x.AutoDispatch&&!x.ConfirmOverwrite)&&children.Select(x=>x.ParentOperationId).Distinct().Count()==2,
            "A multi-slot pull atomically queues independent revision-bound children for other devices only");
        check(transport.Writes.Count==0,"Importing and enqueueing never mutates the source terminal");
        foreach(var child in children)await processor.Run(child.Id,"actor",Guid.NewGuid(),default);
        check(children.All(x=>x.State=="Completed")&&transport.Writes.Count==2&&transport.Writes.All(x=>x=="T2"),"Automatic children provision the destination and verify both imported fingerprint slots");
        await web.Pull("actor",form,default);
        check(await db.BiometricOperations.CountAsync(x=>x.Kind=="Sync")==2,"Replay of a pull does not duplicate automatic distribution jobs");
        transport.Samples[("T1","6",1)]=[9,9,9,9];
        var changed=await web.Pull("actor",new(){EmployeeId=42,DeviceId=1,ClientRequestId=Guid.NewGuid(),Fingerprints=true,Slots=[1],Face=false,ConfirmOverwrite=true},default);
        await processor.Run(changed.Id,"actor",Guid.NewGuid(),default);
        var next=await db.BiometricOperations.Where(x=>x.Kind=="Sync"&&x.ExpectedRevision==2).SingleAsync();
        await processor.Run(next.Id,"actor",Guid.NewGuid(),default);
        check(next.State=="OverwriteConfirmationRequired"&&transport.Samples[("T2","6",1)].SequenceEqual(new byte[]{1,2,3,4}),
            "Consent to replace the central sample never grants consent to replace a different destination sample");

        var nguyet=new Employee{EmployeeID=43,EmployeeCode="SYNTHETIC43",LastName="Synthetic",FirstName="Nguyet",BranchID=1,isActive=true};
        db.AddRange(nguyet,new AttendanceDevice{Id=13,IsupDeviceId="T13",Name="Verified ID source",BranchId=1});
        db.AttendanceDeviceEmployeeMappings.AddRange(new AttendanceDeviceEmployeeMapping{EmployeeId=43,DeviceId=13,DeviceEmployeeCode="206",NumericId=206,IdentityName=BiometricIdentity.Name(nguyet),State="UserVerified"},
            new AttendanceDeviceEmployeeMapping{EmployeeId=43,DeviceId=2,DeviceEmployeeCode="23",NumericId=23,IdentityName=BiometricIdentity.Name(nguyet),State="UserVerified"});
        transport.Users[("T13","206")]=BiometricIdentity.Name(nguyet);transport.Users[("T2","23")]=BiometricIdentity.Name(nguyet);transport.Samples[("T2","23",1)]=[4,4,4,4];
        var move=new BiometricOperation{EmployeeId=43,DeviceId=2,ActorUserId="actor",Kind="ChangeEmptyUserId",State="Queued",DeviceEmployeeCode="23",ClientRequestId=Guid.NewGuid(),
            ResultJson=JsonSerializer.Serialize(new BiometricUserIdChange.Plan{SourceCode="23",TargetCode="206",VerifiedSourceDeviceId=13})};
        db.BiometricOperations.Add(move);await db.SaveChangesAsync();
        await processor.Run(move.Id,"actor",Guid.NewGuid(),default);
        check(move.State=="Failed"&&!move.NativeMutationStarted&&transport.Users.ContainsKey(("T2","23")),"ID change preserves a source profile that still has biometric credentials");
        transport.Samples.Remove(("T2","23",1));transport.Users[("T2","206")]="Another person";move.State="Queued";await db.SaveChangesAsync();
        await processor.Run(move.Id,"actor",Guid.NewGuid(),default);
        check(move.State=="Failed"&&transport.Users[("T2","206")]=="Another person"&&transport.Users.ContainsKey(("T2","23")),"An occupied target ID is never overwritten and its old source is retained");
        transport.Users.Remove(("T2","206"));move.State="Queued";await db.SaveChangesAsync();
        await processor.Run(move.Id,"actor",Guid.NewGuid(),default);
        var moved=await db.AttendanceDeviceEmployeeMappings.SingleAsync(x=>x.EmployeeId==43&&x.DeviceId==2);
        check(move.State=="Completed"&&moved.NumericId==206&&moved.State=="UserVerified"&&!transport.Users.ContainsKey(("T2","23"))&&transport.Users[("T2","206")]==BiometricIdentity.Name(nguyet),
            "An empty owned profile is copied, verified, removed from the old ID and linked to the chosen production ID");
        check(move.PendingEncryptedTemplate==null,"Completed ID transfer clears the temporary encrypted sample bundle");
        transport.Users[("T2","23")]=BiometricIdentity.Name(nguyet);transport.Samples[("T2","23",1)]=[7,7,7,7];transport.Samples[("T2","23",2)]=[8,8,8,8];
        transport.Users.Remove(("T2","206"));moved.NumericId=23;moved.DeviceEmployeeCode="23";
        var fullMove=new BiometricOperation{EmployeeId=43,DeviceId=2,ActorUserId="actor",Kind="ChangeUserId",State="Queued",DeviceEmployeeCode="23",ClientRequestId=Guid.NewGuid(),
            ResultJson=JsonSerializer.Serialize(new BiometricUserIdChange.Plan{SourceCode="23",TargetCode="206",VerifiedSourceDeviceId=13})};
        db.BiometricOperations.Add(fullMove);transport.RejectDuplicates=true;transport.DuplicateOwner="999";await db.SaveChangesAsync();await processor.Run(fullMove.Id,"actor",Guid.NewGuid(),default);
        check(fullMove.State=="Failed"&&transport.Samples.ContainsKey(("T2","23",1))&&!transport.Samples.ContainsKey(("T2","206",1)),"A duplicate reported for a different owner never removes the original template");
        transport.DuplicateOwner=null;transport.FailSecondTarget=true;fullMove.State="Queued";await db.SaveChangesAsync();await processor.Run(fullMove.Id,"actor",Guid.NewGuid(),default);
        check(fullMove.State=="Failed"&&fullMove.PendingEncryptedTemplate!=null&&transport.Users.ContainsKey(("T2","23"))&&transport.Samples[("T2","23",2)].SequenceEqual(new byte[]{8,8,8,8}),"A failed transfer restores the old slot, retains its profile and keeps the encrypted recovery bundle");
        transport.FailSecondTarget=false;fullMove.State="Queued";await db.SaveChangesAsync();await processor.Run(fullMove.Id,"actor",Guid.NewGuid(),default);
        check(fullMove.State=="Completed"&&!transport.Users.ContainsKey(("T2","23"))&&transport.Samples[("T2","206",1)].SequenceEqual(new byte[]{7,7,7,7})&&transport.Samples[("T2","206",2)].SequenceEqual(new byte[]{8,8,8,8}),
            "Changing an owned ID copies and verifies every fingerprint before removing the old user");
        check(fullMove.PendingEncryptedTemplate==null&&moved.NumericId==206,"Successful biometric ID migration retains only the new verified binding");
        check(BiometricTestUserReset.ReadPlan(move.ResultJson)!.History.Single().NumericId==23&&transport.Users[("T13","206")]==BiometricIdentity.Name(nguyet),
            "ID change retains the old identity interval and never changes the chosen source device");
        moved.NumericId=23;moved.DeviceEmployeeCode="23";
        fullMove.State="Queued";fullMove.ResultJson=JsonSerializer.Serialize(new BiometricUserIdChange.Plan{SourceCode="23",TargetCode="206",VerifiedSourceDeviceId=13,DiscardOldTestProfile=true});
        await db.SaveChangesAsync();await processor.Run(fullMove.Id,"actor",Guid.NewGuid(),default);
        check(fullMove.State=="Failed"&&transport.Users.ContainsKey(("T2","206")),"Explicit discard is rejected on every production terminal");
        var testDevice=await db.AttendanceDevices.SingleAsync(x=>x.Id==2);testDevice.IsupDeviceId="MCCTEST";testDevice.SerialNumber=BiometricTestUserReset.Serial;
        transport.Users[("MCCTEST","23")]=BiometricIdentity.Name(nguyet);transport.Samples[("MCCTEST","23",1)]=[7,7,7,7];
        var released=JsonSerializer.Deserialize<BiometricUserIdChange.Plan>(fullMove.ResultJson!)!;
        BiometricUserIdChange.ReleaseTestBinding(released,moved,DateTimeOffset.UtcNow);fullMove.ResultJson=JsonSerializer.Serialize(released);
        check(moved.NumericId==206&&moved.State=="Reserved"&&transport.Users.ContainsKey(("MCCTEST","23"))&&released.History.Single().NumericId==23,
            "Explicit offline release removes the server's old test ID immediately and archives it while native deletion is still pending");
        fullMove.State="Queued";await db.SaveChangesAsync();await processor.Run(fullMove.Id,"actor",Guid.NewGuid(),default);
        check(fullMove.State=="Completed"&&!transport.Users.ContainsKey(("MCCTEST","23"))&&!transport.Users.ContainsKey(("MCCTEST","206"))&&moved.NumericId==206&&moved.State=="Reserved",
            "Explicit test discard deletes only the owned old ID, keeps the common reservation and never claims the new profile is verified");
        check(await db.EmployeeBiometricTemplates.CountAsync()==2&&transport.Users[("T13","206")]==BiometricIdentity.Name(nguyet),"Discarding the old test ID preserves central samples and the chosen production source");
    }
}
