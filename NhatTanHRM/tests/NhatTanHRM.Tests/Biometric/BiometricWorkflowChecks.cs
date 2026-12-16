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
using NhatTanHRM.Services.AuthorizationV2.Endpoints;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.Tests.Biometric;

internal static class BiometricWorkflowChecks
{
    public static async Task Run(Action<bool,string> check)
    {
        var checks=0;
        void Check(bool ok,string name){check(ok,name);checks++;}
        var all=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        var store=new Store {State=new(new("bio-user",true,null,1,true,false,42,true,1,2),new(DataScopeV2.All,42,1,2,new HashSet<int>()),
            all,all.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1)};
        await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("biometric-workflow-"+Guid.NewGuid()).Options,new HttpContextAccessor());
        db.Employees.Add(new(){EmployeeID=42,EmployeeCode="SYNTHETIC",FirstName="Synthetic",LastName="Fixture",BranchID=1,DepartmentID=2,isActive=true});
        db.AttendanceDevices.AddRange(new AttendanceDevice {Id=1,Name="Synthetic device 1",Model="SYNTHETIC",FirmwareVersion="1",BranchId=1,IsupDeviceId="SYNTHETIC1",IsupOnline=true,IsupLastSeenAt=DateTimeOffset.UtcNow},
            new AttendanceDevice {Id=2,Name="Synthetic device 2",Model="SYNTHETIC",FirmwareVersion="1",BranchId=2,IsupDeviceId="SYNTHETIC2",IsupOnline=true,IsupLastSeenAt=DateTimeOffset.UtcNow});
        db.AttendanceEmployeeMappings.Add(new(){EmployeeId=42,DeviceEmployeeCode="42",IsActive=true,EffectiveFrom=DateTimeOffset.UtcNow.AddDays(-1)});
        db.BiometricDeviceCapabilities.AddRange(new BiometricDeviceCapability{DeviceId=1,Online=true,Model="SYNTHETIC",Firmware="1",CaptureSupported=true,EnrollmentSupported=true,DeleteSupported=true,CompatibilityKey="SYNTHETIC/1",FingerMin=1,FingerMax=10,CheckedAt=DateTimeOffset.UtcNow},
            new BiometricDeviceCapability{DeviceId=2,Online=true,Model="SYNTHETIC",Firmware="1",CaptureSupported=true,EnrollmentSupported=true,DeleteSupported=true,CompatibilityKey="SYNTHETIC/1",FingerMin=1,FingerMax=10,CheckedAt=DateTimeOffset.UtcNow});
        await db.SaveChangesAsync();
        var access=new BiometricAccess(db,new AuthorizationEngineV2(store));
        var protection=new BiometricTemplateProtector(new EphemeralDataProtectionProvider());
        var transport=new Device();var notify=new Notifier();
        var web=new EmployeeBiometricService(db,access,notify);
        var processor=new BiometricCommandProcessor(db,access,protection,transport,new BiometricAutoSync(db,access));
        var registry=await db.AttendanceDevices.FindAsync(1);registry!.FirmwareVersion="older-registry-value";await db.SaveChangesAsync();
        Check((await web.Devices("bio-user",42,CancellationToken.None)).Single(x=>x.Id==1).CaptureSupported,"Live session capability remains usable when registry firmware metadata lags");
        registry.FirmwareVersion="1";await db.SaveChangesAsync();
        registry.BranchId=null;await db.SaveChangesAsync();
        Check((await web.Devices("bio-user",42,CancellationToken.None)).Any(x=>x.Id==1),"All-device scope includes an unassigned device without granting branch-scoped access");
        registry.BranchId=1;await db.SaveChangesAsync();
        var reconnectCapability=await db.BiometricDeviceCapabilities.FindAsync(1);reconnectCapability!.Online=false;await db.SaveChangesAsync();
        var reconnected=(await web.Devices("bio-user",42,CancellationToken.None)).Single(x=>x.Id==1);
        Check(reconnected.Online&&!reconnected.CapabilityFresh&&!reconnected.CaptureSupported,"Reconnected CMS device remains selectable for probing while capture awaits fresh capabilities");
        reconnectCapability.Online=true;await db.SaveChangesAsync();
        BiometricCommandForm Form(int slot=1,int device=1)=>new(){EmployeeId=42,DeviceId=device,FingerSlot=slot,ClientRequestId=Guid.NewGuid()};
        async Task<BiometricOperationView> Run(string kind,BiometricCommandForm form)
        {var started=await web.Create("bio-user",kind,form,CancellationToken.None);await processor.Run(started.Id,"bio-user",Guid.NewGuid(),CancellationToken.None);return await web.Status("bio-user",42,started.Id,CancellationToken.None);}
        var form=Form();var capture=await Run("Capture",form);
        Check(capture.State=="Captured"&&capture.TemplateBytes==4&&capture.Quality==85,"Real coordinator stages a synthetic capture with metadata only");
        var staged=await db.BiometricOperations.FindAsync(capture.Id);
        Check(staged!.PendingEncryptedTemplate is {Length:>4}&&!staged.PendingEncryptedTemplate.AsSpan().SequenceEqual(new byte[]{1,2,3,4}),"Pending capture is encrypted before persistence");
        Check(!JsonSerializer.Serialize(capture).Contains("Encrypted")&&!JsonSerializer.Serialize(capture).Contains("fingerData"),"Operation browser DTO excludes ciphertext and plaintext");
        var repeated=await web.Create("bio-user","Capture",form,CancellationToken.None);
        Check(repeated.Id==capture.Id&&await db.BiometricOperations.CountAsync(x=>x.ClientRequestId==form.ClientRequestId)==1,"Repeated request identifier returns the same operation");
        var reuse=false;try{await web.Create("bio-user","Sync",form,CancellationToken.None);}catch(RequestRuleException){reuse=true;}
        Check(reuse,"Request identifier cannot be reused for a different command");
        var saveForm=Form();saveForm.CaptureOperationId=capture.Id;
        var saved=await Run("Save",saveForm);
        Check(saved.State=="Completed"&&transport.Writes==1&&transport.UserCreates==1,"Save provisions a missing user, writes the chosen slot and verifies by reading back");
        var fingerprint=await db.EmployeeBiometricTemplates.SingleAsync();
        Check(fingerprint.FingerSlot==1&&fingerprint.Revision==1&&!fingerprint.IsDeleted&&fingerprint.EncryptedTemplate.Length>4,"Central template is encrypted and revisioned");
        Check(staged.PendingEncryptedTemplate==null&&staged.LeaseDeviceId==null,"Saving clears the staging ciphertext and capture reservation");
        Check(await db.BiometricDeviceSyncs.AnyAsync(x=>x.State=="Synced"&&x.Revision==1),"Device sync is confirmed only after exact template readback");
        var accessForm=Form();accessForm.ActivateAttendanceAccess=true;
        var activated=await Run("SyncUser",accessForm);
        Check(activated.State=="Completed"&&transport.AccessActivations==1&&transport.Writes==1,"Explicit reader-access repair verifies the existing user without rewriting fingerprints");
        var changedIntent=Form();changedIntent.ClientRequestId=accessForm.ClientRequestId;
        var intentRejected=false;try{await web.Create("bio-user","SyncUser",changedIntent,default);}catch(RequestRuleException){intentRejected=true;}
        Check(intentRejected,"A replay cannot change the persisted reader-activation consent");
        var invalidAccess=Form();invalidAccess.ActivateAttendanceAccess=true;
        var commandRejected=false;try{await web.Create("bio-user","Capture",invalidAccess,default);}catch(RequestRuleException){commandRejected=true;}
        Check(commandRejected,"Capture cannot implicitly request a change to an existing user's reader access");
        var identityProbe=await Run("Probe",Form());
        Check((await db.BiometricOperations.FindAsync(identityProbe.Id))!.AutoDispatch,"Read-only device probes survive a lost IPC notification through the durable queue");
        var terminalName=transport.ReadUser("SYNTHETIC1",1,"42")!.Name;
        Check(identityProbe.Message.Contains(terminalName)&&!(await db.BiometricDeviceCapabilities.FindAsync(1))!.Message.Contains(terminalName),
            "Probe shows the terminal name only on the authorized employee operation, never on shared device capabilities");
        transport.RenameUser("SYNTHETIC1",1,"42",terminalName,"");
        var unconfirmed=await Run("SyncUser",Form());
        Check(unconfirmed.State=="Failed"&&transport.ReadUser("SYNTHETIC1",1,"42")!.Name=="","An unnamed existing user is not claimed or renamed without explicit confirmation");
        var beforeNameWrites=transport.Writes;var beforeUserCreates=transport.UserCreates;
        var nameForm=Form();nameForm.ConfirmOverwrite=true;
        var confirmedName=await Run("SyncUser",nameForm);
        Check(confirmedName.State=="Completed"&&transport.ReadUser("SYNTHETIC1",1,"42")!.Name==BiometricIdentity.Name(await db.Employees.SingleAsync()),"Explicit confirmation names the unique centrally mapped existing ID");
        Check(transport.Writes==beforeNameWrites&&transport.UserCreates==beforeUserCreates,"Confirmed naming preserves native biometric samples and never recreates the user");
        Check(await db.AuditLogs.Where(x=>x.Action.StartsWith("Rename")).AllAsync(x=>x.Action.Length<=20),"Confirmed naming audit actions fit the existing SQL schema");
        var syncForm=Form(device:2);syncForm.ExpectedRevision=1;
        var synced=await Run("Sync",syncForm);
        Check(synced.State=="Completed"&&transport.Remote.ContainsKey(("SYNTHETIC2","42",1)),"Sync targets the mapped employee and identical finger slot on another device");
        transport.Remote[("SYNTHETIC2","42",1)]=[9,9,9,9];
        var conflictForm=Form(device:2);conflictForm.ExpectedRevision=1;
        var writes=transport.Writes;var conflict=await Run("Sync",conflictForm);
        Check(conflict.State=="OverwriteConfirmationRequired"&&transport.Writes==writes,"Different remote template is never overwritten without explicit confirmation");
        conflictForm=Form(device:2);conflictForm.ExpectedRevision=1;conflictForm.ConfirmOverwrite=true;
        Check((await Run("Sync",conflictForm)).State=="Completed","Explicit target confirmation permits replacement followed by exact readback");
        transport.Compatibility="OTHER/1";
        var incompatible=Form(device:2);incompatible.ExpectedRevision=1;writes=transport.Writes;
        Check((await Run("Sync",incompatible)).State=="Completed"&&transport.Writes==writes,"A different destination model can verify an already identical fingerprint without rewriting it");
        transport.Remote.Remove(("SYNTHETIC2","42",1));
        var crossModel=Form(device:2);crossModel.ExpectedRevision=1;
        Check((await Run("Sync",crossModel)).State=="Completed"&&transport.Writes==writes+1&&transport.Remote[("SYNTHETIC2","42",1)].SequenceEqual(new byte[]{1,2,3,4}),
            "A different-model device receives a missing fingerprint and verifies the exact bytes");
        transport.Compatibility="SYNTHETIC/1";
        transport.NextCapture=[5,2,3,4];transport.AllowCover=false;
        var reregister=Form();reregister.ExpectedRevision=1;
        var capturedAgain=await Run("Capture",reregister);
        var replace=Form();replace.CaptureOperationId=capturedAgain.Id;
        Check((await Run("Save",replace)).State=="Failed"&&fingerprint.Revision==1,"Re-registration requires explicit replacement consent");
        replace=Form();replace.CaptureOperationId=capturedAgain.Id;replace.ConfirmOverwrite=true;
        Check((await Run("Save",replace)).State=="Completed"&&fingerprint.Revision==2,"Confirmed re-registration replaces a different sample using targeted delete when cover is unsupported");
        Check(await db.BiometricDeviceSyncs.AnyAsync(x=>x.DeviceId==2&&x.State=="Pending"&&x.Revision==2),"Changing central template queues the new revision for every other device");
        transport.CaptureTimeout=true;
        var timeout=await Run("Capture",Form(slot:2));
        Check(timeout.State=="StopUnconfirmed"&&(await db.BiometricOperations.FindAsync(timeout.Id))!.LeaseDeviceId==1,"SDK timeout retains device reservation and does not claim successful cancellation");
        var end=Form(slot:2);end.CaptureOperationId=timeout.Id;
        var cancelled=await Run("Cancel",end);
        Check(cancelled.State=="Completed"&&(await web.Status("bio-user",42,timeout.Id,CancellationToken.None)).State=="StopUnconfirmed","Cancel request does not falsely mark a timed-out sensor as stopped");
        end=Form(slot:2);end.CaptureOperationId=timeout.Id;end.ConfirmOverwrite=true;
        Check((await Run("ConfirmStopped",end)).State=="Completed"&&(await db.BiometricOperations.FindAsync(timeout.Id))!.State=="StoppedByOperator","Explicit physical operator confirmation has a distinct audited terminal state");
        transport.CaptureTimeout=false;
        var discarded=await Run("Capture",Form(slot:3));var discard=Form(slot:3);discard.CaptureOperationId=discarded.Id;
        Check((await Run("Discard",discard)).State=="Completed"&&(await db.BiometricOperations.FindAsync(discarded.Id))!.PendingEncryptedTemplate==null,"Retry/discard destroys staged sample without changing enrolled template");
        var f=await db.EmployeeBiometricTemplates.SingleAsync();var del=Form();del.ExpectedRevision=f.Revision;
        Check((await Run("Delete",del)).State=="Completed"&&!f.IsDeleted,"Deleting one device preserves central sample while another known device still has it");
        del=Form(device:2);del.ExpectedRevision=f.Revision;
        Check((await Run("Delete",del)).State=="Completed"&&f.IsDeleted&&f.EncryptedTemplate.Length==0,"Last confirmed device deletion clears central ciphertext");
        var faceCapture=await Run("Capture",Form(slot:0));var faceSave=Form(slot:0);faceSave.CaptureOperationId=faceCapture.Id;
        var faceSaved=await Run("Save",faceSave);
        Check(faceSaved.State=="Completed"&&await db.EmployeeBiometricTemplates.AnyAsync(x=>x.FingerSlot==0&&!x.IsDeleted),"Face capture and verified enrollment use a distinct single face slot");
        var automatic=await db.BiometricOperations.Where(x=>x.ParentOperationId==faceSaved.Id&&x.AutoDispatch).ToListAsync();
        Check(automatic.Count==2&&automatic.All(x=>x.Kind=="Sync"&&x.FingerSlot==0),"Saving automatically queues every authorized active device for the exact face revision");
        var automaticTarget=automatic.Single(x=>x.DeviceId==2);
        transport.DisconnectOnWrite=true;
        await processor.Run(automaticTarget.Id,"bio-user",Guid.NewGuid(),CancellationToken.None);
        Check(automaticTarget.State=="WaitingForDevice"&&automaticTarget.NativeMutationStarted,"Connection loss after an automatic write queues reconciliation without claiming success");
        transport.Offline=false;automaticTarget.State="Queued";await db.SaveChangesAsync();
        var writesBeforeReconnect=transport.Writes;
        await processor.Run(automaticTarget.Id,"bio-user",Guid.NewGuid(),CancellationToken.None);
        Check(automaticTarget.State=="Completed"&&transport.Writes==writesBeforeReconnect,"Reconnected automatic sync reads back a completed write without applying it twice");
        Check(await db.BiometricDeviceSyncs.AnyAsync(x=>x.Fingerprint.FingerSlot==0&&x.DeviceId==2&&x.State=="Synced"),"Automatically queued face sync verifies the destination record");
        var faceJson=JsonSerializer.Serialize(await web.Profile("bio-user",42,CancellationToken.None));
        Check(!faceJson.Contains("Encrypted")&&!faceJson.Contains("modelData"),"Face profile returns metadata only");
        var faceWrongSlot=false;try{protection.Unprotect(42,1,protection.Protect(42,0,[1,2,3,4]));}catch(CryptographicException){faceWrongSlot=true;}
        Check(faceWrongSlot,"Face ciphertext cannot be substituted into a fingerprint slot");
        var writesBeforeUnavailableFace=transport.Writes;
        transport.FaceReadbackUnavailable=true;
        var unavailableFaceForm=Form(slot:0);unavailableFaceForm.ExpectedRevision=1;
        var unavailableFace=await Run("Sync",unavailableFaceForm);
        Check(unavailableFace.State=="VerificationRequired"&&transport.Writes==writesBeforeUnavailableFace,
            "A model-only face readback requires verification without declaring a different image or overwriting it");
        Check(await db.BiometricDeviceSyncs.AnyAsync(x=>x.Fingerprint.FingerSlot==0&&x.DeviceId==1&&x.State=="VerificationRequired"),
            "Unavailable JPEG comparison remains visible on the device sync record");
        transport.FaceReadbackUnavailable=false;
        var facePayload=System.Text.Encoding.UTF8.GetBytes("{\"captureProgress\":100,\"faceQuality\":79,\"modelData\":\"AQIDBA==\"}");
        using(var frame=FacePayload.Parse(facePayload,facePayload.Length))Check(frame.Progress==100&&frame.Quality==79&&frame.Data!.Length==4&&frame.Format=="FaceModel","Face response parser preserves actual device progress and model data");
        var faceDeletion=Form(slot:0);faceDeletion.DeleteAll=true;faceDeletion.ExpectedRevision=1;
        var deletionStarted=await web.Create("bio-user","Delete",faceDeletion,CancellationToken.None);
        Check(await db.EmployeeBiometricTemplates.AnyAsync(x=>x.FingerSlot==0&&x.DeletionRequested),"Global deletion freezes face registration and automatic synchronization");
        Check(!await db.BiometricOperations.AnyAsync(x=>x.EmployeeId==42&&x.FingerSlot==0&&x.Kind=="Sync"&&(x.State=="Queued"||x.State=="WaitingForDevice")),"Global deletion supersedes unsent automatic sync jobs");
        await processor.Run(deletionStarted.Id,"bio-user",Guid.NewGuid(),CancellationToken.None);
        foreach(var removal in await db.BiometricOperations.Where(x=>x.ParentOperationId==deletionStarted.Id&&x.Kind=="Delete").ToListAsync())
            await processor.Run(removal.Id,"bio-user",Guid.NewGuid(),CancellationToken.None);
        Check(await db.EmployeeBiometricTemplates.AnyAsync(x=>x.FingerSlot==0&&x.IsDeleted&&!x.DeletionRequested&&x.EncryptedTemplate.Length==0),"Global deletion clears ciphertext only after all managed devices confirm removal");
        var deleteFixture=new EmployeeBiometricTemplate {EmployeeId=42,FingerSlot=4,SourceDeviceId=1,Revision=1,CompatibilityKey="SYNTHETIC/1",EncryptedTemplate=protection.Protect(42,4,[4,4,4,4])};
        db.EmployeeBiometricTemplates.Add(deleteFixture);await db.SaveChangesAsync();
        db.BiometricDeviceSyncs.AddRange(new BiometricDeviceSync {TemplateId=deleteFixture.Id,DeviceId=1,DeviceEmployeeCode="42",Revision=1,State="Synced",EncryptedVerifiedTemplate=deleteFixture.EncryptedTemplate.ToArray()},
            new BiometricDeviceSync {TemplateId=deleteFixture.Id,DeviceId=2,DeviceEmployeeCode="42",Revision=1,State="VerificationRequired"});
        transport.Remote[("SYNTHETIC1","42",4)]=[4,4,4,4];transport.Remote[("SYNTHETIC2","42",4)]=[9,9,9,9];await db.SaveChangesAsync();
        var deleteFromUntouched=Form(slot:4,device:2);deleteFromUntouched.DeleteAll=true;deleteFromUntouched.ExpectedRevision=1;
        var coordinated=await web.Create("bio-user","Delete",deleteFromUntouched,CancellationToken.None);
        Check(coordinated.State=="Completed"&&!deleteFixture.IsDeleted&&
            (await db.BiometricDeviceSyncs.SingleAsync(x=>x.TemplateId==deleteFixture.Id&&x.DeviceId==2)).State=="NeverApplied",
            "Delete-all skips its coordinator device when it never received the template, while retaining the known managed copy");
        foreach(var removal in await db.BiometricOperations.Where(x=>x.ParentOperationId==coordinated.Id&&x.Kind=="Delete").ToListAsync())
            await processor.Run(removal.Id,"bio-user",Guid.NewGuid(),CancellationToken.None);
        Check(deleteFixture.IsDeleted&&!transport.Remote.ContainsKey(("SYNTHETIC1","42",4))&&transport.Remote[("SYNTHETIC2","42",4)].SequenceEqual(new byte[]{9,9,9,9}),
            "Coordinated deletion removes the verified managed copy and central bytes without touching an unrelated terminal template");
        var replacedFixture=new EmployeeBiometricTemplate {EmployeeId=42,FingerSlot=5,SourceDeviceId=1,Revision=1,CompatibilityKey="SYNTHETIC/1",EncryptedTemplate=protection.Protect(42,5,[5,5,5,5])};
        db.EmployeeBiometricTemplates.Add(replacedFixture);await db.SaveChangesAsync();
        db.BiometricDeviceSyncs.Add(new(){TemplateId=replacedFixture.Id,DeviceId=1,DeviceEmployeeCode="42",Revision=1,State="Synced",EncryptedVerifiedTemplate=replacedFixture.EncryptedTemplate.ToArray()});
        transport.Remote[("SYNTHETIC1","42",5)]=[9,8,7,6];await db.SaveChangesAsync();
        var removeReplaced=Form(slot:5);removeReplaced.ExpectedRevision=1;removeReplaced.DeleteAll=true;
        var replacedResult=await Run("Delete",removeReplaced);
        Check(replacedResult.State=="Completed"&&replacedFixture.IsDeleted&&replacedFixture.EncryptedTemplate.Length==0&&
            transport.Remote[("SYNTHETIC1","42",5)].SequenceEqual(new byte[]{9,8,7,6})&&
            (await db.BiometricDeviceSyncs.SingleAsync(x=>x.TemplateId==replacedFixture.Id)).State=="ReplacedExternally",
            "Deleting an old central template preserves a different external replacement and records that distinction explicitly");
        var olderRevision=new EmployeeBiometricTemplate {EmployeeId=42,FingerSlot=6,SourceDeviceId=1,Revision=2,EncryptedTemplate=protection.Protect(42,6,[6,6,6,6])};
        db.EmployeeBiometricTemplates.Add(olderRevision);await db.SaveChangesAsync();
        db.BiometricDeviceSyncs.Add(new(){TemplateId=olderRevision.Id,DeviceId=2,Revision=2,State="VerificationRequired"});
        db.BiometricOperations.Add(new(){EmployeeId=42,DeviceId=2,FingerSlot=6,ActorUserId="bio-user",ClientRequestId=Guid.NewGuid(),Kind="Sync",State="Failed",ExpectedRevision=1,NativeMutationStarted=true});
        await db.SaveChangesAsync();
        Check(!await new BiometricAutoSync(db,access).NeverApplied(olderRevision,2,CancellationToken.None),
            "An uncertain native write of an older revision prevents a false never-applied classification");
        var offlineCapability=await db.BiometricDeviceCapabilities.FindAsync(2);
        offlineCapability!.Online=false;offlineCapability.CheckedAt=DateTimeOffset.UtcNow.AddMinutes(-5);await db.SaveChangesAsync();
        var offlineDelete=Form(slot:6,device:2);offlineDelete.ExpectedRevision=2;
        var pendingDelete=await web.Create("bio-user","Delete",offlineDelete,CancellationToken.None);
        var durableDelete=await db.BiometricOperations.FindAsync(pendingDelete.Id);
        Check(pendingDelete.State=="Queued"&&durableDelete!.AutoDispatch&&durableDelete.ExpiresAt==DateTimeOffset.MaxValue&&!durableDelete.NativeMutationStarted,
            "Retrying a deletion accepts offline or expired capability state and persists a durable job without native mutation");
        var foreign=false;try{await web.Status("other-user",42,capture.Id,CancellationToken.None);}catch(UnauthorizedAccessException){foreign=true;}
        Check(foreign,"Another actor cannot read or manipulate capture operation");
        store.State=store.State! with {Scope=new(DataScopeV2.OwnBranch,42,1,2,new HashSet<int>())};
        var outside=false;try{await web.Create("bio-user","Probe",Form(device:2),CancellationToken.None);}catch(UnauthorizedAccessException){outside=true;}
        Check(outside,"Device branch is checked on the server");
        store.State=store.State! with {RoleGrants=new HashSet<string>{"Employees.View","Biometrics.View"}};
        var denied=false;try{await web.Create("bio-user","Capture",Form(),CancellationToken.None);}catch(UnauthorizedAccessException){denied=true;}
        Check(denied,"View permission does not imply enrollment permission");
        Check(await db.BiometricAudits.AnyAsync(x=>x.Action=="Save"&&x.State=="Completed")&&!JsonSerializer.Serialize(await db.BiometricAudits.ToListAsync()).Contains("EncryptedTemplate"),"Audit stores operation metadata, never templates");
        Check(PermissionCatalogV2.Find("Biometrics.Register")!.Dependencies.Contains("Biometrics.View"),"Enrollment catalog depends on biometric view permission");
        foreach(var action in new[]{"Profile","Devices","Status","History","Probe","Capture","Save","Sync","Delete","Cancel","Discard","ConfirmStopped"})
            Check(EndpointRegistryV2.Find("EmployeeBiometrics",action,action is "Profile" or "Devices" or "Status" or "History"?"GET":"POST")!=null,"Endpoint catalog covers "+action);
        using var decrypted=new CapturedBiometricTemplate(protection.Unprotect(42,1,protection.Protect(42,1,[1,2,3,4])),85);
        Check(decrypted.Template.SequenceEqual(new byte[]{1,2,3,4}),"Template encryption roundtrips inside the trusted backend");
        var wrongBinding=false;try{protection.Unprotect(43,1,protection.Protect(42,1,[1,2,3,4]));}catch(CryptographicException){wrongBinding=true;}
        Check(wrongBinding,"Ciphertext is bound to employee and slot");
        Console.WriteLine($"PASS {checks} production biometric workflow checks; synthetic transport and EF InMemory only, no SQL or device touched.");
    }
    private sealed class Store:IAuthorizationStoreV2
    {public AuthorizationStateV2? State{get;set;}public Task<AuthorizationStateV2?> LoadAsync(string id,CancellationToken ct=default)=>Task.FromResult(id==State?.Account.UserId?State:null);}
    private sealed class Notifier:IBiometricWorkerClient {public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>Task.FromResult(true);}
    private sealed class Device:IBiometricDeviceTransport
    {
        public Dictionary<(string,string,int),byte[]> Remote{get;}=new();
        private readonly Dictionary<(string,string),string> users=new();
        public int Writes,UserCreates,AccessActivations;public bool CaptureTimeout;public string Compatibility="SYNTHETIC/1";public bool AllowCover=true;public byte[] NextCapture=[1,2,3,4];
        public bool DisconnectOnWrite,Offline,FaceReadbackUnavailable;
        public long Generation(string deviceId)=>Offline?throw new RequestRuleException("Synthetic disconnected device."):1;
        public BiometricDeviceCapability Probe(string id,long generation)=>new(){Online=true,CaptureSupported=true,EnrollmentSupported=true,DeleteSupported=true,OverwriteSupported=AllowCover,FaceCaptureSupported=true,FaceEnrollmentSupported=true,FaceDeleteSupported=true,FaceModelSupported=true,
            EnrollmentMode="Setup",Model=Compatibility.Split('/')[0],Firmware="1",CompatibilityKey=Compatibility,FingerMin=1,FingerMax=10,CheckedAt=DateTimeOffset.UtcNow,Message="Synthetic capability"};
        public bool UserExists(string id,long gen,string code)=>users.ContainsKey((id,code));
        public DeviceUser? ReadUser(string id,long gen,string code)=>users.TryGetValue((id,code),out var name)?new(code,name):null;
        public IReadOnlyList<DeviceUser> ListUsers(string id,long gen)=>users.Where(x=>x.Key.Item1==id).Select(x=>new DeviceUser(x.Key.Item2,x.Value)).ToArray();
        public void EnsureUser(string id,long gen,string code,string name){if(users.TryAdd((id,code),name))UserCreates++;}
        public void RenameUser(string id,long gen,string code,string expectedName,string name){if(!users.TryGetValue((id,code),out var current)||current!=expectedName)throw new RequestRuleException("Synthetic identity changed.");users[(id,code)]=name;}
        public void ActivateAttendanceAccess(string id,long gen,string code,string expectedName){if(users.GetValueOrDefault((id,code))!=expectedName)throw new RequestRuleException("Wrong owner");AccessActivations++;}
        public CapturedBiometricTemplate Capture(string id,long gen,int slot,int timeout,Action<int>? progress=null){if(CaptureTimeout)throw new InvalidOperationException("SDK error 10.");return new(NextCapture.ToArray(),85,slot==0?"FaceModel":"Fingerprint");}
        public (bool Exists,bool Matches) Inspect(string id,long gen,string code,int slot,byte[]? expected)
        {
            if(slot==0&&expected!=null&&FaceReadbackUnavailable)throw new FaceImageVerificationUnavailableException();
            return Remote.TryGetValue((id,code,slot),out var data)?(true,expected!=null&&data.SequenceEqual(expected)):(false,false);
        }
        public void Write(string id,long gen,string code,int slot,byte[] template,BiometricDeviceCapability cap){Writes++;Remote[(id,code,slot)]=template.ToArray();if(DisconnectOnWrite){DisconnectOnWrite=false;Offline=true;throw new InvalidOperationException("Synthetic transport disconnected after write.");}}
        public void Delete(string id,long gen,string code,int slot,BiometricDeviceCapability cap)=>Remote.Remove((id,code,slot));
    }
}
