using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class EmployeeBiometricService
{
    public async Task<BiometricOperationView> UploadFace(string actor,FaceUploadForm form,BiometricTemplateProtector protector,CancellationToken ct)
    {
        if(form.ClientRequestId==Guid.Empty||form.Image==null)throw new RequestRuleException("Thiếu ảnh hoặc mã yêu cầu tải ảnh.");
        var(employee,device)=await access.Require(actor,form.EmployeeId,"Biometrics.Register",form.DeviceId,ct);
        await access.Require(actor,form.EmployeeId,"Biometrics.Sync",form.DeviceId,ct);
        if(!employee.isActive||device is not {IsActive:true,IsRegistered:true}||string.IsNullOrWhiteSpace(device.IsupDeviceId))
            throw new RequestRuleException("Nhân viên hoặc thiết bị không hoạt động.");
        var previous=await db.BiometricOperations.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==actor&&x.ClientRequestId==form.ClientRequestId,ct);
        if(previous!=null)
        {
            if(previous.Kind!="UploadFace"||previous.EmployeeId!=form.EmployeeId||previous.DeviceId!=form.DeviceId||previous.ConfirmOverwrite!=form.ConfirmOverwrite)
                throw new RequestRuleException("Mã yêu cầu đã dùng cho thao tác khác.");
            return View(previous);
        }
        var bytes=await FaceImageUpload.Read(form.Image,ct);
        try
        {
            await using var transaction=db.Database.IsRelational()?await db.Database.BeginTransactionAsync(ct):null;
            var sample=await db.EmployeeBiometricTemplates.SingleOrDefaultAsync(x=>x.EmployeeId==form.EmployeeId&&x.FingerSlot==0,ct);
            var revision=sample is {IsDeleted:false}?sample.Revision:0;
            if(form.ExpectedRevision!=revision)throw new DbUpdateConcurrencyException();
            if(sample?.DeletionRequested==true)throw new RequestRuleException("Khuôn mặt đang được xóa trên các máy. Chờ hoàn tất trước khi đăng ký lại.");
            if(revision>0&&!form.ConfirmOverwrite)throw new RequestRuleException("Cần xác nhận thay hồ sơ khuôn mặt đã lưu.");
            if(sample==null){sample=new(){EmployeeId=form.EmployeeId,FingerSlot=0};db.EmployeeBiometricTemplates.Add(sample);}
            else sample.Revision++;
            sample.SourceDeviceId=form.DeviceId;sample.DataFormat="FaceJpeg";sample.CompatibilityKey="FaceJpeg";
            sample.EncryptedTemplate=protector.Protect(form.EmployeeId,0,bytes);sample.TemplateBytes=bytes.Length;
            sample.RegisteredAt=DateTimeOffset.UtcNow;sample.RegisteredBy=actor;sample.IsDeleted=false;sample.DeletionRequested=false;
            foreach(var sync in await db.BiometricDeviceSyncs.Where(x=>x.TemplateId==sample.Id).ToListAsync(ct))sync.State="Outdated";
            var operation=new BiometricOperation{EmployeeId=form.EmployeeId,DeviceId=form.DeviceId,FingerSlot=0,Kind="UploadFace",ActorUserId=actor,
                ClientRequestId=form.ClientRequestId,ExpectedRevision=sample.Revision,ConfirmOverwrite=form.ConfirmOverwrite,DataFormat="FaceJpeg",
                TemplateBytes=bytes.Length,State="Completed",Message="Đã lưu ảnh khuôn mặt mã hóa. Các máy sẽ nhận và kiểm tra riêng; máy offline chờ kết nối lại."};
            db.BiometricOperations.Add(operation);Audit(db,operation);
            await db.SaveChangesAsync(ct);
            await new BiometricAutoSync(db,access).Enqueue(operation,sample,ct);
            if(transaction!=null)await transaction.CommitAsync(ct);
            return View(operation);
        }
        finally{CryptographicOperations.ZeroMemory(bytes);}
    }
}
