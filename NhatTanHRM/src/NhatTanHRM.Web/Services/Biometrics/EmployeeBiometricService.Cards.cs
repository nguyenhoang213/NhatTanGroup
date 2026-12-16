using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class EmployeeBiometricService
{
    public async Task<object> Cards(string actor,int employeeId,CancellationToken ct)
    {
        var(employee,_)=await access.Require(actor,employeeId,"Biometrics.View",null,ct);
        var devices=await Devices(actor,employeeId,ct);
        var ids=devices.Select(x=>x.Id).ToArray();
        var cards=await db.EmployeeAttendanceCards.AsNoTracking().Where(x=>x.EmployeeId==employeeId&&!x.IsDeleted).OrderBy(x=>x.Id).ToListAsync(ct);
        var cardIds=cards.Select(x=>x.Id).ToArray();
        var syncs=await db.AttendanceCardDeviceSyncs.AsNoTracking().Where(x=>cardIds.Contains(x.CardId)&&ids.Contains(x.DeviceId)).ToListAsync(ct);
        var manage=await access.Allows(actor,"Biometrics.Register",employee,null,ct);
        var ops=await db.BiometricOperations.AsNoTracking().Where(x=>x.EmployeeId==employeeId&&x.ActorUserId==actor&&ids.Contains(x.DeviceId)&&(x.Kind=="CardRead"||x.Kind=="CardSync"||x.Kind=="CardDelete")).OrderByDescending(x=>x.CreatedAt).Take(60).ToListAsync(ct);
        return new{canRegister=manage,canSync=await access.Allows(actor,"Biometrics.Sync",employee,null,ct),canDelete=await access.Allows(actor,"Biometrics.Delete",employee,null,ct),devices,
            cards=cards.Select(x=>new{x.Id,number=manage?x.Number:AttendanceCardNumbers.Mask(x.Number),x.Note,x.Revision,x.DeletionRequested,
                devices=syncs.Where(s=>s.CardId==x.Id).Select(s=>s.DeviceId).Concat(ops.Where(o=>o.CardId==x.Id).Select(o=>o.DeviceId)).Distinct().Select(deviceId=>
                {
                    var sync=syncs.SingleOrDefault(s=>s.CardId==x.Id&&s.DeviceId==deviceId);
                    var latest=ops.FirstOrDefault(o=>o.CardId==x.Id&&o.DeviceId==deviceId);
                    var pending=latest!=null&&latest.State!="Completed";
                    return new{deviceId,state=pending?latest!.State:sync?.State??"Pending",message=pending?latest!.Message:sync?.Message??"Chưa xác nhận thẻ trên máy.",verifiedAt=sync?.VerifiedAt};
                })}),operations=ops.Select(View)};
    }

    public async Task<object> SaveCard(string actor,SaveAttendanceCardForm form,CancellationToken ct)
    {
        await access.Require(actor,form.EmployeeId,"Biometrics.Register",null,ct);
        await using var cardLock=await BiometricDeviceCommandLock.Acquire(db,-form.EmployeeId,ct);
        var number=AttendanceCardNumbers.Normalize(form.Number);
        // The SQL UNIQUE filtered index protects concurrent assignments across employees.
        if(await db.EmployeeAttendanceCards.AnyAsync(x=>x.Number==number&&!x.IsDeleted&&x.EmployeeId!=form.EmployeeId,ct))
            throw new RequestRuleException("Thẻ đã thuộc nhân viên khác. Không chuyển hoặc ghi đè chủ thẻ.");
        var card=await db.EmployeeAttendanceCards.SingleOrDefaultAsync(x=>x.EmployeeId==form.EmployeeId&&x.Number==number,ct);
        if(card is {DeletionRequested:true})throw new RequestRuleException("Thẻ đang được xóa trên các máy; chờ hoàn tất trước khi đăng ký lại.");
        if(card is {IsDeleted:false})return new{card.Id,message="Thẻ đã có trong hồ sơ."};
        if(card==null){card=new(){EmployeeId=form.EmployeeId,Number=number};db.EmployeeAttendanceCards.Add(card);}
        else card.Revision++;
        card.IsDeleted=false;card.Note=form.Note?.Trim();card.RegisteredBy=actor;card.RegisteredAt=DateTimeOffset.UtcNow;
        db.AuditLogs.Add(new(){EntityName="EmployeeAttendanceCard",EntityID=form.EmployeeId.ToString(),Action="Register",UserID=actor,NewValues=JsonSerializer.Serialize(new{number=AttendanceCardNumbers.Mask(number),card.Revision})});
        await db.SaveChangesAsync(ct);return new{card.Id,message="Đã lưu thẻ. Chọn máy để đồng bộ."};
    }

    public async Task<BiometricOperationView> CardCommand(string actor,string kind,AttendanceCardCommandForm form,CancellationToken ct)
    {
        if(!AttendanceCardNumbers.Command(kind)||form.ClientRequestId==Guid.Empty)throw new RequestRuleException("Yêu cầu thẻ không hợp lệ.");
        if(kind=="CardRead"&&(form.CardId!=null||form.ExpectedRevision!=0))throw new RequestRuleException("Yêu cầu đọc thẻ không hợp lệ.");
        var (_, device)=await access.Require(actor,form.EmployeeId,FingerSlots.Permission(kind),form.DeviceId,ct);
        if(device is not {IsActive:true,IsRegistered:true} || string.IsNullOrWhiteSpace(device.IsupDeviceId))
            throw new RequestRuleException("Thiết bị đã dừng hoạt động hoặc chưa đăng ký; không gửi lệnh đồng bộ.");
        if(kind=="CardRead")await access.Require(actor,form.EmployeeId,"Biometrics.Sync",form.DeviceId,ct);
        var old=await db.BiometricOperations.SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==form.ClientRequestId,ct);
        if(old!=null)
        {
            if(old.Kind!=kind||old.EmployeeId!=form.EmployeeId||old.DeviceId!=form.DeviceId||old.CardId!=form.CardId||old.ExpectedRevision!=form.ExpectedRevision)
                throw new RequestRuleException("Mã yêu cầu đã được dùng cho thao tác khác.");
            return View(old);
        }
        if(kind!="CardRead")
        {
            var card=await db.EmployeeAttendanceCards.SingleOrDefaultAsync(x=>x.Id==form.CardId&&x.EmployeeId==form.EmployeeId&&!x.IsDeleted,ct)??throw new RequestRuleException("Không tìm thấy thẻ.");
            if(card.Revision!=form.ExpectedRevision||card.DeletionRequested!=(kind=="CardDelete"))throw new RequestRuleException("Thẻ đã thay đổi; tải lại trạng thái.");
            if(kind=="CardDelete"&&!await db.AttendanceCardDeviceSyncs.AnyAsync(x=>x.CardId==card.Id&&x.DeviceId==form.DeviceId&&x.Revision==card.Revision,ct))
                throw new RequestRuleException("Máy chưa có bản thẻ được hệ thống quản lý; không gửi lệnh xóa.");
        }
        var op=new BiometricOperation{ActorUserId=actor,EmployeeId=form.EmployeeId,DeviceId=form.DeviceId,Kind=kind,CardId=form.CardId,
            ExpectedRevision=form.ExpectedRevision,ClientRequestId=form.ClientRequestId,AutoDispatch=true,ExpiresAt=DateTimeOffset.MaxValue};
        if(kind=="CardRead")op.ResultJson=JsonSerializer.Serialize(new AttendanceCardReadPlan{Versions=await db.EmployeeAttendanceCards.Where(x=>x.EmployeeId==form.EmployeeId).ToDictionaryAsync(x=>x.Id,x=>x.Revision,ct)});
        db.BiometricOperations.Add(op);Audit(db,op);await db.SaveChangesAsync(ct);
        await worker.Notify(op.Id,actor,ct);return View(op);
    }

    public async Task<object> DeleteCard(string actor,DeleteAttendanceCardForm form,CancellationToken ct)
    {
        await access.Require(actor,form.EmployeeId,"Biometrics.Delete",null,ct);
        await using var cardLock=await BiometricDeviceCommandLock.Acquire(db,-form.EmployeeId,ct);
        var card=await db.EmployeeAttendanceCards.SingleOrDefaultAsync(x=>x.Id==form.CardId&&x.EmployeeId==form.EmployeeId&&!x.IsDeleted,ct)??throw new RequestRuleException("Không tìm thấy thẻ.");
        if(card.Revision!=form.ExpectedRevision)throw new RequestRuleException("Thẻ đã thay đổi; tải lại trước khi xóa.");
        // Block new push/import before collecting destinations. RowVersion serializes a racing push.
        await using var tx=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
        card.DeletionRequested=true;
        await db.SaveChangesAsync(ct);
        var targets=await db.AttendanceCardDeviceSyncs.Where(x=>x.CardId==card.Id&&x.Revision==card.Revision&&x.State!="Deleted"&&x.State!="ReassignedExternally").ToListAsync(ct);
        foreach(var target in targets)await access.Require(actor,form.EmployeeId,"Biometrics.Delete",target.DeviceId,ct);
        foreach(var target in targets)
        {
            if (!await db.AttendanceDevices.AnyAsync(d=>d.Id==target.DeviceId&&d.IsActive&&d.IsRegistered,ct))
            {
                target.State="DeviceStopped";
                target.Message="Máy đã dừng hoạt động; không lập lệnh xóa tự động.";
                continue;
            }
            if(await db.BiometricOperations.AnyAsync(x=>x.CardId==card.Id&&x.DeviceId==target.DeviceId&&x.Kind=="CardDelete"&&(x.State=="Queued"||x.State=="WaitingForDevice"||x.State=="Running"),ct))continue;
            var op=new BiometricOperation{ActorUserId=actor,EmployeeId=card.EmployeeId,DeviceId=target.DeviceId,CardId=card.Id,Kind="CardDelete",ExpectedRevision=card.Revision,AutoDispatch=true,ExpiresAt=DateTimeOffset.MaxValue,ClientRequestId=Guid.NewGuid()};
            db.BiometricOperations.Add(op);Audit(db,op);
        }
        if(targets.Count==0){card.IsDeleted=true;card.DeletionRequested=false;}
        db.AuditLogs.Add(new(){EntityName="EmployeeAttendanceCard",EntityID=form.EmployeeId.ToString(),Action="DeleteRequested",UserID=actor,NewValues=JsonSerializer.Serialize(new{card.Id,number=AttendanceCardNumbers.Mask(card.Number)})});
        await db.SaveChangesAsync(ct);if(tx!=null)await tx.CommitAsync(ct);
        return new{message=card.IsDeleted?"Đã xóa thẻ khỏi hồ sơ.":"Đã yêu cầu xóa thẻ trên các máy; máy offline sẽ chờ kết nối lại."};
    }
}
