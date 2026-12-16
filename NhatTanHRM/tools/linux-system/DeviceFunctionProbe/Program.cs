using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

// Explicit diagnostic commands use existing business authorization, audit and IPC.
// No template/image/card payload is printed; no deletion or overwrite command exists here.
if(!OperatingSystem.IsLinux()||args.Length<2)throw new ArgumentException("Linux only: Device ID, Probe/ReadUsers/CardRead/Capture/Discard, optional finger slot/capture operation ID.");
var kind=args[1];
if(kind is not ("Probe" or "ReadUsers" or "CardRead" or "Capture" or "Save" or "Discard" or "ConfirmStopped" or "ConfirmName"))throw new ArgumentException("Unsupported diagnostic command.");
var config=new ConfigurationBuilder().AddEnvironmentVariables().Build();
var http=new HttpContextAccessor{HttpContext=new DefaultHttpContext()};
await using var db=new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(config.GetConnectionString("DefaultConnection")).Options,http);
var device=await db.AttendanceDevices.AsNoTracking().SingleAsync(x=>x.IsupDeviceId==args[0]&&x.IsActive&&x.IsRegistered);
var allow=config.GetSection("Isup:LinuxDeviceAllowedDevices").Get<string[]>()??[];
if(!allow.Contains(args[0],StringComparer.Ordinal))throw new InvalidOperationException("Device outside the active Linux trial.");
var actor=await db.BiometricOperations.AsNoTracking().Where(x=>x.DeviceId==device.Id&&x.Kind=="BulkSync").OrderByDescending(x=>x.CreatedAt).Select(x=>x.ActorUserId).FirstOrDefaultAsync()
    ?? await db.BiometricOperations.AsNoTracking().Where(x=>x.Kind=="BulkSync"&&db.AttendanceDevices.Any(d=>d.Id==x.DeviceId&&d.IsActive&&d.IsRegistered)).OrderByDescending(x=>x.CreatedAt).Select(x=>x.ActorUserId).FirstAsync();
var now=DateTimeOffset.UtcNow;
var employee=await db.AttendanceEmployeeMappings.AsNoTracking().Where(x=>x.DeviceEmployeeCode=="6"&&x.IsActive&&x.EffectiveFrom<=now&&(x.EffectiveTo==null||x.EffectiveTo>now)).Select(x=>x.EmployeeId).SingleAsync();
http.HttpContext.User=new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier,actor)],"AuthorizedDeviceDiagnostic"));
var services=new ServiceCollection();services.AddLogging();IsupSecretProtection.AddSharedKeyRing(services,config);
using var provider=services.BuildServiceProvider();
var service=new EmployeeBiometricService(db,new BiometricAccess(db),new BiometricPipeClient(provider.GetRequiredService<IDataProtectionProvider>()));
if(kind=="ReadUsers")await new BiometricAccess(db).RequireCompany(actor,"Biometrics.Sync",default);
var slot=args.Length>2?int.Parse(args[2]):1;
var revision=await db.EmployeeBiometricTemplates.AsNoTracking().Where(x=>x.EmployeeId==employee&&x.FingerSlot==slot&&!x.IsDeleted).Select(x=>x.Revision).SingleOrDefaultAsync();
var form=new BiometricCommandForm{EmployeeId=employee,DeviceId=device.Id,FingerSlot=slot,ExpectedRevision=revision,ClientRequestId=Guid.NewGuid(),TimeoutSeconds=30,
    CaptureOperationId=args.Length>3?Guid.Parse(args[3]):null,ConfirmOverwrite=kind is "ConfirmName" or "ConfirmStopped"};
if(kind=="ConfirmName")kind="SyncUser";
using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(75));
try
{
    var operation=await service.Create(actor,kind,form,deadline.Token);
    Console.WriteLine(JsonSerializer.Serialize(operation));
    while(operation.Busy)
    {
        await Task.Delay(1000,deadline.Token);db.ChangeTracker.Clear();
        var next=await service.Status(actor,employee,operation.Id,deadline.Token);
        if(next.State!=operation.State)Console.WriteLine(JsonSerializer.Serialize(next));
        operation=next;
    }
    Environment.ExitCode=operation.State is "Completed" or "Captured" or "Discarded"?0:2;
}
catch(Exception error) when(error is RequestRuleException or UnauthorizedAccessException or DbUpdateConcurrencyException or OperationCanceledException)
{
    Console.WriteLine(JsonSerializer.Serialize(new{State="DiagnosticStopped",Error=error.GetType().Name,Message=error is RequestRuleException?error.Message:"Kiểm tra đã dừng; đối chiếu quyền, phiên thu và trạng thái yêu cầu."}));Environment.ExitCode=3;
}
