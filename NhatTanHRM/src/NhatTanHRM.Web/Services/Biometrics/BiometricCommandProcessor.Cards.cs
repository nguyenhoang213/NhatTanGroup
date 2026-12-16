using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class BiometricCommandProcessor
{
    private async Task ProcessCard(BiometricOperation op,Employee employee,AttendanceDevice device,long generation,CancellationToken ct)
    {
        await using var cardLock=await BiometricDeviceCommandLock.Acquire(db,-employee.EmployeeID,ct);
        if(op.Kind=="CardSync"&&!employee.isActive)throw new RequestRuleException("Nhân viên đã ngừng hoạt động; không đăng ký thẻ sang máy.");
        var identity=new BiometricDeviceIdentity(db,transport);
        var binding=op.Kind=="CardSync"?await identity.Reserve(employee,device,generation,ct):await identity.Existing(employee,device,generation,op.ActorUserId,ct);
        if(op.NativeMutationStarted&&!string.IsNullOrEmpty(op.DeviceEmployeeCode)&&op.DeviceEmployeeCode!=binding.DeviceEmployeeCode)
            throw new RequestRuleException("ID đã thay đổi so với lệnh trước. Dừng để đối chiếu.");
        op.DeviceEmployeeCode=binding.DeviceEmployeeCode;await db.SaveChangesAsync(ct);
        if(op.Kind=="CardRead")
        {
            await access.Require(op.ActorUserId,op.EmployeeId,"Biometrics.Sync",op.DeviceId,ct);
            await using var importTransaction=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
            try
            {
            var importedCards=new List<EmployeeAttendanceCard>();
            var plan=JsonSerializer.Deserialize<AttendanceCardReadPlan>(op.ResultJson??"{}")!;
            var remote=transport.ReadCards(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode);
            if(remote.Count>500)throw new RequestRuleException("Danh sách thẻ vượt giới hạn an toàn; dừng nhập.");
            var numbers=new HashSet<string>(StringComparer.Ordinal);
            foreach(var item in remote)
            {
                var number=AttendanceCardNumbers.Normalize(item.Number);
                if(!numbers.Add(number)||!AttendanceCardNumbers.SameEmployee(item.EmployeeCode,binding.DeviceEmployeeCode))throw new RequestRuleException("Máy trả thẻ trùng hoặc sai chủ sở hữu.");
                var current=transport.ReadCard(device.IsupDeviceId!,generation,number);
                if(current==null||!AttendanceCardNumbers.SameEmployee(current.EmployeeCode,binding.DeviceEmployeeCode))throw new RequestRuleException("Chủ thẻ trên máy đã thay đổi; đọc lại dữ liệu.");
                if(await db.EmployeeAttendanceCards.AnyAsync(x=>x.Number==number&&!x.IsDeleted&&x.EmployeeId!=op.EmployeeId,ct))throw new RequestRuleException("Thẻ trên máy đã thuộc nhân viên khác trong hệ thống; không nhập hoặc chuyển chủ.");
                var card=await db.EmployeeAttendanceCards.SingleOrDefaultAsync(x=>x.EmployeeId==op.EmployeeId&&x.Number==number,ct);
                if(card!=null&&(!plan.Versions.TryGetValue(card.Id,out var revision)||revision!=card.Revision||card.DeletionRequested||card.IsDeleted))
                    throw new RequestRuleException("Thẻ đã thay đổi hoặc từng bị xóa. Không tự khôi phục từ máy; đăng ký lại có chủ đích.");
                if(card==null)
                {
                    card=new(){EmployeeId=op.EmployeeId,Number=number,RegisteredBy=op.ActorUserId,RegisteredAt=DateTimeOffset.UtcNow};db.EmployeeAttendanceCards.Add(card);
                }
                importedCards.Add(card);
                var sync=card.Id==0?null:await db.AttendanceCardDeviceSyncs.SingleOrDefaultAsync(x=>x.CardId==card.Id&&x.DeviceId==device.Id,ct);
                if(sync==null){sync=new(){Card=card,DeviceId=device.Id};db.AttendanceCardDeviceSyncs.Add(sync);}
                sync.DeviceEmployeeCode=binding.DeviceEmployeeCode;sync.Revision=card.Revision;sync.State="Synced";sync.Message="Đã lấy thẻ và xác minh chủ sở hữu từ máy.";sync.VerifiedAt=DateTimeOffset.UtcNow;
            }
            if(transport.Generation(device.IsupDeviceId!)!=generation)throw new RequestRuleException("Máy đã kết nối lại; không nhận dữ liệu phiên cũ.");
            // Persist imports and their outbound jobs atomically; the source is read-only.
            await db.SaveChangesAsync(ct);
            foreach(var card in importedCards)await autoSync.EnqueuePulledCard(op,card,ct);
            await State(op,"Completed",$"Đã lấy và đối chiếu {remote.Count} thẻ từ máy, lập lệnh đồng bộ sang các máy khác.",ct);
            if(importTransaction!=null)await importTransaction.CommitAsync(ct);
            return;
            }
            catch
            {
                if(importTransaction!=null)
                {
                    await importTransaction.RollbackAsync(CancellationToken.None);
                    db.ChangeTracker.Clear();db.Attach(op);await db.Entry(op).ReloadAsync(CancellationToken.None);
                }
                throw;
            }
        }
        var target=await db.EmployeeAttendanceCards.SingleOrDefaultAsync(x=>x.Id==op.CardId&&x.EmployeeId==op.EmployeeId,ct);
        if(target==null||target.IsDeleted||target.Revision!=op.ExpectedRevision||target.DeletionRequested!=(op.Kind=="CardDelete"))
            throw new RequestRuleException("Thẻ đã thay đổi hoặc đang xóa; không thực hiện phiên bản cũ.");
        var status=await db.AttendanceCardDeviceSyncs.SingleOrDefaultAsync(x=>x.CardId==target.Id&&x.DeviceId==device.Id,ct);
        if(status==null){status=new(){CardId=target.Id,DeviceId=device.Id};db.AttendanceCardDeviceSyncs.Add(status);}
        var existing=transport.ReadCard(device.IsupDeviceId!,generation,target.Number);
        var owned=existing!=null&&AttendanceCardNumbers.SameEmployee(existing.EmployeeCode,binding.DeviceEmployeeCode);
        if(existing!=null&&!owned&&op.Kind=="CardSync")throw new RequestRuleException("Thẻ trên máy thuộc nhân viên khác. Dừng đồng bộ; không ghi đè.");
        status.DeviceEmployeeCode=binding.DeviceEmployeeCode;status.Revision=target.Revision;
        if(op.Kind=="CardSync")
        {
            if(existing==null)
            {
                // Persist destination before any write, so a racing deletion cannot miss it.
                db.Entry(target).Property(x=>x.DeletionRequested).IsModified=true;
                status.State="Applying";status.Message="Đang đăng ký thẻ và chờ đọc lại.";op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
                await identity.EnsureUser(binding,device,generation,ct);
                transport.CreateCard(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode,target.Number);
            }
            var verified=transport.ReadCard(device.IsupDeviceId!,generation,target.Number);
            if(verified==null||!AttendanceCardNumbers.SameEmployee(verified.EmployeeCode,binding.DeviceEmployeeCode))throw new RequestRuleException("Chưa xác nhận thẻ thuộc đúng nhân viên sau đồng bộ; kiểm tra lại trước khi thử lại.");
            status.State="Synced";status.Message="Đã đọc lại và xác nhận đúng chủ thẻ.";
        }
        else
        {
            if(owned)
            {
                status.State="Deleting";op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
                transport.DeleteCard(device.IsupDeviceId!,generation,binding.DeviceEmployeeCode,target.Number);
                var after=transport.ReadCard(device.IsupDeviceId!,generation,target.Number);
                if(after!=null)throw new RequestRuleException("Máy chưa xác nhận thẻ đã được xóa; giữ yêu cầu để đối chiếu.");
            }
            status.State=existing!=null&&!owned?"ReassignedExternally":"Deleted";
            status.Message=existing!=null&&!owned?"Thẻ đã chuyển chủ bên ngoài; giữ nguyên thẻ của người khác trên máy.":"Đã xác nhận thẻ không còn trên máy.";
        }
        if(transport.Generation(device.IsupDeviceId!)!=generation)throw new RequestRuleException("Máy đã đổi phiên; chưa xác nhận thao tác.");
        status.VerifiedAt=DateTimeOffset.UtcNow;await db.SaveChangesAsync(ct);
        if(op.Kind=="CardDelete"&&!await db.AttendanceCardDeviceSyncs.AnyAsync(x=>x.CardId==target.Id&&x.Revision==target.Revision&&x.State!="Deleted"&&x.State!="ReassignedExternally",ct))
        {target.IsDeleted=true;target.DeletionRequested=false;await db.SaveChangesAsync(ct);}
        await State(op,"Completed",status.Message,ct);
    }
}
