using System.Collections.Concurrent;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Models.AuthorizationV2;
using SkiaSharp;

namespace NhatTanHRM.Tests.Biometric;

internal static class DeviceIdentityChecks
{
    public static async Task Run(Action<bool,string> check)
    {
        var checks=0;
        void Check(bool ok,string name){check(ok,name);checks++;}
        Check(BiometricIdentity.Normalize("Nguyễn Như Hoàng")==BiometricIdentity.Normalize(" NGUYEN   NHU HOANG "),"Diacritics, case and spacing compare identically");
        Check(BiometricIdentity.Normalize("Đỗ Ngọc Anh")==BiometricIdentity.Normalize("Do Ngoc Anh"),"Vietnamese D-stroke is normalized");
        Check(BiometricIdentity.Normalize("Mai Trung Kiên")!=BiometricIdentity.Normalize("Mai Xuân Kiên"),"Different names are not treated as accent variants");
        Check(BiometricIdentity.Name(Person(1))=="Nguyễn Như Hoàng","Terminal display name preserves Vietnamese accents and contains no business-code prefix");
        var longName=BiometricIdentity.Name(new string('ễ',40));
        Check(System.Text.Encoding.UTF8.GetByteCount(longName)<=32&&!longName.Contains('\uFFFD'),"Long Vietnamese names keep complete Unicode scalars within the legacy byte limit");
        Check(!BiometricIdentity.TryId("-1",out _)&&!BiometricIdentity.TryId("abc",out _)&&!BiometricIdentity.TryId("0",out _),"Invalid/nonpositive IDs rejected");
        Check(BiometricIdentity.NextId([1,3,int.MaxValue])==2,"A large existing ID does not prevent safe allocation into an unused gap");
        var options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("identity-"+Guid.NewGuid()).Options;
        await using(var db=Open(options))
        {
            var employee=Person(1);var device=Terminal(1);db.AddRange(employee,device);
            db.AttendanceEmployeeMappings.Add(new(){EmployeeId=1,DeviceEmployeeCode="0007",IsActive=true,EffectiveFrom=DateTimeOffset.UtcNow.AddYears(-1)});
            await db.SaveChangesAsync();
            var transport=new MemoryDevice();transport.Users[("T1","0007")]=new("0007","Nguyen Nhu Hoang");
            var service=new BiometricDeviceIdentity(db,transport);
            var binding=await service.Reserve(employee,device,1,default);
            Check(binding.DeviceEmployeeCode=="0007"&&binding.NumericId==7&&binding.State=="UserVerified","Existing valid padded ID and accentless name are preserved");
            transport.Users[("T1","0007")]=new("0007","Another Employee");
            var rejected=await Reject(()=>service.EnsureUser(binding,device,1,default));
            Check(rejected&&binding.State=="Conflict"&&binding.Message.Contains("Another Employee")&&transport.Creates==0&&transport.Writes==0,"Ownership conflict identifies the terminal name, stops all writes and ignores template overwrite consent");
            binding.AcceptedLegacyName="Hoang";
            transport.Users[("T1","0007")]=new("0007","Hoang");
            await service.EnsureUser(binding,device,1,default);
            var otherBinding=new AttendanceDeviceEmployeeMapping {NumericId=7,IdentityName=binding.IdentityName};
            Check(binding.State=="UserVerified"&&binding.DeviceEmployeeCode=="0007"&&transport.Creates==0&&transport.Writes==0&&
                !BiometricIdentity.Owns(otherBinding,new("0007","Hoang")),"An explicitly confirmed short name verifies only its own binding without renaming, rewriting or authorizing another binding");
            transport.Users[("T1","0007")]=new("0007","Nguyễn Như Hoàng");
            await service.EnsureUser(binding,device,1,default);
            Check(binding.NumericId==7&&transport.Creates==0,"Corrected ownership reuses the same reserved ID without recreation");
        }
        options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("identity-"+Guid.NewGuid()).Options;
        await using(var db=Open(options))
        {
            var employee=Person(1);var device=Terminal(1);db.AddRange(employee,device);await db.SaveChangesAsync();
            var transport=new MemoryDevice();transport.Users[("T1","77")]=new("77","NGUYEN NHU HOANG");
            var binding=await new BiometricDeviceIdentity(db,transport).Reserve(employee,device,1,default);
            Check(binding.NumericId==77&&binding.State=="UserVerified"&&transport.Creates==0,"Unique existing accentless terminal identity retains its device-local ID without a global mapping");
        }
        options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("identity-"+Guid.NewGuid()).Options;
        await using(var db=Open(options))
        {
            var employee=Person(1);var device=Terminal(1);db.AddRange(employee,device,Terminal(2));await db.SaveChangesAsync();
            var transport=new MemoryDevice();
            for(var i=1;i<=10;i++)transport.Users[("T1",i.ToString())]=new(i.ToString(),"OTHER");
            for(var i=1;i<=80;i++)transport.Users[("T2",i.ToString())]=new(i.ToString(),"OTHER");
            var service=new BiometricDeviceIdentity(db,transport);
            var one=await service.Reserve(employee,device,1,default);
            var two=await service.Reserve(employee,await db.AttendanceDevices.SingleAsync(x=>x.Id==2),1,default);
            Check(one.NumericId==11&&two.NumericId==81,"Missing ID uses actual device inventory and remains device-specific");
            transport.FailAfterCreate=true;
            Check(await Reject(()=>service.EnsureUser(one,device,1,default)),"Unknown result after user creation does not report success");
            var retained=await service.Reserve(employee,device,1,default);await service.EnsureUser(retained,device,1,default);
            Check(retained.NumericId==11&&transport.Creates==1&&retained.State=="UserVerified","Retry retains reservation and reconciles successful user creation without duplicating it");
            transport.Users[("T2","81")]=new("81","Different person");
            Check(await Reject(async()=>await service.EnsureUser(two,await db.AttendanceDevices.SingleAsync(x=>x.Id==2),1,default)),"Externally inserted collision after allocation is rejected");
            Check((await db.AttendanceDeviceEmployeeMappings.SingleAsync(x=>x.DeviceId==2)).NumericId==81,"Collision never releases or changes the allocated ID");
        }
        options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("identity-"+Guid.NewGuid()).Options;
        await using(var db=Open(options))
        {
            var employee=Person(1);var device=Terminal(1);db.AddRange(employee,device);await db.SaveChangesAsync();
            var transport=new MemoryDevice{IncompleteInventory=true};
            Check(await Reject(()=>new BiometricDeviceIdentity(db,transport).Reserve(employee,device,1,default)),"Incomplete/offline inventory prevents allocation");
            Check(!await db.AttendanceDeviceEmployeeMappings.AnyAsync(),"Failed inventory creates no speculative ID");
        }
        var root=new InMemoryDatabaseRoot();var name="concurrent-identities-"+Guid.NewGuid();
        await using(var db=Open(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("homonyms-"+Guid.NewGuid()).Options))
        {
            var first=Person(1);var second=Person(2);var device=Terminal(1);db.AddRange(first,second,device);await db.SaveChangesAsync();
            var native=new MemoryDevice();native.Users[("T1","90")]=new("90","Nguyễn Như Hoàng");
            Check(await Reject(()=>new BiometricDeviceIdentity(db,native).Reserve(first,device,1,default))&&!await db.AttendanceDeviceEmployeeMappings.AnyAsync(),
                "Full-name-only display never auto-binds one terminal ID to ambiguous employees sharing the name");
        }
        options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(name,root).Options;
        await using(var db=Open(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("verified-homonyms-"+Guid.NewGuid()).Options))
        {
            var first=Person(1);var second=Person(2);var device=Terminal(1);db.AddRange(first,second,device);
            db.AttendanceDeviceEmployeeMappings.Add(new(){DeviceId=1,EmployeeId=1,NumericId=90,DeviceEmployeeCode="90",State="UserVerified",IdentityName=BiometricIdentity.Name(first)});
            await db.SaveChangesAsync();var native=new MemoryDevice();native.Users[("T1","90")]=new("90",BiometricIdentity.Name(first));
            var binding=await new BiometricDeviceIdentity(db,native).Reserve(second,device,1,default);
            Check(binding.NumericId!=90&&binding.EmployeeId==2&&native.Users[("T1","90")].Name==BiometricIdentity.Name(first),
                "A homonym with an existing verified owner gets a separate reservation without transferring that owner's ID");
        }
        await using(var db=Open(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("unverified-homonyms-"+Guid.NewGuid()).Options))
        {
            var first=Person(1);var second=Person(2);var device=Terminal(1);db.AddRange(first,second,device);
            db.AttendanceDeviceEmployeeMappings.Add(new(){DeviceId=1,EmployeeId=1,NumericId=90,DeviceEmployeeCode="90",State="Conflict",IdentityName=BiometricIdentity.Name(first)});
            await db.SaveChangesAsync();var native=new MemoryDevice();native.Users[("T1","90")]=new("90",BiometricIdentity.Name(first));
            Check(await Reject(()=>new BiometricDeviceIdentity(db,native).Reserve(second,device,1,default))&&await db.AttendanceDeviceEmployeeMappings.CountAsync()==1,
                "Unverified homonyms still block allocation instead of guessing ownership");
        }
        await using(var seed=Open(options)){seed.AttendanceDevices.Add(Terminal(1));for(var i=1;i<=40;i++)seed.Employees.Add(Person(i));await seed.SaveChangesAsync();}
        var concurrent=new MemoryDevice();
        var start=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks=Enumerable.Range(1,40).Select(id=>Task.Run(async()=>
        {
            await start.Task;
            await using var db=Open(options);
            var binding=await new BiometricDeviceIdentity(db,concurrent).Reserve(await db.Employees.SingleAsync(x=>x.EmployeeID==id),await db.AttendanceDevices.SingleAsync(),1,default);
            return binding.NumericId;
        })).ToArray();
        start.SetResult();var ids=await Task.WhenAll(tasks);
        Check(ids.Distinct().Count()==40&&ids.Min()==1&&ids.Max()==40,"Forty concurrent employees never receive duplicate device IDs");
        await using(var db=Open(options))
        {
            var entity=db.Model.FindEntityType(typeof(AttendanceDeviceEmployeeMapping))!;
            Check(entity.GetIndexes().Any(i=>i.IsUnique&&i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"DeviceId","NumericId"})),"SQL model defines UNIQUE(device, numeric ID)");
            Check(entity.GetIndexes().Any(i=>i.IsUnique&&i.Properties.Select(p=>p.Name).SequenceEqual(new[]{"DeviceId","EmployeeId"})),"SQL model defines UNIQUE(device, employee)");
            Check(entity.FindProperty("RowVersion")!.IsConcurrencyToken,"Reservation edits have optimistic concurrency");
        }
        var sample=new EmployeeBiometricTemplate{FingerSlot=1,DataFormat="Fingerprint",CompatibilityKey="MODEL/1.4.21"};
        var capability=new BiometricDeviceCapability{Model="MODEL",CompatibilityKey="MODEL/1.4.1",EnrollmentSupported=true,FingerMin=1,FingerMax=10};
        Check(BiometricCompatibility.Allows(sample,capability),"Same-model firmware patches allow exact-readback fingerprint synchronization");
        capability.Model="OTHER";capability.CompatibilityKey="OTHER/1.4.1";
        Check(BiometricCompatibility.Allows(sample,capability),"Fingerprint synchronization permits different device models");
        capability.EnrollmentSupported=false;
        Check(!BiometricCompatibility.Allows(sample,capability),"Cross-model transfer still requires fingerprint enrollment support");
        capability.EnrollmentSupported=true;capability.FingerMax=0;
        Check(!BiometricCompatibility.Allows(sample,capability),"Cross-model transfer still checks supported finger slots");
        capability.FingerMax=10;sample.DataFormat="FaceModel";
        Check(!BiometricCompatibility.Allows(sample,capability),"A face model cannot be sent as a fingerprint");
        sample.FingerSlot=0;sample.DataFormat="FaceJpeg";capability.FaceEnrollmentSupported=true;
        Check(BiometricCompatibility.Allows(sample,capability),"JPEG faces can synchronize across face-capable models");
        sample.DataFormat="FaceModel";
        Check(!BiometricCompatibility.Allows(sample,capability),"Proprietary face models are not silently treated as portable JPEGs");

        using var bitmap=new SKBitmap(300,400);using(var canvas=new SKCanvas(bitmap))canvas.Clear(SKColors.Beige);
        using var image=SKImage.FromBitmap(bitmap);using var png=image.Encode(SKEncodedImageFormat.Png,100);
        var bytes=png.ToArray();
        var file=new FormFile(new MemoryStream(bytes),0,bytes.Length,"image","face.png"){Headers=new HeaderDictionary(),ContentType="image/png"};
        var normalized=await FaceImageUpload.Read(file,default);
        Check(FacePayload.IsJpeg(normalized)&&normalized.Length<FacePayload.MaximumImageBytes,"Uploaded PNG is fully decoded and normalized into bounded JPEG");
        var enrollment=System.Text.Encoding.UTF8.GetString(FacePayload.EnrollmentHttp("7",normalized,"HRM1 NGUYEN NHU HOANG",false));
        Check(enrollment.StartsWith("POST /ISAPI/Intelligent/FDLib/FaceDataRecord?")&&enrollment.Contains("HRM1 NGUYEN NHU HOANG"),"New face enrollment uses create endpoint and includes required verified user name");
        var invalid=new FormFile(new MemoryStream(new byte[]{255,216,0,255,217}),0,5,"image","fake.jpg");
        Check(await Reject(()=>FaceImageUpload.Read(invalid,default)),"Truncated/spoofed JPEG cannot become a stored biometric");
        var oversized=new FormFile(Stream.Null,0,FaceImageUpload.MaximumUploadBytes+1L,"image","large.jpg");
        Check(await Reject(()=>FaceImageUpload.Read(oversized,default)),"Image byte limit is enforced before decoding");

        options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("face-consent-"+Guid.NewGuid()).Options;
        await using(var db=Open(options))
        {
            db.AddRange(Person(1),Terminal(1),Terminal(2));await db.SaveChangesAsync();
            var access=new BiometricAccess(db,new AuthorizationEngineV2(new AllowStore()));
            var web=new EmployeeBiometricService(db,access,new NoNotifier());
            var protector=new BiometricTemplateProtector(new EphemeralDataProtectionProvider());
            FaceUploadForm Upload(int revision,bool consent)=>new(){EmployeeId=1,DeviceId=1,ExpectedRevision=revision,ConfirmOverwrite=consent,ClientRequestId=Guid.NewGuid(),
                Image=new FormFile(new MemoryStream(bytes),0,bytes.Length,"image","face.png")};
            var request=Upload(0,false);var first=await web.UploadFace("bio",request,protector,default);
            var second=await web.UploadFace("bio",request,protector,default);
            Check(first.Id==second.Id&&(await db.EmployeeBiometricTemplates.SingleAsync()).Revision==1,"Repeated upload request is idempotent and preserves its central revision");
            Check(await Reject(()=>web.UploadFace("bio",Upload(1,false),protector,default)),"Central face replacement requires consent on the server");
            var replacement=await web.UploadFace("bio",Upload(1,true),protector,default);
            var jobs=await db.BiometricOperations.Where(x=>x.ParentOperationId==replacement.Id).ToListAsync();
            Check(jobs.Count==2&&jobs.All(x=>!x.ConfirmOverwrite),"Central photo replacement consent never grants destination-device overwrite consent");
            Check(jobs.All(x=>x.AutoDispatch&&x.State=="Queued")&&(await db.EmployeeBiometricTemplates.SingleAsync()).Revision==2,"Uploading a face atomically saves its encrypted revision and every destination job, including offline devices");
        }
        var commandName="duplicate-command-"+Guid.NewGuid();
        options=new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(commandName,new InMemoryDatabaseRoot()).Options;
        var operation=new BiometricOperation{EmployeeId=1,DeviceId=1,FingerSlot=1,Kind="Capture",ActorUserId="bio",LeaseDeviceId=1,ClientRequestId=Guid.NewGuid()};
        await using(var seed=Open(options)){seed.AddRange(Person(1),Terminal(1),operation);await seed.SaveChangesAsync();}
        var duplicateTransport=new MemoryDevice();var sharedProtector=new BiometricTemplateProtector(new EphemeralDataProtectionProvider());
        await Task.WhenAll(Enumerable.Range(0,6).Select(_=>Task.Run(async()=>
        {
            await using var db=Open(options);var access=new BiometricAccess(db,new AuthorizationEngineV2(new AllowStore()));
            await new BiometricCommandProcessor(db,access,sharedProtector,duplicateTransport,new BiometricAutoSync(db,access)).Run(operation.Id,"bio",Guid.NewGuid(),default);
        })));
        Check(duplicateTransport.Captures==1,"Six concurrent deliveries of one command execute the capture once after a locked state reload");
        Console.WriteLine($"PASS {checks} device identity, concurrency, compatibility and face-upload checks; RAM only.");
    }
    private static ApplicationDbContext Open(DbContextOptions<ApplicationDbContext> options)=>new(options,new HttpContextAccessor());
    private static Employee Person(int id)=>new(){EmployeeID=id,EmployeeCode="NV"+id.ToString("D6"),LastName="Nguyễn Như",FirstName="Hoàng",isActive=true};
    private static AttendanceDevice Terminal(int id)=>new(){Id=id,Name="Synthetic "+id,IsupDeviceId="T"+id,IsActive=true,IsRegistered=true};
    private static async Task<bool> Reject(Func<Task> task){try{await task();return false;}catch(RequestRuleException){return true;}}
    private sealed class MemoryDevice:IBiometricDeviceTransport
    {
        public ConcurrentDictionary<(string,string),DeviceUser> Users {get;}=new();
        public int Creates,Writes,Captures;public bool FailAfterCreate,IncompleteInventory;
        public long Generation(string id)=>1;
        public DeviceUser? ReadUser(string id,long gen,string code)=>Users.GetValueOrDefault((id,code));
        public IReadOnlyList<DeviceUser> ListUsers(string id,long gen)=>IncompleteInventory?throw new RequestRuleException("Incomplete inventory"):Users.Where(x=>x.Key.Item1==id).Select(x=>x.Value).ToArray();
        public bool UserExists(string id,long gen,string code)=>ReadUser(id,gen,code)!=null;
        public void EnsureUser(string id,long gen,string code,string name)
        {
            if(Users.TryAdd((id,code),new(code,name)))Creates++;
            if(FailAfterCreate){FailAfterCreate=false;throw new RequestRuleException("Connection lost after create");}
        }
        public BiometricDeviceCapability Probe(string id,long gen)=>new(){Online=true,Model="TEST",Firmware="1",CompatibilityKey="TEST/1",CaptureSupported=true,EnrollmentSupported=true,FingerMin=1,FingerMax=10,CheckedAt=DateTimeOffset.UtcNow};
        public CapturedBiometricTemplate Capture(string id,long gen,int slot,int timeout,Action<int>? progress=null){Interlocked.Increment(ref Captures);Thread.Sleep(50);return new([1,2,3,4],80);}
        public (bool Exists,bool Matches) Inspect(string id,long gen,string code,int slot,byte[]? expected)=>(false,false);
        public void Write(string id,long gen,string code,int slot,byte[] data,BiometricDeviceCapability cap)=>Writes++;
        public void Delete(string id,long gen,string code,int slot,BiometricDeviceCapability cap)=>throw new NotSupportedException();
    }
    private sealed class NoNotifier:IBiometricWorkerClient{public Task<bool> Notify(Guid id,string actor,CancellationToken ct)=>Task.FromResult(true);}
    private sealed class AllowStore:IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string user,CancellationToken ct=default)
        {
            var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
            return Task.FromResult<AuthorizationStateV2?>(new(new(user,true,null,1,true,false,1,true,null,null),new(DataScopeV2.All,1,null,null,new HashSet<int>()),permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
        }
    }
}
