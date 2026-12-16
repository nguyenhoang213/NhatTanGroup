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

public static class BiometricTestResetChecks
{
    private sealed class Store(AuthorizationStateV2 state):IAuthorizationStoreV2
    {public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default)=>Task.FromResult<AuthorizationStateV2?>(state);}
    private sealed class Device:IBiometricDeviceTransport
    {
        public HashSet<string> Users=["14","61"];
        public int Deletes,Writes;
        private readonly Dictionary<string,string> names=new();
        public bool WrongSerial;
        public long Generation(string id)=>1;
        public BiometricDeviceCapability Probe(string id,long generation)=>new(){Online=true,Model="SYNTHETIC",Firmware="1",CompatibilityKey="SYNTHETIC/1"};
        public bool UserExists(string id,long gen,string code)=>Users.Contains(code);
        public DeviceUser? ReadUser(string id,long gen,string code)=>Users.Contains(code)?new(code,names.GetValueOrDefault(code)??"Synthetic"):null;
        public IReadOnlyList<DeviceUser> ListUsers(string id,long gen)=>Users.Select(x=>new DeviceUser(x,"Synthetic")).ToArray();
        public void DeleteTestUser(string id,long gen,string serial,string code)
        {if(id!="MCCTEST"||serial!=BiometricTestUserReset.Serial||WrongSerial)throw new RequestRuleException("Wrong live device");Users.Remove(code);Deletes++;}
        public void EnsureUser(string id,long gen,string code,string name){Writes++;Users.Add(code);names[code]=name;}
        public CapturedBiometricTemplate Capture(string id,long gen,int slot,int timeout,Action<int>? progress=null)=>throw new Exception("Unexpected capture");
        public (bool Exists,bool Matches) Inspect(string id,long gen,string code,int slot,byte[]? expected)=>throw new Exception("Unexpected template inspection");
        public void Write(string id,long gen,string code,int slot,byte[] data,BiometricDeviceCapability cap)=>throw new Exception("Unexpected template write");
        public void Delete(string id,long gen,string code,int slot,BiometricDeviceCapability cap)=>throw new Exception("Unexpected central-template deletion");
    }
    public static async Task Run(Action<bool,string> check)
    {
        var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        var state=new AuthorizationStateV2(new("actor",true,null,1,true,false,42,true,1,2),new(DataScopeV2.All,42,1,2,new HashSet<int>()),
            permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1);
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("test-reset-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        db.Employees.Add(new(){EmployeeID=42,EmployeeCode="SYNTHETIC",FirstName="Fixture",LastName="Synthetic",isActive=true});
        db.AttendanceDevices.AddRange(new AttendanceDevice{Id=9,Name="Production",IsupDeviceId="PRODUCTION"},new AttendanceDevice{Id=22,Name="Test",IsupDeviceId="MCCTEST",SerialNumber=BiometricTestUserReset.Serial});
        db.AttendanceDeviceEmployeeMappings.AddRange(new AttendanceDeviceEmployeeMapping{EmployeeId=42,DeviceId=9,DeviceEmployeeCode="61",NumericId=61,State="UserVerified"},
            new AttendanceDeviceEmployeeMapping{EmployeeId=42,DeviceId=22,DeviceEmployeeCode="14",NumericId=14,State="UserVerified"});
        db.EmployeeBiometricTemplates.Add(new(){Id=1,EmployeeId=42,FingerSlot=1,Revision=1,SourceDeviceId=22,EncryptedTemplate=[8,7,6,5]});
        db.BiometricDeviceSyncs.Add(new(){TemplateId=1,DeviceId=22,Revision=1,State="Synced",EncryptedVerifiedTemplate=[4,3,2,1]});
        var pending=new BiometricOperation{EmployeeId=42,DeviceId=22,ActorUserId="actor",Kind="Sync",State="WaitingForDevice",AutoDispatch=true,ClientRequestId=Guid.NewGuid()};
        db.BiometricOperations.Add(pending);await db.SaveChangesAsync();
        var access=new BiometricAccess(db,new AuthorizationEngineV2(new Store(state)));
        var resets=new BiometricTestUserReset(db,access);var request=Guid.NewGuid();
        var op=await resets.Queue("actor",request,default);
        check(pending.State=="Cancelled"&&!pending.AutoDispatch&&op.AutoDispatch,"A test reset cancels pending repopulation and waits durably for that device");
        check((await resets.Queue("actor",request,default)).Id==op.Id,"Repeating the test reset request does not create another command");
        var device=new Device();
        var processor=new BiometricCommandProcessor(db,access,new BiometricTemplateProtector(new EphemeralDataProtectionProvider()),device,new BiometricAutoSync(db,access));
        device.WrongSerial=true;
        await processor.Run(op.Id,"actor",Guid.NewGuid(),default);
        check(device.Deletes==0&&op.State=="Failed","A mismatched live device identity prevents every user deletion");
        device.WrongSerial=false;
        await resets.Queue("actor",request,default);
        await processor.Run(op.Id,"actor",Guid.NewGuid(),default);
        check(op.State=="Completed"&&device.Users.Count==0&&device.Deletes==2,"The reset verifies an empty native user inventory before completing");
        check((await db.EmployeeBiometricTemplates.SingleAsync()).EncryptedTemplate.SequenceEqual(new byte[]{8,7,6,5})&&await db.Employees.CountAsync()==1,
            "Clearing test users preserves employees and central encrypted biometric templates");
        check((await db.AttendanceDeviceEmployeeMappings.SingleAsync(x=>x.DeviceId==9)).State=="UserVerified"&&
            (await db.AttendanceDeviceEmployeeMappings.SingleAsync(x=>x.DeviceId==22)).State=="Cleared", "Only test mappings are marked cleared; historical links remain stored");
        check((await db.BiometricDeviceSyncs.SingleAsync()).State=="DeviceCleared","Only the test device copy is marked cleared");
        var later=new BiometricOperation{EmployeeId=42,DeviceId=22,ActorUserId="actor",Kind="SyncUser",State="Queued",ClientRequestId=Guid.NewGuid()};
        db.BiometricOperations.Add(later);await db.SaveChangesAsync();
        await processor.Run(later.Id,"actor",Guid.NewGuid(),default);
        check(device.Writes==0&&device.Users.Count==0,"A delayed sync cannot restore users immediately after the reset");
        var fakeProductionReset=new BiometricOperation{EmployeeId=42,DeviceId=9,ActorUserId="actor",Kind="ClearTestUsers",ConfirmOverwrite=true,State="Queued",ClientRequestId=Guid.NewGuid(),ResultJson=op.ResultJson};
        db.BiometricOperations.Add(fakeProductionReset);await db.SaveChangesAsync();
        await processor.Run(fakeProductionReset.Id,"actor",Guid.NewGuid(),default);
        check(fakeProductionReset.State=="Failed"&&device.Deletes==2,"A reset command cannot be redirected to a production device");
        var inventory=new BiometricOperation{EmployeeId=42,DeviceId=22,ActorUserId="actor",Kind="ReadUsers",State="Completed",ClientRequestId=Guid.NewGuid(),
            ResultJson=System.Text.Json.JsonSerializer.Serialize(new BiometricInventory{Users=[new DeviceUser("999","Synthetic")]})};
        db.BiometricOperations.Add(inventory);await db.SaveChangesAsync();
        try{await resets.Resume("actor",inventory.Id,default);throw new Exception("Nonempty device resumed");}
        catch(RequestRuleException){check(await BiometricTestUserReset.IsHeld(db,22,default),"Resume refuses a nonempty inventory and retains the write hold");}
        inventory.ResultJson=System.Text.Json.JsonSerializer.Serialize(new BiometricInventory{Users=[]});await db.SaveChangesAsync();
        var resumed=await resets.Resume("actor",inventory.Id,default);
        check(resumed.Prepared==1&&!await BiometricTestUserReset.IsHeld(db,22,default)&&device.Users.Count==0,"Explicit resume releases the hold and prepares production IDs without writing the device");
        var restored=await db.AttendanceDeviceEmployeeMappings.SingleAsync(x=>x.DeviceId==22);
        check(restored.DeviceEmployeeCode=="61"&&restored.State=="Reserved","Resumed test mapping uses the production ID instead of cleared ID 14");
        var archive=BiometricTestUserReset.ReadPlan(op.ResultJson)!;
        var historical=archive.History.Single();
        check(BiometricTestUserReset.HistoricalEmployees(archive,14,historical.From.AddTicks(1)).Single()==42&&
            BiometricTestUserReset.HistoricalEmployees(archive,14,archive.ResumedAt!.Value).Length==0,
            "Late attendance keeps the old identity before clearing and cannot reuse that identity after reopening");
        check((await resets.Resume("actor",inventory.Id,default)).AlreadyOpen&&await db.AttendanceDeviceEmployeeMappings.CountAsync(x=>x.DeviceId==22)==1,
            "Repeated resume neither rewrites mappings nor replays cancelled commands");
        var afterResume=new BiometricOperation{EmployeeId=42,DeviceId=22,ActorUserId="actor",Kind="SyncUser",State="Queued",ClientRequestId=Guid.NewGuid()};
        db.BiometricOperations.Add(afterResume);await db.SaveChangesAsync();
        await processor.Run(afterResume.Id,"actor",Guid.NewGuid(),default);
        check(afterResume.State=="Completed"&&device.Users.SetEquals(["61"])&&device.Writes==1,
            "After explicit resume a new sync creates and verifies the selected common ID");
    }
}
