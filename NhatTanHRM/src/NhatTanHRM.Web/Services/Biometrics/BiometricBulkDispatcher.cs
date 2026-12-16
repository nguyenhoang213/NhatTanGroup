using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

namespace NhatTanHRM.Services.Biometrics;

// Queues existing audited commands only. Native SDK work stays in the ISUP Worker.
public sealed class BiometricBulkCoordinator(ApplicationDbContext db,BiometricAccess access,IBiometricWorkerClient worker)
{
    public async Task Advance(Guid id,CancellationToken ct)
    {
        var parent=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.Kind=="BulkSync"&&x.State=="BatchRunning",ct);
        if(parent==null)return;
        await using var gate=await BiometricDeviceCommandLock.Acquire(db,parent.DeviceId,ct);
        parent=await db.BiometricOperations.SingleAsync(x=>x.Id==id,ct);
        if(parent.State!="BatchRunning")return;
        try{await access.RequireCompany(parent.ActorUserId,"Biometrics.Sync",ct);await access.Require(parent.ActorUserId,parent.EmployeeId,"Biometrics.Sync",parent.DeviceId,ct);}
        catch(UnauthorizedAccessException)
        {parent.State="Failed";parent.Message="Quyền đồng bộ đã thay đổi; dừng gửi lệnh mới.";EmployeeBiometricService.Audit(db,parent);await db.SaveChangesAsync(ct);return;}
        var plan=JsonSerializer.Deserialize<BiometricBulkPlan>(parent.ResultJson!)!;
        var requestIds=plan.Jobs.Select(x=>x.RequestId).ToArray();
        // Request IDs recover a child committed just before a web restart or a lost checkpoint.
        var children=await db.BiometricOperations.AsNoTracking().Where(x=>x.ActorUserId==parent.ActorUserId&&requestIds.Contains(x.ClientRequestId)).ToDictionaryAsync(x=>x.ClientRequestId,ct);
        foreach(var job in plan.Jobs)if(children.TryGetValue(job.RequestId,out var child))
        {job.OperationId=child.Id;job.State=child.State;job.Message=child.Message;}
        await ReconsiderFingerprints(db,parent.DeviceId,plan,true,ct);
        // Persist the checkpoint and release the device SQL session lock before IPC.
        // The Worker also sweeps AutoDispatch children if the Web stops before notification.
        var notifications=new DeferredNotifications();
        var service=new EmployeeBiometricService(db,access,notifications);var submitted=0;
        foreach(var job in plan.Jobs.Where(x=>x.State=="Planned"||x.State=="SkippedIdentity").ToArray())
        {
            if(submitted>=12)break;
            if(job.Kind!="SyncUser")
            {
                var identity=plan.Jobs.Single(x=>x.Kind=="SyncUser"&&x.EmployeeId==job.EmployeeId);
                if(identity.State!="Completed")
                {
                    if(!Pending(identity.State)){job.State="SkippedIdentity";job.Message="Chưa xác minh được hồ sơ trên máy; giữ nguyên mẫu và ID để đối chiếu.";}
                    continue;
                }
            }
            try
            {
                if(!await db.Employees.AsNoTracking().AnyAsync(x=>x.EmployeeID==job.EmployeeId&&x.isActive,ct))throw new RequestRuleException("Nhân viên đã ngừng hoạt động; không gửi dữ liệu.");
                var op=job.Kind=="CardSync"?await service.CardCommand(parent.ActorUserId,"CardSync",new(){EmployeeId=job.EmployeeId,DeviceId=parent.DeviceId,CardId=job.CardId,ExpectedRevision=job.Revision,ClientRequestId=job.RequestId},ct):
                    await service.Create(parent.ActorUserId,job.Kind,new(){EmployeeId=job.EmployeeId,DeviceId=parent.DeviceId,FingerSlot=job.Slot,ExpectedRevision=job.Revision,ClientRequestId=job.RequestId,ConfirmOverwrite=job.ConfirmOverwrite},ct);
                job.OperationId=op.Id;job.State=op.State;job.Message=op.Message;
            }
            catch(Exception error)when(error is RequestRuleException or UnauthorizedAccessException or DbUpdateException)
            {job.State="SubmitFailed";job.Message=error is RequestRuleException rule?rule.Message:error is UnauthorizedAccessException?"Không còn quyền hoặc ngoài phạm vi.":"Dữ liệu vừa thay đổi; dừng dòng này để đối chiếu.";}
            submitted++;db.ChangeTracker.Clear();
        }
        db.ChangeTracker.Clear();parent=await db.BiometricOperations.SingleAsync(x=>x.Id==id,ct);
        if(parent.State!="BatchRunning")return;
        parent.ResultJson=JsonSerializer.Serialize(plan);parent.UpdatedAt=DateTimeOffset.UtcNow;
        var done=!plan.Jobs.Any(x=>Pending(x.State));
        if(done)
        {
            var problems=plan.Jobs.Any(x=>x.State is not ("Completed" or "SkippedIncompatible"));
            parent.State=problems?"Partial":"Completed";
            parent.Message=problems?"Đã xử lý đợt đồng bộ; có hồ sơ hoặc mẫu cần đối chiếu.":"Đã xác nhận các dữ liệu hỗ trợ trên máy; xem phần không tương thích nếu có.";
            EmployeeBiometricService.Audit(db,parent);
        }
        await db.SaveChangesAsync(ct);
        await gate.DisposeAsync();
        foreach(var childId in notifications.Ids)await worker.Notify(childId,parent.ActorUserId,ct);
    }
    private sealed class DeferredNotifications:IBiometricWorkerClient
    {
        public HashSet<Guid> Ids {get;}=[];
        public Task<bool> Notify(Guid id,string actor,CancellationToken ct){Ids.Add(id);return Task.FromResult(true);}
    }
    public static bool Pending(string state)=>state is "Planned" or "Queued" or "Running" or "WaitingForDevice" or "Saving" or "Verifying";
    public static async Task<int> ReconsiderFingerprints(ApplicationDbContext db,int deviceId,BiometricBulkPlan plan,bool apply,CancellationToken ct)
    {
        var skipped=plan.Jobs.Where(x=>x.Kind=="Sync"&&x.Slot>0&&x.State=="SkippedIncompatible").ToArray();
        if(skipped.Length==0)return 0;
        var cap=await db.BiometricDeviceCapabilities.AsNoTracking().SingleOrDefaultAsync(x=>x.DeviceId==deviceId,ct);
        if(cap==null)return 0;
        var people=skipped.Select(x=>x.EmployeeId).Distinct().ToArray();
        var samples=await db.EmployeeBiometricTemplates.AsNoTracking().Where(x=>people.Contains(x.EmployeeId)&&x.FingerSlot>0&&!x.IsDeleted&&!x.DeletionRequested)
            .Select(x=>new{x.EmployeeId,x.FingerSlot,x.Revision,x.DataFormat,x.CompatibilityKey}).ToArrayAsync(ct);
        var count=0;
        foreach(var job in skipped)
        {
            var sample=samples.SingleOrDefault(x=>x.EmployeeId==job.EmployeeId&&x.FingerSlot==job.Slot);
            if(sample==null||!BiometricCompatibility.Allows(new(){FingerSlot=sample.FingerSlot,DataFormat=sample.DataFormat,CompatibilityKey=sample.CompatibilityKey},cap))continue;
            count++;
            if(apply)
            {
                job.State=sample.Revision==job.Revision?"Planned":"SubmitFailed";
                job.Message=sample.Revision==job.Revision?"":"Mẫu đã thay đổi revision; cần đối chiếu trước khi đồng bộ lại.";
            }
        }
        return count;
    }
}

public sealed class BiometricBulkDispatcher(IServiceScopeFactory scopes,ILogger<BiometricBulkDispatcher> logger,string[]? allowedDeviceIds=null):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            try
            {
                Guid[] ids;
                using(var scope=scopes.CreateScope())
                {
                    var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var queue=db.BiometricOperations.AsNoTracking().Where(x=>x.Kind=="BulkSync"&&x.State=="BatchRunning");
                    if(allowedDeviceIds!=null)queue=queue.Where(op=>db.AttendanceDevices.Any(device=>device.Id==op.DeviceId&&device.IsActive&&device.IsRegistered&&allowedDeviceIds.Contains(device.IsupDeviceId!)));
                    ids=await queue.OrderBy(x=>x.UpdatedAt).Take(16).Select(x=>x.Id).ToArrayAsync(ct);
                }
                foreach(var id in ids)
                {
                    try{using var scope=scopes.CreateScope();await scope.ServiceProvider.GetRequiredService<BiometricBulkCoordinator>().Advance(id,ct);}
                    catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
                    catch(Exception error){logger.LogWarning("Chưa cập nhật được đợt đồng bộ {BatchId}; sẽ đọc lại. Loại lỗi {ErrorType}",id,error.GetType().Name);}
                }
            }
            catch(OperationCanceledException)when(ct.IsCancellationRequested){break;}
            catch(Exception error){logger.LogWarning("Chưa đọc được hàng đợi đồng bộ; sẽ thử lại. Loại lỗi {ErrorType}",error.GetType().Name);}
            await Task.Delay(TimeSpan.FromSeconds(5),ct);
        }
    }
}
