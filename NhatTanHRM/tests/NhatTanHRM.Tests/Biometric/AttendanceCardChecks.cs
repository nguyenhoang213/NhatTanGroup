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

internal static class AttendanceCardChecks
{
    public static async Task Run(Action<bool,string> check)
    {
        var count=0;void Check(bool b,string message){check(b,message);count++;}
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("cards-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        var person=new Employee{EmployeeID=1,EmployeeCode="NV000001",LastName="Nguyễn Như",FirstName="Hoàng",BranchID=1,isActive=true};
        db.AddRange(person,new Employee{EmployeeID=2,EmployeeCode="NV000002",LastName="TEST",FirstName="OTHER",BranchID=1,isActive=true},
            new AttendanceDevice{Id=1,IsupDeviceId="T1",Name="RAM terminal",BranchId=1,IsActive=true,IsRegistered=true},new AttendanceDevice{Id=2,IsupDeviceId="T2",Name="RAM target",BranchId=1,IsActive=true,IsRegistered=true});
        foreach(var device in new[]{1,2})db.AttendanceDeviceEmployeeMappings.Add(new(){DeviceId=device,EmployeeId=1,NumericId=6,DeviceEmployeeCode="6",IdentityName=BiometricIdentity.Name(person),AcceptedLegacyName="Hoang",State="UserVerified"});
        await db.SaveChangesAsync();var store=new Store();var access=new BiometricAccess(db,new AuthorizationEngineV2(store));var transport=new Device();
        var web=new EmployeeBiometricService(db,access,new Notifier());var processor=new BiometricCommandProcessor(db,access,new(new EphemeralDataProtectionProvider()),transport,new(db,access));
        async Task<BiometricOperationView> Execute(string kind,long? id=null,int revision=0,int device=1)
        {var started=await web.CardCommand("actor",kind,new(){EmployeeId=1,DeviceId=device,CardId=id,ExpectedRevision=revision,ClientRequestId=Guid.NewGuid()},default);await processor.Run(started.Id,"actor",Guid.NewGuid(),default);return await web.Status("actor",1,started.Id,default);}
        Check(AttendanceCardNumbers.Normalize(" 000abc ")=="000ABC","Card normalization preserves leading zeroes");
        foreach(var invalid in new[]{"",new string('1',33),"12 34","12/34","á123"}){var rejected=false;try{AttendanceCardNumbers.Normalize(invalid);}catch(RequestRuleException){rejected=true;}Check(rejected,"Invalid card input rejected");}
        await web.SaveCard("actor",new(){EmployeeId=1,Number="00001234",ClientRequestId=Guid.NewGuid()},default);
        var card=await db.EmployeeAttendanceCards.SingleAsync();
        Check(card.Number=="00001234"&&transport.Writes==0,"Saving a card does not write to a terminal");
        await web.SaveCard("actor",new(){EmployeeId=1,Number="00001234",ClientRequestId=Guid.NewGuid()},default);
        Check(await db.EmployeeAttendanceCards.CountAsync()==1,"Repeated central registration is idempotent");
        var conflict=false;try{await web.SaveCard("actor",new(){EmployeeId=2,Number="00001234"},default);}catch(RequestRuleException){conflict=true;}
        Check(conflict&&await db.EmployeeAttendanceCards.CountAsync()==1,"Another employee cannot claim an active central card");
        var sync=await Execute("CardSync",card.Id,card.Revision);
        Check(sync.State=="Completed"&&transport.Cards[("T1","00001234")]=="6"&&transport.Writes==1,"Sync creates and reads back the exact owned card");
        await Execute("CardSync",card.Id,card.Revision);
        Check(transport.Writes==1,"Retry of an existing owned card does not rewrite it or its privileges");
        transport.Cards[("T2","00001234")]="99";var blocked=await Execute("CardSync",card.Id,card.Revision,2);
        Check(blocked.State=="Failed"&&transport.Cards[("T2","00001234")]=="99"&&transport.Writes==1,"Conflicting native owner stops synchronization without overwrite");
        Check(!await db.BiometricDeviceSyncs.AnyAsync(),"Card errors do not alter face or fingerprint synchronization");
        transport.Cards[("T1","00005678")]="6";var read=await Execute("CardRead");
        Check(read.State=="Completed"&&await db.EmployeeAttendanceCards.CountAsync()==2&&transport.Writes==1,"Read imports cards without any native mutation");
        var imported=await db.EmployeeAttendanceCards.SingleAsync(x=>x.Number=="00005678");
        Check((await db.AttendanceCardDeviceSyncs.SingleAsync(x=>x.CardId==imported.Id&&x.DeviceId==1)).State=="Synced","Only the verified source is marked synchronized after import");
        Check(!await db.BiometricOperations.AnyAsync(x=>x.Kind=="Sync"),"Import creates no automatic fingerprint or face jobs");
        var automatic=await db.BiometricOperations.Where(x=>x.Kind=="CardSync"&&x.ResultJson!=null&&x.DeviceId==2).ToArrayAsync();
        Check(automatic.Length==2&&automatic.All(x=>x.AutoDispatch&&!x.ConfirmOverwrite),"Card import queues independent automatic jobs for other devices without overwrite consent");
        foreach(var child in automatic)await processor.Run(child.Id,"actor",Guid.NewGuid(),default);
        Check(transport.Writes==2&&transport.Cards[("T2","00005678")]=="6"&&transport.Cards[("T2","00001234")]=="99","Automatic card distribution verifies a new card and preserves a conflicting destination owner");
        await processor.Run(read.Id,"actor",Guid.NewGuid(),default);
        Check(await db.BiometricOperations.CountAsync(x=>x.Kind=="CardSync"&&x.ResultJson!=null)==2,"Replayed card import does not duplicate outbound jobs");
        await web.DeleteCard("actor",new(){EmployeeId=1,CardId=imported.Id,ExpectedRevision=imported.Revision},default);
        var deleting=await db.BiometricOperations.Where(x=>x.CardId==imported.Id&&x.Kind=="CardDelete").ToArrayAsync();
        foreach(var child in deleting)await processor.Run(child.Id,"actor",Guid.NewGuid(),default);
        Check(!transport.Cards.ContainsKey(("T1","00005678"))&&(await db.EmployeeAttendanceCards.FindAsync(imported.Id))!.IsDeleted,"Deletion verifies absence before tombstoning central card");
        transport.Cards[("T1","00005678")]="6";var resurrection=await Execute("CardRead");
        Check(resurrection.State=="Failed"&&(await db.EmployeeAttendanceCards.FindAsync(imported.Id))!.IsDeleted,"A read cannot silently resurrect a deleted card");
        transport.Cards.Remove(("T1","00005678"));transport.Offline=true;
        var offline=await Execute("CardSync",card.Id,card.Revision);
        Check(offline.State=="WaitingForDevice"&&(await db.AttendanceDeviceEmployeeMappings.SingleAsync(x=>x.DeviceId==1)).DeviceEmployeeCode=="6","Disconnect retains the assigned ID and durable command");
        transport.Offline=false;var retry=await db.BiometricOperations.FindAsync(offline.Id);retry!.State="Queued";await db.SaveChangesAsync();await processor.Run(offline.Id,"actor",Guid.NewGuid(),default);
        Check((await web.Status("actor",1,offline.Id,default)).State=="Completed"&&transport.Writes==2,"Reconnect verifies an already-applied card instead of duplicating it");
        transport.Cards[("T1","00001234")]="99";
        await web.DeleteCard("actor",new(){EmployeeId=1,CardId=card.Id,ExpectedRevision=card.Revision},default);
        var external=await db.BiometricOperations.Where(x=>x.CardId==card.Id&&x.Kind=="CardDelete").ToArrayAsync();foreach(var child in external)await processor.Run(child.Id,"actor",Guid.NewGuid(),default);
        Check(transport.Cards[("T1","00001234")]=="99"&&(await db.EmployeeAttendanceCards.FindAsync(card.Id))!.IsDeleted,"Deletion preserves a card reassigned externally to someone else");
        Check(!JsonSerializer.Serialize(card).Contains("00001234")&&!JsonSerializer.Serialize(new DeviceAttendanceCard("00001234","6")).Contains("00001234"),"Generic serialization redacts card numbers");
        Check((await db.AuditLogs.ToListAsync()).All(x=>x.NewValues==null||!x.NewValues.Contains("00001234")),"Audit payloads use masked card numbers");
        store.Denied="Biometrics.Register";var denied=false;try{await web.SaveCard("actor",new(){EmployeeId=1,Number="9999"},default);}catch(UnauthorizedAccessException){denied=true;}
        Check(denied,"Register permission is enforced on central card creation");
        Console.WriteLine($"PASS {count} attendance-card checks; RAM database and synthetic native transport only.");
    }
    private sealed class Notifier:IBiometricWorkerClient{public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>Task.FromResult(true);}
    private sealed class Store:IAuthorizationStoreV2
    {
        public string? Denied;
        public Task<AuthorizationStateV2?> LoadAsync(string actor,CancellationToken ct=default)
        {
            var all=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
            var permissions=all.Keys.Where(x=>x!=Denied).ToHashSet();
            return Task.FromResult<AuthorizationStateV2?>(new(new(actor,true,null,1,true,false,1,true,1,null),new(DataScopeV2.All,1,1,null,new HashSet<int>()),all,permissions,new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
    private sealed class Device:IBiometricDeviceTransport
    {
        public Dictionary<(string,string),string> Cards=[];public int Writes;public bool Offline;
        public long Generation(string id)=>Offline?throw new RequestRuleException("RAM offline"):1;
        public DeviceUser? ReadUser(string id,long generation,string code)=>code=="6"?new("6","Hoang"):null;
        public IReadOnlyList<DeviceUser> ListUsers(string id,long generation)=>[new("6","Hoang")];
        public bool UserExists(string id,long generation,string code)=>code=="6";
        public IReadOnlyList<DeviceAttendanceCard> ReadCards(string id,long gen,string code)=>Cards.Where(x=>x.Key.Item1==id&&x.Value==code).Select(x=>new DeviceAttendanceCard(x.Key.Item2,x.Value)).ToArray();
        public DeviceAttendanceCard? ReadCard(string id,long gen,string number)=>Cards.TryGetValue((id,number),out var owner)?new(number,owner):null;
        public void CreateCard(string id,long gen,string code,string number){if(!Cards.TryAdd((id,number),code))throw new RequestRuleException("Duplicate");Writes++;}
        public void DeleteCard(string id,long gen,string code,string number){if(Cards.GetValueOrDefault((id,number))!=code)throw new RequestRuleException("Wrong owner");Cards.Remove((id,number));}
        public void EnsureUser(string id,long gen,string code,string name){}
        public BiometricDeviceCapability Probe(string id,long generation)=>throw new Exception("Card operation must not depend on biometric capability");
        public CapturedBiometricTemplate Capture(string id,long generation,int slot,int timeout,Action<int>? progress=null)=>throw new Exception("No biometric mutation");
        public (bool Exists,bool Matches) Inspect(string id,long generation,string code,int slot,byte[]? expected)=>throw new Exception("No biometric reads");
        public void Write(string id,long generation,string code,int slot,byte[] bytes,BiometricDeviceCapability cap)=>throw new Exception("No biometric mutation");
        public void Delete(string id,long generation,string code,int slot,BiometricDeviceCapability cap)=>throw new Exception("No biometric mutation");
    }
}
