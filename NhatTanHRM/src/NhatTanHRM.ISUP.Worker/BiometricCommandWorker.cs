using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

public sealed class BiometricCommandWorker(IOptions<IsupOptions> options,IServiceScopeFactory scopes,
    IDataProtectionProvider protection,BiometricDeviceTransport transport):BackgroundService
{
    private readonly Guid instance=Guid.NewGuid();
    private readonly Channel<BiometricPipeRequest> commands=Channel.CreateBounded<BiometricPipeRequest>(128);
    private readonly ConcurrentDictionary<Guid,byte> active=new();
    private readonly ConcurrentDictionary<Guid,DateTimeOffset> nonces=new();
    private readonly ConcurrentDictionary<int,SemaphoreSlim> devices=new();
    private readonly ConcurrentDictionary<Guid,Task> tasks=new();
    private readonly SemaphoreSlim limiter=new(8);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if(!options.Value.BiometricsEnabled)return;
        // An isolated test instance must never accept another device or share Production listener ports.
        if(options.Value.BiometricsOnly&&(options.Value.CmsPort==7660||options.Value.AlarmTcpPort==7661||options.Value.BiometricAllowedDevices.Length==0))
            throw new InvalidOperationException("Isolated biometric Worker requires separate ports and an explicit device allowlist.");
        using var exclusive=BiometricWorkerLease.Acquire(options.Value);
            await Recover(stoppingToken);
            await Task.WhenAll(Listen(stoppingToken),Consume(stoppingToken),Sweep(stoppingToken));
    }
    private async Task Listen(CancellationToken ct)
    {
        var protector=protection.CreateProtector(BiometricPipeClient.Purpose);
        while(!ct.IsCancellationRequested)
        {
            using var pipe=new NamedPipeServerStream(BiometricPipeClient.PipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.WaitForConnectionAsync(ct);
                using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromSeconds(3));
                var bytes=new byte[8192];var size=0;
                while(size<bytes.Length){var n=await pipe.ReadAsync(bytes.AsMemory(size,1),deadline.Token);if(n==0||bytes[size++]==10)break;}
                if(size==0||size==bytes.Length)continue;
                var request=JsonSerializer.Deserialize<BiometricPipeRequest>(protector.Unprotect(Encoding.UTF8.GetString(bytes,0,size).Trim()));
                if(request==null||request.OperationId==Guid.Empty||request.Nonce==Guid.Empty||Math.Abs((DateTimeOffset.UtcNow-request.IssuedAt).TotalSeconds)>30)continue;
                foreach(var nonce in nonces.Where(x=>x.Value<DateTimeOffset.UtcNow.AddMinutes(-2)).Select(x=>x.Key))nonces.TryRemove(nonce,out _);
                if(nonces.Count>2048||!nonces.TryAdd(request.Nonce,DateTimeOffset.UtcNow))continue;
                using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var valid=await LinuxScope(db.BiometricOperations.AsNoTracking(),db).AnyAsync(x=>x.Id==request.OperationId&&x.ActorUserId==request.ActorUserId,deadline.Token);
                var accepted=valid&&commands.Writer.TryWrite(request);
                using var writer=new StreamWriter(pipe,leaveOpen:true){AutoFlush=true};
                await writer.WriteLineAsync(protector.Protect(JsonSerializer.Serialize(new BiometricPipeReply(request.Nonce,accepted))).AsMemory(),deadline.Token);
            }
            catch(OperationCanceledException)when(ct.IsCancellationRequested){break;}
            catch(Exception e)when(e is IOException or OperationCanceledException or JsonException or CryptographicException or UnauthorizedAccessException)
            {/* Authentication failures and malformed clients never log raw requests or stop attendance. */}
        }
    }
    private async Task Consume(CancellationToken ct)
    {
        try
        {
            await foreach(var request in commands.Reader.ReadAllAsync(ct))
            {
                if(!active.TryAdd(request.OperationId,0))continue;
                tasks[request.OperationId]=Task.Run(async()=>
                {
                    SemaphoreSlim? gate=null;var entered=false;var limited=false;
                    try
                    {
                        using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        var op=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==request.OperationId&&x.ActorUserId==request.ActorUserId,ct);
                        if(op==null)return;
                        if(op.State is not ("Queued" or "WaitingForDevice"))return;
                        var device=await db.AttendanceDevices.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==op.DeviceId,ct);
                        if(options.Value.LinuxDeviceTrial&&(device?.IsActive!=true||!options.Value.LinuxDeviceAllowedDevices.Contains(device.IsupDeviceId,StringComparer.Ordinal)))return;
                        if(options.Value.BiometricsOnly&&!options.Value.BiometricAllowedDevices.Contains(device?.IsupDeviceId,StringComparer.Ordinal))
                        {
                            db.BiometricOperations.Attach(op);op.State="Failed";op.Message="Thiết bị chưa được kết nối đến dịch vụ thu thập hiện tại.";
                            op.LeaseDeviceId=null;op.UpdatedAt=DateTimeOffset.UtcNow;EmployeeBiometricService.Audit(db,op);await db.SaveChangesAsync(ct);return;
                        }
                        if(op.Kind is not ("Cancel" or "Discard" or "ConfirmStopped"))
                        {
                            gate=devices.GetOrAdd(op.DeviceId,_=>new(1));await gate.WaitAsync(ct);entered=true;
                            await limiter.WaitAsync(ct);limited=true;
                        }
                        if(op.AutoDispatch)
                        {
                            try{_=transport.Generation(device!.IsupDeviceId!);}
                            catch(NhatTanHRM.Services.RequestRuleException)
                            {
                                db.BiometricOperations.Attach(op);op.State="WaitingForDevice";op.NextAttemptAt=DateTimeOffset.UtcNow.AddSeconds(30);
                                op.Message="Đang chờ thiết bị kết nối lại.";EmployeeBiometricService.Audit(db,op);await db.SaveChangesAsync(ct);return;
                            }
                        }
                        if(op.State=="WaitingForDevice")
                        {db.BiometricOperations.Attach(op);op.State="Queued";await db.SaveChangesAsync(ct);db.Entry(op).State=EntityState.Detached;}
                        await scope.ServiceProvider.GetRequiredService<BiometricCommandProcessor>().Run(request.OperationId,request.ActorUserId,instance,ct);
                    }
                    catch(OperationCanceledException)when(ct.IsCancellationRequested){}
                    catch{/* Persisted operation remains available for explicit recovery, never log raw exceptions. */}
                    finally{if(entered)gate!.Release();if(limited)limiter.Release();active.TryRemove(request.OperationId,out _);}
                },CancellationToken.None);
                foreach(var completed in tasks.Where(x=>x.Value.IsCompleted).Select(x=>x.Key))tasks.TryRemove(completed,out _);
            }
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){}
    }
    private IQueryable<BiometricOperation> LinuxScope(IQueryable<BiometricOperation> query,ApplicationDbContext db) =>
        options.Value.LinuxDeviceTrial ? query.Where(op=>db.AttendanceDevices.Any(device=>device.Id==op.DeviceId&&device.IsActive&&
            options.Value.LinuxDeviceAllowedDevices.Contains(device.IsupDeviceId!))) : query;
    private async Task Recover(CancellationToken ct)
    {
        using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var query=db.BiometricOperations.Where(x=>x.State=="Running"||x.State=="WaitingForFinger"||x.State=="Saving"||x.State=="Verifying");
        query=LinuxScope(query,db);
        if(options.Value.BiometricsOnly)query=query.Where(x=>db.AttendanceDevices.Any(d=>d.Id==x.DeviceId&&options.Value.BiometricAllowedDevices.Contains(d.IsupDeviceId!)));
        var interrupted=await query.ToListAsync(ct);
        foreach(var op in interrupted)
        {
            op.State=op.Kind=="Capture"?"StopUnconfirmed":"VerificationRequired";
            op.Message="Worker đã khởi động lại. Cần đối chiếu trạng thái thiết bị; không tự động gửi lại lệnh ghi.";
            // A partially transferred identity may already have lost its old native
            // profile. Retain its encrypted sample bundle for explicit recovery.
            if(op.Kind is not ("ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser"))op.PendingEncryptedTemplate=null;
            op.UpdatedAt=DateTimeOffset.UtcNow;EmployeeBiometricService.Audit(db,op);
        }
        await db.SaveChangesAsync(ct);
    }
    private async Task Sweep(CancellationToken ct)
    {
        try
        {
            while(!ct.IsCancellationRequested)
            {
                try
                {
                using var scope=scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var query=db.BiometricOperations.Where(x=>x.ExpiresAt<DateTimeOffset.UtcNow&&(x.State=="Captured"||x.State=="Queued"));
                query=LinuxScope(query,db);
                if(options.Value.BiometricsOnly)query=query.Where(x=>db.AttendanceDevices.Any(d=>d.Id==x.DeviceId&&options.Value.BiometricAllowedDevices.Contains(d.IsupDeviceId!)));
                var expired=await query.ToListAsync(ct);
                foreach(var op in expired)
                {op.PendingEncryptedTemplate=null;op.LeaseDeviceId=null;op.State="Expired";op.Message="Mẫu chờ hoặc yêu cầu chưa bắt đầu đã hết hạn.";op.UpdatedAt=DateTimeOffset.UtcNow;EmployeeBiometricService.Audit(db,op);}
                var capabilities=await db.BiometricDeviceCapabilities.ToListAsync(ct);
                var registered=await db.AttendanceDevices.AsNoTracking().Where(d=>d.IsupDeviceId!=null).Select(d=>new{d.Id,d.IsupDeviceId}).ToDictionaryAsync(d=>d.Id,ct);
                foreach(var cap in capabilities)
                {
                    // The command owns this device's metadata until its probe/capture finishes.
                    // Do not race its RowVersion with the five-second liveness refresh.
                    if(devices.TryGetValue(cap.DeviceId,out var gate)&&gate.CurrentCount==0)continue;
                    if(!registered.TryGetValue(cap.DeviceId,out var device))continue;
                    if(options.Value.LinuxDeviceTrial&&!options.Value.LinuxDeviceAllowedDevices.Contains(device.IsupDeviceId,StringComparer.Ordinal))continue;
                    if(options.Value.BiometricsOnly&&!options.Value.BiometricAllowedDevices.Contains(device.IsupDeviceId,StringComparer.Ordinal))continue;
                    cap.Online=transport.IsProbeCurrent(device.IsupDeviceId!);
                    if(cap.Online)cap.CheckedAt=DateTimeOffset.UtcNow;
                }
                if(expired.Count>0||capabilities.Count>0)await db.SaveChangesAsync(ct);
                var automatic=db.BiometricOperations.Where(x=>x.AutoDispatch&&(x.State=="Queued"||x.State=="WaitingForDevice")&&x.NextAttemptAt<=DateTimeOffset.UtcNow);
                automatic=LinuxScope(automatic,db);
                var dispatch=new List<BiometricPipeRequest>();
                if(options.Value.BiometricsOnly)automatic=automatic.Where(x=>db.AttendanceDevices.Any(d=>d.Id==x.DeviceId&&options.Value.BiometricAllowedDevices.Contains(d.IsupDeviceId!)));
                foreach(var op in await automatic.OrderBy(x=>x.CreatedAt).Take(16).ToListAsync(ct))
                {
                    if(active.ContainsKey(op.Id))continue;
                    var template=await db.EmployeeBiometricTemplates.AsNoTracking().SingleOrDefaultAsync(x=>x.EmployeeId==op.EmployeeId&&x.FingerSlot==op.FingerSlot,ct);
                    if(op.Kind is not ("Probe" or "ReadUsers" or "SyncUser" or "Pull" or "CardRead" or "CardSync" or "CardDelete" or "ClearTestUsers" or "ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser")&&(template==null||template.IsDeleted||template.Revision!=op.ExpectedRevision||template.DeletionRequested&&op.Kind!="Delete"))
                    {
                        op.State="Superseded";op.Message="Mẫu đã thay đổi hoặc bị xóa; không gửi lại phiên bản cũ.";
                        EmployeeBiometricService.Audit(db,op);continue;
                    }
                    var sync=template==null||op.Kind is "Probe" or "ReadUsers" or "SyncUser" or "ClearTestUsers" or "ChangeEmptyUserId" or "ChangeUserId" or "InspectDeviceUser" or "ReplaceDeviceUser"||AttendanceCardNumbers.Command(op.Kind)?null:await db.BiometricDeviceSyncs.SingleOrDefaultAsync(x=>x.TemplateId==template.Id&&x.DeviceId==op.DeviceId,ct);
                    if(op.Kind=="Sync"&&sync is {State:"Synced"}&&sync.Revision==template!.Revision&&sync.VerifiedAt>=op.CreatedAt)
                    {
                        op.State="Completed";op.Message="Phiên bản này đã được đọc lại và xác nhận trên thiết bị.";
                        EmployeeBiometricService.Audit(db,op);continue;
                    }
                    var online=false;
                    if(registered.TryGetValue(op.DeviceId,out var target))
                    {try{_=transport.Generation(target.IsupDeviceId!);online=true;}catch(NhatTanHRM.Services.RequestRuleException){}}
                    op.NextAttemptAt=DateTimeOffset.UtcNow.AddSeconds(30);
                    if(!online)
                    {
                        if(op.State!="WaitingForDevice")
                        {op.State="WaitingForDevice";op.Message="Đang chờ máy kết nối lại để tự động đồng bộ.";EmployeeBiometricService.Audit(db,op);}
                        if(sync!=null&&sync.State!="Synced")sync.State="WaitingForDevice";
                        continue;
                    }
                    op.State="Queued";
                    dispatch.Add(new(op.Id,op.ActorUserId,DateTimeOffset.UtcNow,Guid.NewGuid()));
                }
                await db.SaveChangesAsync(ct);
                // Commit scheduling state before a command can load/update its
                // RowVersion. Publishing first races the native processor.
                foreach(var request in dispatch)commands.Writer.TryWrite(request);
                }
                catch(DbUpdateConcurrencyException)
                {
                    // A command/operator won the race. Re-read on the next pass; do not
                    // terminate the host that also receives attendance and synchronizes history.
                }
                await Task.Delay(TimeSpan.FromSeconds(5),ct);
            }
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){}
    }
    public override async Task StopAsync(CancellationToken ct)
    {
        await base.StopAsync(ct);
        await Task.WhenAll(tasks.Values).WaitAsync(ct);
    }
}
