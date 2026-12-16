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

internal static class DeviceUserReplacementChecks
{
    private sealed class Store(string? denied=null):IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string actor,CancellationToken ct=default)
        {
            var permissions=PermissionCatalogV2.All.ToDictionary(x=>x.Code,x=>new PermissionStateV2(x.Code,x.Category,true,false,x.Dependencies));
            return Task.FromResult<AuthorizationStateV2?>(new(new(actor,true,null,1,true,false,42,true,1,null),new(DataScopeV2.All,42,1,null,new HashSet<int>()),permissions,permissions.Keys.Where(x=>x!=denied).ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
    private sealed class Notifier:IBiometricWorkerClient{public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>Task.FromResult(true);}
    private sealed class Device:IBiometricDeviceTransport
    {
        public string? Name="Old person";
        public int Deletes,Writes;
        public bool FailCreate;
        public Dictionary<int,byte[]> Samples=new(){[0]=[7,7,7],[1]=[8,8,8]};
        public bool HasOldCard=true;
        public long Generation(string id)=>1;
        public BiometricDeviceCapability Probe(string id,long gen)=>new(){Online=true,Model="Synthetic",Firmware="1",EnrollmentSupported=true,DeleteSupported=true,FingerMin=1,FingerMax=10};
        public bool UserExists(string id,long gen,string code)=>Name!=null;
        public DeviceUser? ReadUser(string id,long gen,string code)=>Name==null?null:new(code,Name);
        public void EnsureUser(string id,long gen,string code,string name){if(FailCreate)throw new RequestRuleException("Synthetic creation failure");if(Name!=null&&Name!=name)throw new RequestRuleException("Unexpected owner");Name=name;}
        public void DeleteUserForReplacement(string id,long gen,string code,string expectedName,string expectedSerial)
        {if(Name!=expectedName||expectedSerial!="SYNTHETIC-SERIAL")throw new Exception("Unreviewed replacement");Deletes++;Name=null;Samples.Clear();HasOldCard=false;}
        public (bool Exists,bool Matches) Inspect(string id,long gen,string code,int slot,byte[]? expected)=>Samples.TryGetValue(slot,out var value)?(true,expected!=null&&value.SequenceEqual(expected)):(false,false);
        public void Write(string id,long gen,string code,int slot,byte[] data,BiometricDeviceCapability cap){Writes++;Samples[slot]=data.ToArray();}
        public void Delete(string id,long gen,string code,int slot,BiometricDeviceCapability cap)=>throw new Exception("Whole user deletion required");
        public CapturedBiometricTemplate Capture(string id,long gen,int slot,int timeout,Action<int>? progress=null)=>throw new Exception("No capture");
    }
    public static async Task Run(Action<bool,string> check)
    {
        foreach(var endpoint in new[]{("InspectReplacement","POST"),("ReplacementPreview","GET"),("ReplaceDeviceUser","POST")})
        {
            var entry=NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Find("EmployeeBiometrics",endpoint.Item1,endpoint.Item2);
            check(entry!=null&&NhatTanHRM.Services.AuthorizationV2.Endpoints.EndpointRegistryV2.Template(entry).Operation=="Delete","Replacement endpoint requires the registered deletion policy: "+endpoint.Item1);
        }
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("replacement-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        var person=new Employee{EmployeeID=42,EmployeeCode="SYNTHETIC42",LastName="New",FirstName="Person",isActive=true,BranchID=1};
        db.AddRange(person,new AttendanceDevice{Id=1,Name="Synthetic device",IsupDeviceId="SYNTHETIC",SerialNumber="SYNTHETIC-SERIAL",BranchId=1});
        db.AttendanceEmployeeMappings.Add(new(){EmployeeId=42,DeviceEmployeeCode="22",IsActive=true});
        db.AttendanceDeviceEmployeeMappings.Add(new(){EmployeeId=42,DeviceId=1,DeviceEmployeeCode="22",NumericId=22,State="Conflict",IdentityName=BiometricIdentity.Name(person)});
        var centralCard=new EmployeeAttendanceCard{EmployeeId=42,Number="SYNTHETIC-CARD"};db.EmployeeAttendanceCards.Add(centralCard);
        db.AttendanceCardDeviceSyncs.Add(new(){Card=centralCard,DeviceId=1,State="Synced",VerifiedAt=DateTimeOffset.UtcNow});
        var protector=new BiometricTemplateProtector(new EphemeralDataProtectionProvider());
        var template=new EmployeeBiometricTemplate{EmployeeId=42,FingerSlot=1,DataFormat="Fingerprint",EncryptedTemplate=protector.Protect(42,1,[1,2,3]),SourceDeviceId=1};db.Add(template);await db.SaveChangesAsync();
        var access=new BiometricAccess(db,new AuthorizationEngineV2(new Store()));var transport=new Device();var web=new EmployeeBiometricService(db,access,new Notifier());
        var processor=new BiometricCommandProcessor(db,access,protector,transport,new BiometricAutoSync(db,access));
        async Task<Guid> Preview(){var op=await web.InspectReplacement("actor",new(){EmployeeId=42,DeviceId=1,ClientRequestId=Guid.NewGuid()},default);await processor.Run(op.Id,"actor",Guid.NewGuid(),default);return op.Id;}
        var preview=await Preview();
        check(transport.Deletes==0&&transport.Writes==0&&JsonSerializer.Serialize(await web.ReplacementPreview("actor",42,preview,default)).Contains("Old person"),"Replacement preview reads actual old/new names without deleting or exposing biometric bytes");
        var form=new ReplaceDeviceUserForm{EmployeeId=42,DeviceId=1,PreviewId=preview,ClientRequestId=Guid.NewGuid()};
        try{await web.ReplaceDeviceUser("actor",form,default);throw new Exception("Missing consent accepted");}catch(RequestRuleException){check(transport.Deletes==0,"Replacing another employee requires explicit whole-profile deletion consent");}
        form.ConfirmReplacement=true;
        var denied=new EmployeeBiometricService(db,new BiometricAccess(db,new AuthorizationEngineV2(new Store("Biometrics.Delete"))),new Notifier());
        try{await denied.ReplaceDeviceUser("actor",form,default);throw new Exception("Deletion permission bypassed");}catch(UnauthorizedAccessException){check(transport.Deletes==0,"Sync permission alone cannot authorize deleting another employee's credentials");}
        template.Revision++;await db.SaveChangesAsync();
        try{await web.ReplaceDeviceUser("actor",form,default);throw new Exception("Changed templates accepted");}catch(RequestRuleException){check(transport.Deletes==0,"A changed server template invalidates the replacement preview before deletion");}
        template.Revision--;await db.SaveChangesAsync();
        var blocked=await web.ReplaceDeviceUser("actor",form,default);transport.Name="Different owner";await processor.Run(blocked.Id,"actor",Guid.NewGuid(),default);
        check((await web.Status("actor",42,blocked.Id,default)).State=="Failed"&&transport.Deletes==0,"A device owner changed after consent is never deleted");
        transport.Name="Old person";preview=await Preview();form=new(){EmployeeId=42,DeviceId=1,PreviewId=preview,ClientRequestId=Guid.NewGuid(),ConfirmReplacement=true};
        var replacement=await web.ReplaceDeviceUser("actor",form,default);await processor.Run(replacement.Id,"actor",Guid.NewGuid(),default);
        check((await web.Status("actor",42,replacement.Id,default)).State=="Completed"&&transport.Deletes==1&&transport.Name==BiometricIdentity.Name(person)&&transport.Samples[1].SequenceEqual(new byte[]{1,2,3})&&!transport.Samples.ContainsKey(0)&&!transport.HasOldCard,
            "Confirmed replacement deletes all old fingerprints, faces and cards, creates the new employee and verifies server samples");
        var cardState=await db.AttendanceCardDeviceSyncs.SingleAsync();
        check(cardState.State=="Pending"&&cardState.VerifiedAt==null&&!centralCard.IsDeleted,"Whole-profile replacement preserves central cards and invalidates stale native card confirmations");
        var replay=await web.ReplaceDeviceUser("actor",form,default);await processor.Run(replay.Id,"actor",Guid.NewGuid(),default);
        check(replay.Id==replacement.Id&&transport.Deletes==1&&await db.Employees.CountAsync()==1&&await db.EmployeeBiometricTemplates.CountAsync()==1,"Lost-response replay does not delete twice or change central employees/templates");
        transport.Name="Old person";preview=await Preview();var failed=await web.ReplaceDeviceUser("actor",new(){EmployeeId=42,DeviceId=1,PreviewId=preview,ClientRequestId=Guid.NewGuid(),ConfirmReplacement=true},default);
        transport.FailCreate=true;await processor.Run(failed.Id,"actor",Guid.NewGuid(),default);
        var interrupted=await db.BiometricOperations.SingleAsync(x=>x.Id==failed.Id);
        check(interrupted.State=="Failed"&&JsonSerializer.Deserialize<DeviceUserReplacementPlan>(interrupted.ResultJson!)!.Stage=="OldAbsent","Failure after deletion preserves the committed stage and never falsely reports completion");
        transport.FailCreate=false;interrupted.State="Queued";await db.SaveChangesAsync();var deletes=transport.Deletes;await processor.Run(failed.Id,"actor",Guid.NewGuid(),default);
        check(interrupted.State=="Completed"&&transport.Deletes==deletes,"Explicit recovery resumes creation/sample verification without deleting the new profile again");
    }
}
