// Disposable browser fixture. Only synthetic data and EF InMemory. Never reads a connection string,
// starts ISUP/SDK, shares Production cookies or writes HRM_DB.
using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.Biometrics;

var builder=WebApplication.CreateBuilder(args);
var previewUrl=builder.Configuration["urls"]??"http://localhost:5084";
if(!Uri.TryCreate(previewUrl,UriKind.Absolute,out var previewUri)||!previewUri.IsLoopback)throw new InvalidOperationException("RAM preview must stay on localhost.");
builder.WebHost.UseUrls(previewUrl);
builder.Logging.ClearProviders();
var memory="biometric-browser-"+Guid.NewGuid();
builder.Services.AddDbContext<ApplicationDbContext>(o=>o.UseInMemoryDatabase(memory));
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
builder.Services.AddAuthentication("FixtureOnly").AddScheme<AuthenticationSchemeOptions,FixtureAuthentication>("FixtureOnly",_=>{});
builder.Services.AddAuthorization();
builder.Services.AddControllersWithViews().AddApplicationPart(typeof(NhatTanHRM.Controllers.EmployeeBiometricsController).Assembly);
builder.Services.AddSingleton<IAuthorizationStoreV2,FixtureAuthorization>();
builder.Services.AddScoped<AuthorizationEngineV2>();
builder.Services.AddScoped<PermissionService>(sp=>new(sp.GetRequiredService<ApplicationDbContext>(),sp.GetRequiredService<IHttpContextAccessor>(),null!,sp.GetRequiredService<AuthorizationEngineV2>()));
builder.Services.AddScoped<BiometricAccess>();builder.Services.AddScoped<EmployeeBiometricService>();
builder.Services.AddScoped<BiometricAutoSync>();
builder.Services.AddScoped<BiometricBulkCoordinator>();
builder.Services.AddHostedService<BiometricBulkDispatcher>();
builder.Services.AddScoped<BiometricCommandProcessor>();builder.Services.AddSingleton<BiometricTemplateProtector>();
builder.Services.AddSingleton<IBiometricDeviceTransport,FixtureDevice>();builder.Services.AddSingleton<IBiometricWorkerClient,FixtureNotifier>();
builder.Services.AddHostedService<FixtureAutomaticSync>();
var app=builder.Build();
var repo=FindRepo();app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(Path.Combine(repo,"src", "NhatTanHRM.Web","wwwroot"))});
app.Use(async(context,next)=>{
    var db=context.RequestServices.GetRequiredService<ApplicationDbContext>();
    foreach(var cap in await db.BiometricDeviceCapabilities.Where(x=>x.Online).ToListAsync())cap.CheckedAt=DateTimeOffset.UtcNow;
    await db.SaveChangesAsync();await next(context);
});
app.UseAuthentication();app.UseAuthorization();app.MapControllers();app.MapControllerRoute("fixture-default","{controller}/{action}/{id?}");
app.MapGet("/",()=>Results.Content("""
<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Kiểm thử RAM sinh trắc học</title>
<link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css"><link rel="stylesheet" href="https://cdn.jsdelivr.net/npm/bootstrap-icons@1.11.3/font/bootstrap-icons.min.css"><link rel="stylesheet" href="/css/employee-biometrics.css"><style>body{font:13px Arial;background:#f5f7fb}main{max-width:1100px;margin:20px auto;padding:20px;background:white;border-radius:12px}.nav-link{color:#555}.nav-link.active{color:#dc2626!important}.btn-danger{background:#dc2626}</style></head>
<body><div class="alert alert-warning mb-0">KIỂM THỬ RAM — DỮ LIỆU MÔ PHỎNG, KHÔNG KẾT NỐI DATABASE HOẶC THIẾT BỊ</div><main id="fixture"></main>
<script src="/lib/bootstrap/dist/js/bootstrap.bundle.min.js"></script><script src="/js/ui-lifecycle.js"></script><script src="/js/employee-biometrics.js"></script><script src="/js/employee-cards.js"></script><script>fetch('/Fixture/Profile').then(r=>r.text()).then(html=>{document.getElementById('fixture').innerHTML=html;AppForms.mount(document.getElementById('fixture'));});</script></body></html>
""","text/html"));
app.MapGet("/import",(HttpContext context)=>Results.Content("""
<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Kiểm thử RAM lấy từ máy</title><link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css"></head><body><p>KIỂM THỬ RAM — KHÔNG SQL / SDK / MÁY THẬT</p><main class="container py-3" id="fixture"></main><script>
fetch('/Fixture/Import'+location.search).then(r=>r.text()).then(html=>{document.getElementById('fixture').innerHTML=html;const script=document.createElement('script');script.src='/js/biometric-import.js';document.body.append(script);});
</script></body></html>
""","text/html"));
app.MapGet("/bulk",()=>Results.Content("""
<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Kiểm thử RAM đồng bộ xuống máy</title><link rel="stylesheet" href="/lib/bootstrap/dist/css/bootstrap.min.css"></head><body style="font-family:Arial;background:#f5f7fb"><p>KIỂM THỬ RAM — KHÔNG SQL / SDK / MÁY THẬT</p><main class="container py-3" id="fixture"></main><script>
fetch('/Fixture/Bulk'+location.search).then(r=>r.text()).then(html=>{document.getElementById('fixture').innerHTML=html;const script=document.createElement('script');script.src='/js/biometric-bulk.js';document.body.append(script);});
</script></body></html>
""","text/html"));
using(var scope=app.Services.CreateScope())
{
    var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Branches.AddRange(new Branch{BranchId=1,BranchCode="SYN1",BranchName="Chi nhánh mô phỏng 1",SortOrder=1},new Branch{BranchId=2,BranchCode="SYN2",BranchName="Chi nhánh mô phỏng 2",SortOrder=2});
    db.Employees.Add(new(){EmployeeID=42,EmployeeCode="TEST-RAM",FirstName="mô phỏng",LastName="Nhân viên",BranchID=1,DepartmentID=2,isActive=true});
    db.AttendanceEmployeeMappings.Add(new(){EmployeeId=42,DeviceEmployeeCode="42",IsActive=true,EffectiveFrom=DateTimeOffset.UtcNow.AddDays(-1)});
    for(var id=1;id<=3;id++)
    {
        db.AttendanceDevices.Add(new(){Id=id,Name="Máy mô phỏng "+id,Model="SYNTHETIC",FirmwareVersion="fixture",IpAddress="127.0.0.1",BranchId=id==2?2:1,IsupDeviceId="SYNTHETIC"+id,IsupOnline=id!=3,IsupLastSeenAt=DateTimeOffset.UtcNow});
        db.BiometricDeviceCapabilities.Add(new(){DeviceId=id,Online=id!=3,Model="SYNTHETIC",Firmware="fixture",CaptureSupported=true,EnrollmentSupported=true,DeleteSupported=true,OverwriteSupported=true,FaceCaptureSupported=id==2,FaceEnrollmentSupported=id==2,FaceDeleteSupported=id==2,FaceModelSupported=id==2,EnrollmentMode="Setup",CompatibilityKey="SYNTHETIC/fixture",FingerMin=1,FingerMax=10,CheckedAt=DateTimeOffset.UtcNow,Message="Khả năng mô phỏng dùng riêng cho kiểm thử trình duyệt."});
    }
    await db.SaveChangesAsync();
    if(builder.Configuration.GetValue<bool>("FixtureBulkConflict"))
    {
        db.EmployeeBiometricTemplates.Add(new(){EmployeeId=42,FingerSlot=1,Revision=1,SourceDeviceId=1,TemplateBytes=4,CompatibilityKey="SYNTHETIC/fixture",EncryptedTemplate=scope.ServiceProvider.GetRequiredService<BiometricTemplateProtector>().Protect(42,1,[1,2,3,4])});
        await db.SaveChangesAsync();
        ((FixtureDevice)scope.ServiceProvider.GetRequiredService<IBiometricDeviceTransport>()).SeedBulkConflict();
    }
    if(builder.Configuration.GetValue<bool>("FixtureImportSeed"))
        ((FixtureDevice)scope.ServiceProvider.GetRequiredService<IBiometricDeviceTransport>()).SeedImport();
}
await app.RunAsync();
static string FindRepo(){var path=Directory.GetCurrentDirectory();while(path!=null){if(File.Exists(Path.Combine(path,"NhatTanHRM.slnx")))return path;path=Directory.GetParent(path)?.FullName;}throw new Exception("Repository not found.");}

public sealed class FixtureProfileController(ApplicationDbContext db):Controller
{
    [HttpGet("/Fixture/Profile")]public async Task<IActionResult> Profile()=>PartialView("~/Views/Employee/Details.cshtml",await db.Employees.Include(e=>e.Branch).SingleAsync(e=>e.EmployeeID==42));
    [HttpGet("/Fixture/Import")]public async Task<IActionResult> Import([FromServices] EmployeeBiometricService service,int? employeeId,int? deviceId,CancellationToken ct)
        =>PartialView("~/Views/EmployeeBiometrics/Import.cshtml",await service.ImportPage("fixture-user",employeeId,deviceId,ct));
    [HttpGet("/Fixture/Bulk")]public async Task<IActionResult> Bulk([FromServices] EmployeeBiometricService service,int deviceId,CancellationToken ct)
        =>PartialView("~/Views/EmployeeBiometrics/BulkSync.cshtml",await service.BulkPage("fixture-user",deviceId,ct));
}
public sealed class FixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder)
    :AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()=>Task.FromResult(AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,"fixture-user"),new Claim(ClaimTypes.Name,"Fixture only")},Scheme.Name)),Scheme.Name)));
}
public sealed class FixtureAuthorization:IAuthorizationStoreV2
{
    public Task<AuthorizationStateV2?> LoadAsync(string user,CancellationToken ct=default)
    {
        var permissions=PermissionCatalogV2.All.ToDictionary(p=>p.Code,p=>new PermissionStateV2(p.Code,p.Category,true,false,p.Dependencies));
        return Task.FromResult<AuthorizationStateV2?>(user!="fixture-user"?null:new(new(user,true,null,1,true,false,42,true,1,2),new(DataScopeV2.All,42,1,2,new HashSet<int>()),permissions,permissions.Keys.ToHashSet(),new HashSet<string>(),new Dictionary<string,OverrideEffectV2>(),1));
    }
}
public sealed class FixtureNotifier(IServiceScopeFactory scopes):IBiometricWorkerClient
{
    private readonly ConcurrentDictionary<Guid,byte> active=new();
    private readonly ConcurrentDictionary<int,SemaphoreSlim> gates=new();
    public Task<bool> Notify(Guid id,string actor,CancellationToken ct)
    {
        if(!active.TryAdd(id,0))return Task.FromResult(true);
        _=Task.Run(async()=>{
            SemaphoreSlim? gate=null;
            try{
                using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();var op=await db.BiometricOperations.SingleAsync(x=>x.Id==id);
                gate=gates.GetOrAdd(op.DeviceId,_=>new(1));await gate.WaitAsync();
                await scope.ServiceProvider.GetRequiredService<BiometricCommandProcessor>().Run(id,actor,Guid.NewGuid(),CancellationToken.None);
            }finally{gate?.Release();active.TryRemove(id,out _);}
        });
        return Task.FromResult(true);
    }
}
public sealed class FixtureAutomaticSync(IServiceScopeFactory scopes,IBiometricWorkerClient notifier):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            using(var scope=scopes.CreateScope())
            {
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                foreach(var op in await db.BiometricOperations.Where(x=>x.AutoDispatch&&x.State=="Queued").ToListAsync(ct))
                {
                    if(op.DeviceId==3)
                    {
                        op.State="WaitingForDevice";op.Message="Máy mô phỏng đang offline; chờ kết nối.";
                        if(op.Kind is not ("SyncUser" or "Pull"))foreach(var sync in await db.BiometricDeviceSyncs.Where(x=>x.DeviceId==3&&x.Fingerprint.EmployeeId==op.EmployeeId&&x.Fingerprint.FingerSlot==op.FingerSlot).ToListAsync(ct))
                        {sync.State="WaitingForDevice";sync.Message=op.Message;}
                        continue;
                    }
                    await notifier.Notify(op.Id,op.ActorUserId,ct);
                }
                await db.SaveChangesAsync(ct);
            }
            await Task.Delay(400,ct);
        }
    }
}
public sealed class FixtureDevice:IBiometricDeviceTransport
{
    private readonly ConcurrentDictionary<(string,string),string> cards=new();
    public IReadOnlyList<DeviceAttendanceCard> ReadCards(string d,long gen,string code)=>cards.Where(x=>x.Key.Item1==d&&x.Value==code).Select(x=>new DeviceAttendanceCard(x.Key.Item2,x.Value)).ToArray();
    public DeviceAttendanceCard? ReadCard(string d,long gen,string number)=>cards.TryGetValue((d,number),out var owner)?new(number,owner):null;
    public void CreateCard(string d,long gen,string code,string number){if(!cards.TryAdd((d,number),code))throw new RequestRuleException("Thẻ đã có trên máy mô phỏng.");}
    public void DeleteCard(string d,long gen,string code,string number){if(cards.GetValueOrDefault((d,number))!=code)throw new RequestRuleException("Sai chủ thẻ trên máy mô phỏng.");cards.TryRemove((d,number),out _);}
    private readonly ConcurrentDictionary<(string,string,int),byte[]> samples=new();
    private readonly ConcurrentDictionary<(string,string),string> users=new();
    public void SeedBulkConflict(){users[("SYNTHETIC1","42")]="Nhân viên mô phỏng";samples[("SYNTHETIC1","42",1)]=[9,9,9,9];}
    public long Generation(string device)=>device=="SYNTHETIC3"?throw new RequestRuleException("Thiết bị mô phỏng offline."):1;
    public BiometricDeviceCapability Probe(string device,long gen)=>new(){Online=true,Model="SYNTHETIC",Firmware="fixture",CaptureSupported=true,EnrollmentSupported=true,DeleteSupported=true,OverwriteSupported=true,FaceCaptureSupported=device=="SYNTHETIC2",FaceEnrollmentSupported=device=="SYNTHETIC2",FaceDeleteSupported=device=="SYNTHETIC2",FaceModelSupported=device=="SYNTHETIC2",EnrollmentMode="Setup",CompatibilityKey="SYNTHETIC/fixture",FingerMin=1,FingerMax=10,CheckedAt=DateTimeOffset.UtcNow,Message="Thiết bị mô phỏng cho kiểm thử RAM."};
    public bool UserExists(string d,long gen,string code)=>users.ContainsKey((d,code));
    public DeviceUser? ReadUser(string d,long gen,string code)=>users.TryGetValue((d,code),out var name)?new(code,name):null;
    public IReadOnlyList<DeviceUser> ListUsers(string d,long gen)=>users.Where(x=>x.Key.Item1==d).Select(x=>new DeviceUser(x.Key.Item2,x.Value)).ToArray();
    public CapturedBiometricTemplate? Read(string d,long gen,string code,int slot)=>samples.TryGetValue((d,code,slot),out var data)?new(data.ToArray(),null,slot==0?(FacePayload.IsJpeg(data)?"FaceJpeg":"FaceModel"):"Fingerprint"):null;
    public void SeedImport()
    {
        cards[("SYNTHETIC1","00012345")]="42";
        cards[("SYNTHETIC2","00099999")]="99";
        users[("SYNTHETIC1","42")]="TEST-RAM NHAN VIEN MO PHONG";
        users[("SYNTHETIC1","43")]="Pham Thi Lan";
        samples[("SYNTHETIC1","42",1)]=[1,2,3,4];samples[("SYNTHETIC1","43",2)]=[4,3,2,1];
        users[("SYNTHETIC2","42")]="TEST-RAM NHAN VIEN MO PHONG";
        samples[("SYNTHETIC2","42",0)]=[5,6,7,8];
    }
    public void EnsureUser(string d,long gen,string code,string name)=>users.TryAdd((d,code),name);
    public CapturedBiometricTemplate Capture(string d,long gen,int slot,int timeout,Action<int>? progress=null){Thread.Sleep(750);return new(new byte[]{(byte)slot,2,3,4},82,slot==0?"FaceModel":"Fingerprint");}
    public (bool Exists,bool Matches) Inspect(string d,long gen,string code,int slot,byte[]? expected)=>samples.TryGetValue((d,code,slot),out var data)?(true,expected!=null&&data.SequenceEqual(expected)):(false,false);
    public void Write(string d,long gen,string code,int slot,byte[] template,BiometricDeviceCapability cap)=>samples[(d,code,slot)]=template.ToArray();
    public void Delete(string d,long gen,string code,int slot,BiometricDeviceCapability cap)=>samples.TryRemove((d,code,slot),out _);
}
