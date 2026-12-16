using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class EmployeeBiometricService
{
    // Accept a completed historical checkpoint without dispatching any commands.
    // Every submitted row must match its persisted operation, never trust file status.
    public async Task<Guid> AdoptBulkHistory(string actor,int deviceId,Guid requestId,BiometricBulkPlan plan,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        if(requestId==Guid.Empty||plan.Jobs.Count==0||plan.Jobs.Select(x=>x.RequestId).Distinct().Count()!=plan.Jobs.Count)
            throw new RequestRuleException("Checkpoint thiếu hoặc trùng mã yêu cầu.");
        var people=plan.Jobs.Where(x=>x.Kind=="SyncUser").Select(x=>x.EmployeeId).ToArray();
        if(people.Length==0||people.Distinct().Count()!=people.Length||plan.Jobs.Any(x=>!people.Contains(x.EmployeeId)))
            throw new RequestRuleException("Checkpoint thiếu hoặc trùng hồ sơ nhân viên.");
        await access.Require(actor,people[0],"Biometrics.Sync",deviceId,ct);
        await using var gate=await BiometricDeviceCommandLock.Acquire(db,deviceId,ct);
        var prior=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==requestId,ct);
        if(prior!=null)
        {
            if(prior.Kind!="BulkSync"||prior.DeviceId!=deviceId)throw new RequestRuleException("Mã yêu cầu đã dùng cho thao tác khác.");
            return prior.Id;
        }
        if(await db.BiometricOperations.AnyAsync(x=>x.Kind=="BulkSync"&&x.DeviceId==deviceId&&x.State=="BatchRunning",ct))
            throw new RequestRuleException("Máy đang có đợt đồng bộ chạy; chưa tiếp nhận checkpoint.");
        var requests=plan.Jobs.Select(x=>x.RequestId).ToArray();
        var children=await db.BiometricOperations.AsNoTracking().Where(x=>x.ActorUserId==actor&&requests.Contains(x.ClientRequestId)).ToDictionaryAsync(x=>x.ClientRequestId,ct);
        foreach(var job in plan.Jobs)
        {
            await access.Require(actor,job.EmployeeId,"Biometrics.Sync",deviceId,ct);
            if(job.Kind is not ("SyncUser" or "Sync" or "CardSync"))throw new RequestRuleException("Checkpoint có loại lệnh không hợp lệ.");
            if(!children.TryGetValue(job.RequestId,out var child))
            {
                if(job.State!="SkippedIncompatible"||job.Kind!="Sync"||job.OperationId!=null)
                    throw new RequestRuleException("Checkpoint có dòng chưa đối chiếu được với lệnh đã lưu.");
                continue;
            }
            if(child.DeviceId!=deviceId||child.EmployeeId!=job.EmployeeId||child.Kind!=job.Kind||
                job.OperationId!=child.Id||child.FingerSlot!=job.Slot||child.CardId!=job.CardId||
                job.Kind!="SyncUser"&&child.ExpectedRevision!=job.Revision||BiometricBulkCoordinator.Pending(child.State))
                throw new RequestRuleException("Checkpoint khác lệnh đã lưu hoặc vẫn đang xử lý.");
            job.State=child.State;job.Message=child.Message;
        }
        var problems=plan.Jobs.Any(x=>x.State is not ("Completed" or "SkippedIncompatible"));
        var parent=new BiometricOperation{ActorUserId=actor,ClientRequestId=requestId,EmployeeId=people[0],DeviceId=deviceId,Kind="BulkSync",
            State=problems?"Partial":"Completed",ExpiresAt=DateTimeOffset.MaxValue,ResultJson=JsonSerializer.Serialize(plan),
            Message="Đã tiếp nhận kết quả đợt cũ; không gửi lại hồ sơ hoặc mẫu. Các mục lỗi cần đối chiếu trước khi thử lại."};
        db.BiometricOperations.Add(parent);Audit(db,parent);await db.SaveChangesAsync(ct);return parent.Id;
    }

    public async Task<BiometricBulkPage> BulkPage(string actor,int deviceId,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        var employee=await db.Employees.AsNoTracking().Where(x=>x.isActive).OrderBy(x=>x.EmployeeID).Select(x=>(int?)x.EmployeeID).FirstOrDefaultAsync(ct)
            ??throw new RequestRuleException("Chưa có nhân viên đang hoạt động để đồng bộ.");
        var devices=await Devices(actor,employee,ct);
        if(deviceId!=0&&!devices.Any(x=>x.Id==deviceId&&x.CanSync))throw new UnauthorizedAccessException();
        var recent=await db.BiometricOperations.AsNoTracking().Where(x=>x.ActorUserId==actor&&x.Kind=="BulkSync"&&(deviceId==0||x.DeviceId==deviceId)).OrderByDescending(x=>x.CreatedAt).Take(100).Select(x=>new{x.Id,x.DeviceId}).ToArrayAsync(ct);
        var active=recent.GroupBy(x=>x.DeviceId).Select(x=>x.First().Id).ToArray();
        return new(deviceId,await db.Employees.CountAsync(x=>x.isActive,ct),
            await db.EmployeeBiometricTemplates.CountAsync(x=>!x.IsDeleted&&!x.DeletionRequested&&x.FingerSlot>0&&db.Employees.Any(e=>e.EmployeeID==x.EmployeeId&&e.isActive),ct),
            await db.EmployeeBiometricTemplates.CountAsync(x=>!x.IsDeleted&&!x.DeletionRequested&&x.FingerSlot==0&&db.Employees.Any(e=>e.EmployeeID==x.EmployeeId&&e.isActive),ct),
            await db.EmployeeAttendanceCards.CountAsync(x=>!x.IsDeleted&&!x.DeletionRequested&&db.Employees.Any(e=>e.EmployeeID==x.EmployeeId&&e.isActive),ct),devices,active);
    }

    public async Task<object> StartBulk(string actor,BiometricBulkForm form,CancellationToken ct)
    {
        if(form.ClientRequestId==Guid.Empty||form.DeviceId<0)throw new RequestRuleException("Thiếu mã yêu cầu hoặc máy đồng bộ không hợp lệ.");
        var page=await BulkPage(actor,form.DeviceId,ct);
        if(!page.Devices.Any(x=>x.CanSync))throw new RequestRuleException("Chưa có máy đang hoạt động được phép đồng bộ.");
        var result=new List<Guid>();
        foreach(var device in page.Devices.Where(x=>x.CanSync&&(form.DeviceId==0||x.Id==form.DeviceId)))
        {
            await using var gate=await BiometricDeviceCommandLock.Acquire(db,device.Id,ct);
            if(!await db.AttendanceDevices.AsNoTracking().AnyAsync(d=>d.Id==device.Id&&d.IsActive&&d.IsRegistered,ct))continue;
            var requestId=ImportRequestId(form.ClientRequestId,device.Id);
            var existing=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==requestId,ct);
            if(existing!=null)
            {
                var old=existing.Kind=="BulkSync"?JsonSerializer.Deserialize<BiometricBulkPlan>(existing.ResultJson??"null"):null;
                if(existing.DeviceId!=device.Id||old==null||old.Fingerprints!=form.Fingerprints||old.Face!=form.Face||old.Cards!=form.Cards)throw new RequestRuleException("Mã yêu cầu đã được dùng cho nội dung khác.");
                result.Add(existing.Id);continue;
            }
            var running=await db.BiometricOperations.AsNoTracking().FirstOrDefaultAsync(x=>x.Kind=="BulkSync"&&x.DeviceId==device.Id&&x.State=="BatchRunning",ct);
            if(running!=null)
            {
                if(running.ActorUserId!=actor)throw new RequestRuleException("Máy đang có đợt đồng bộ của người khác. Chờ hoàn tất trước khi tạo đợt mới.");
                var runningPlan=JsonSerializer.Deserialize<BiometricBulkPlan>(running.ResultJson!)!;
                if(runningPlan.Fingerprints!=form.Fingerprints||runningPlan.Face!=form.Face||runningPlan.Cards!=form.Cards)
                    throw new RequestRuleException("Máy đang đồng bộ với lựa chọn dữ liệu khác. Xem đợt đang chạy hoặc chờ hoàn tất trước khi đổi lựa chọn.");
                result.Add(running.Id);continue;
            }
            var people=await db.Employees.AsNoTracking().Where(x=>x.isActive).OrderBy(x=>x.EmployeeCode).Select(x=>x.EmployeeID).ToArrayAsync(ct);
            if(people.Length==0)throw new RequestRuleException("Không còn nhân viên đang hoạt động để đồng bộ.");
            var plan=new BiometricBulkPlan{Fingerprints=form.Fingerprints,Face=form.Face,Cards=form.Cards};
            foreach(var person in people)plan.Jobs.Add(new(){EmployeeId=person});
            var cap=await db.BiometricDeviceCapabilities.AsNoTracking().SingleOrDefaultAsync(x=>x.DeviceId==device.Id,ct);
            var samples=await db.EmployeeBiometricTemplates.AsNoTracking().Where(x=>people.Contains(x.EmployeeId)&&!x.IsDeleted&&!x.DeletionRequested&&((form.Fingerprints&&x.FingerSlot>0)||(form.Face&&x.FingerSlot==0)))
                .Select(x=>new{x.EmployeeId,x.FingerSlot,x.Revision,x.DataFormat,x.CompatibilityKey}).ToArrayAsync(ct);
            foreach(var sample in samples)
            {
                var compatible=cap==null||BiometricCompatibility.Allows(new(){FingerSlot=sample.FingerSlot,DataFormat=sample.DataFormat,CompatibilityKey=sample.CompatibilityKey},cap);
                plan.Jobs.Add(new(){EmployeeId=sample.EmployeeId,Kind="Sync",Slot=sample.FingerSlot,Revision=sample.Revision,
                    State=compatible?"Planned":"SkippedIncompatible",Message=compatible?"":"Máy không hỗ trợ hoặc mẫu chưa tương thích với dòng máy này; không ép ghi."});
            }
            if(form.Cards)foreach(var card in await db.EmployeeAttendanceCards.AsNoTracking().Where(x=>people.Contains(x.EmployeeId)&&!x.IsDeleted&&!x.DeletionRequested).Select(x=>new{x.Id,x.EmployeeId,x.Revision}).ToArrayAsync(ct))
                plan.Jobs.Add(new(){EmployeeId=card.EmployeeId,Kind="CardSync",CardId=card.Id,Revision=card.Revision});
            var parent=new BiometricOperation{Kind="BulkSync",ActorUserId=actor,ClientRequestId=requestId,EmployeeId=people.First(),DeviceId=device.Id,
                State="BatchRunning",Message="Đang đồng bộ toàn bộ nhân viên xuống máy.",ExpiresAt=DateTimeOffset.MaxValue,ResultJson=JsonSerializer.Serialize(plan)};
            db.BiometricOperations.Add(parent);Audit(db,parent);await db.SaveChangesAsync(ct);result.Add(parent.Id);
        }
        return new{ids=result};
    }

    public async Task<object> BulkStatus(string actor,Guid id,CancellationToken ct)
    {
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        var op=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.Kind=="BulkSync"&&x.ActorUserId==actor,ct)??throw new UnauthorizedAccessException();
        await access.Require(actor,op.EmployeeId,"Biometrics.Sync",op.DeviceId,ct);
        var plan=JsonSerializer.Deserialize<BiometricBulkPlan>(op.ResultJson!)!;
        var retryable=await BiometricBulkCoordinator.ReconsiderFingerprints(db,op.DeviceId,plan,false,ct);
        var employeeIds=plan.Jobs.Select(j=>j.EmployeeId).Distinct().ToArray();
        var people=await db.Employees.AsNoTracking().Where(x=>employeeIds.Contains(x.EmployeeID)).Select(x=>new{x.EmployeeID,x.EmployeeCode,name=x.LastName+" "+x.FirstName}).ToDictionaryAsync(x=>x.EmployeeID,ct);
        var deviceName=await db.AttendanceDevices.Where(x=>x.Id==op.DeviceId).Select(x=>x.Name).SingleAsync(ct);
        var operationIds=plan.Jobs.Where(x=>x.OperationId!=null).Select(x=>x.OperationId!.Value).ToArray();
        var deviceCodes=await db.BiometricOperations.AsNoTracking().Where(x=>operationIds.Contains(x.Id)&&x.ActorUserId==actor&&x.DeviceId==op.DeviceId).ToDictionaryAsync(x=>x.Id,x=>x.DeviceEmployeeCode,ct);
        return new{op.Id,op.DeviceId,deviceName,op.State,op.Message,retryable,busy=op.State=="BatchRunning",total=plan.Jobs.Count,
            completed=plan.Jobs.Count(x=>x.State=="Completed"),waiting=plan.Jobs.Count(x=>x.State=="WaitingForDevice"),
            problems=plan.Jobs.Count(x=>!BiometricBulkCoordinator.Pending(x.State)&&x.State is not ("Completed" or "SkippedIncompatible")),
            unsupported=plan.Jobs.Count(x=>x.State=="SkippedIncompatible"),
            rows=plan.Jobs.Select(x=>new{x.EmployeeId,code=people.GetValueOrDefault(x.EmployeeId)?.EmployeeCode??"",name=people.GetValueOrDefault(x.EmployeeId)?.name??"Hồ sơ đã thay đổi",x.Kind,x.Slot,x.State,x.Message,x.OperationId,x.Revision,
                deviceEmployeeCode=x.OperationId.HasValue?deviceCodes.GetValueOrDefault(x.OperationId.Value):null,
                canOverwrite=op.State!="BatchRunning"&&x.Kind=="Sync"&&x.State=="OverwriteConfirmationRequired"&&x.OperationId!=null})};
    }

    public async Task<object> ConfirmBulkOverwrite(string actor,Guid id,Guid operationId,Guid clientRequestId,CancellationToken ct)
    {
        if(id==Guid.Empty||operationId==Guid.Empty||clientRequestId==Guid.Empty)throw new RequestRuleException("Thiếu mã yêu cầu xác nhận thay mẫu.");
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        var source=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.Kind=="BulkSync"&&x.ActorUserId==actor,ct)??throw new UnauthorizedAccessException();
        await access.Require(actor,source.EmployeeId,"Biometrics.Sync",source.DeviceId,ct);
        await using var gate=await BiometricDeviceCommandLock.Acquire(db,source.DeviceId,ct);
        source=await db.BiometricOperations.AsNoTracking().SingleAsync(x=>x.Id==id&&x.ActorUserId==actor,ct);
        var previous=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==clientRequestId,ct);
        if(previous!=null)
        {
            var prior=previous.Kind=="BulkSync"?JsonSerializer.Deserialize<BiometricBulkPlan>(previous.ResultJson!):null;
            if(prior==null||prior.ConfirmationSourceBatchId!=id||prior.ConfirmationSourceOperationId!=operationId)throw new RequestRuleException("Mã xác nhận đã dùng cho lựa chọn khác.");
            return new{ids=new[]{previous.Id}};
        }
        if(await db.BiometricOperations.AnyAsync(x=>x.Kind=="BulkSync"&&x.DeviceId==source.DeviceId&&x.State=="BatchRunning",ct))
            throw new RequestRuleException("Máy đang có đợt đồng bộ chạy. Chờ hoàn tất rồi xác nhận đúng dòng cần thay.");
        var plan=JsonSerializer.Deserialize<BiometricBulkPlan>(source.ResultJson!)!;
        if(plan.Jobs.Any(x=>BiometricBulkCoordinator.Pending(x.State)))throw new RequestRuleException("Đợt còn mục chưa kết thúc; chưa thể xác nhận thay mẫu.");
        var job=plan.Jobs.SingleOrDefault(x=>x.OperationId==operationId&&x.Kind=="Sync"&&x.State=="OverwriteConfirmationRequired")
            ??throw new RequestRuleException("Dòng này không còn ở trạng thái cần xác nhận thay mẫu.");
        var child=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==operationId&&x.ActorUserId==actor&&x.DeviceId==source.DeviceId&&x.EmployeeId==job.EmployeeId&&x.Kind=="Sync"&&x.FingerSlot==job.Slot&&x.State=="OverwriteConfirmationRequired",ct)
            ??throw new RequestRuleException("Kết quả trên máy đã thay đổi; tải lại để đối chiếu.");
        var (employee,_)=await access.Require(actor,job.EmployeeId,"Biometrics.Sync",source.DeviceId,ct);
        if(!employee.isActive||child.ExpectedRevision!=job.Revision||!await db.EmployeeBiometricTemplates.AnyAsync(x=>x.EmployeeId==job.EmployeeId&&x.FingerSlot==job.Slot&&x.Revision==job.Revision&&!x.IsDeleted&&!x.DeletionRequested,ct))
            throw new RequestRuleException("Nhân viên hoặc mẫu server đã thay đổi. Tải lại trước khi xác nhận.");
        if(string.IsNullOrWhiteSpace(child.DeviceEmployeeCode)||await access.DeviceCode(job.EmployeeId,source.DeviceId,ct)!=child.DeviceEmployeeCode)
            throw new RequestRuleException("ID trên máy đã thay đổi; cần đối chiếu lại trước khi thay mẫu.");
        plan.ConfirmationSourceBatchId=id;plan.ConfirmationSourceOperationId=operationId;
        job.RequestId=ImportRequestId(clientRequestId,job.Slot+1);job.OperationId=null;job.State="Planned";job.ConfirmOverwrite=true;
        job.Message="Đã xác nhận dùng mẫu server thay đúng vị trí trên máy.";
        var parent=new BiometricOperation{Kind="BulkSync",ActorUserId=actor,EmployeeId=job.EmployeeId,DeviceId=source.DeviceId,ClientRequestId=clientRequestId,
            State="BatchRunning",ExpiresAt=DateTimeOffset.MaxValue,ResultJson=JsonSerializer.Serialize(plan),
            Message=$"Đã xác nhận dùng mẫu server revision {job.Revision} cho nhân viên {employee.EmployeeCode}, ID máy {child.DeviceEmployeeCode}, vị trí {job.Slot}; đang chờ đọc lại."};
        db.BiometricOperations.Add(parent);Audit(db,parent);await db.SaveChangesAsync(ct);return new{ids=new[]{parent.Id}};
    }

    public async Task<object> RetryBulk(string actor,Guid id,Guid clientRequestId,CancellationToken ct)
    {
        if(clientRequestId==Guid.Empty)throw new RequestRuleException("Thiếu mã yêu cầu thử lại.");
        await access.RequireCompany(actor,"Biometrics.Sync",ct);
        var old=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.ActorUserId==actor&&x.Kind=="BulkSync",ct)??throw new UnauthorizedAccessException();
        await access.Require(actor,old.EmployeeId,"Biometrics.Sync",old.DeviceId,ct);
        await using var gate=await BiometricDeviceCommandLock.Acquire(db,old.DeviceId,ct);
        old=await db.BiometricOperations.AsNoTracking().SingleAsync(x=>x.Id==id,ct);
        if(old.State=="BatchRunning")throw new RequestRuleException("Đợt đồng bộ vẫn đang chạy; hãy chờ kết quả trước khi thử lại.");
        var previous=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==clientRequestId,ct);
        if(previous!=null)
        {
            if(previous.Kind!="BulkSync"||previous.ParentOperationId!=id)throw new RequestRuleException("Mã yêu cầu đã dùng cho thao tác khác.");
            return new{ids=new[]{previous.Id}};
        }
        var retryAlready=await db.BiometricOperations.AsNoTracking().FirstOrDefaultAsync(x=>x.ParentOperationId==id&&x.Kind=="BulkSync"&&x.ActorUserId==actor,ct);
        if(retryAlready!=null)return new{ids=new[]{retryAlready.Id}};
        if(await db.BiometricOperations.AnyAsync(x=>x.DeviceId==old.DeviceId&&x.Kind=="BulkSync"&&x.State=="BatchRunning",ct))throw new RequestRuleException("Máy đang có đợt đồng bộ chạy; không tạo thêm yêu cầu trùng.");
        var plan=JsonSerializer.Deserialize<BiometricBulkPlan>(old.ResultJson!)!;
        await BiometricBulkCoordinator.ReconsiderFingerprints(db,old.DeviceId,plan,true,ct);
        var retry=plan.Jobs.Where(x=>x.State is not ("Completed" or "SkippedIncompatible")).ToArray();
        if(retry.Length==0)throw new RequestRuleException("Không có lỗi cần thử lại. Dữ liệu không tương thích cần chọn đúng dòng máy.");
        foreach(var job in retry){job.RequestId=Guid.NewGuid();job.OperationId=null;job.State="Planned";job.Message="";job.ConfirmOverwrite=false;}
        plan.ConfirmationSourceBatchId=null;plan.ConfirmationSourceOperationId=null;
        var parent=new BiometricOperation{Kind="BulkSync",ActorUserId=actor,EmployeeId=old.EmployeeId,DeviceId=old.DeviceId,ParentOperationId=id,ClientRequestId=clientRequestId,
            State="BatchRunning",ExpiresAt=DateTimeOffset.MaxValue,ResultJson=JsonSerializer.Serialize(plan),Message="Đang thử lại các mục chưa đồng bộ thành công; giữ nguyên dữ liệu đã xác nhận."};
        db.BiometricOperations.Add(parent);Audit(db,parent);await db.SaveChangesAsync(ct);return new{ids=new[]{parent.Id}};
    }
}
