using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public sealed partial class BiometricCommandProcessor
{
    private async Task ClearTestUsers(BiometricOperation op,AttendanceDevice device,long generation,CancellationToken ct)
    {
        await access.RequireCompany(op.ActorUserId,"Biometrics.Delete",ct);
        await access.RequireCompany(op.ActorUserId,"Biometrics.Sync",ct);
        var plan=op.ResultJson==null?null:JsonSerializer.Deserialize<BiometricTestUserReset.Plan>(op.ResultJson);
        if(!op.ConfirmOverwrite||device.IsupDeviceId!="MCCTEST"||device.SerialNumber!=BiometricTestUserReset.Serial||plan?.Serial!=BiometricTestUserReset.Serial)
            throw new RequestRuleException("Lệnh xóa không khớp máy test đã được chỉ định.");
        if(plan.Codes==null)
        {
            plan.Codes=transport.ListUsers(device.IsupDeviceId,generation).Select(x=>x.Code).ToList();
            if(plan.Codes.Count>5000)throw new RequestRuleException("Danh sách máy test vượt giới hạn đối chiếu; chưa xóa.");
            op.ResultJson=JsonSerializer.Serialize(plan);await db.SaveChangesAsync(ct);
        }
        foreach(var code in plan.Codes)
        {
            ct.ThrowIfCancellationRequested();
            if(transport.Generation(device.IsupDeviceId)!=generation)throw new RequestRuleException("Máy test đã đổi phiên kết nối; cần đọc lại để tiếp tục.");
            if(transport.ReadUser(device.IsupDeviceId,generation,code)==null)continue;
            op.NativeMutationStarted=true;await db.SaveChangesAsync(ct);
            transport.DeleteTestUser(device.IsupDeviceId,generation,plan.Serial,code);
        }
        await State(op,"Verifying","Đang đọc lại toàn bộ danh sách để xác nhận MCCTEST đã hết ID.",ct);
        var remaining=transport.ListUsers(device.IsupDeviceId,generation);
        var until=DateTimeOffset.UtcNow.AddSeconds(30);
        while(remaining.Count>0&&DateTimeOffset.UtcNow<until)
        {await Task.Delay(1000,ct);remaining=transport.ListUsers(device.IsupDeviceId,generation);}
        if(remaining.Count!=0)
        {await State(op,"VerificationRequired","Chưa xác nhận xóa hết ID trên máy test; còn "+remaining.Count+" hồ sơ. Không tự xóa người mới ngoài danh sách đã duyệt.",ct);return;}
        var clearedAt=DateTimeOffset.UtcNow;
        plan.ClearedAt=clearedAt;op.ResultJson=JsonSerializer.Serialize(plan);
        foreach(var binding in await db.AttendanceDeviceEmployeeMappings.Where(x=>x.DeviceId==device.Id).ToArrayAsync(ct))
        {
            binding.State="Cleared";binding.VerifiedAt=clearedAt;
            binding.Message="Đã xóa hồ sơ trên MCCTEST. Liên kết cũ chỉ giữ để đối chiếu lịch sử.";
        }
        foreach(var sync in await db.BiometricDeviceSyncs.Where(x=>x.DeviceId==device.Id).ToArrayAsync(ct))
        {sync.State="DeviceCleared";sync.Message="Đã xóa người dùng trên máy test; mẫu trung tâm được giữ nguyên.";sync.VerifiedAt=clearedAt;sync.EncryptedVerifiedTemplate=null;}
        await State(op,"Completed","Đã đọc lại MCCTEST: 0 người dùng/ID. Giữ hồ sơ, mẫu sinh trắc học và lịch sử trên server; dừng tự đồng bộ vào máy test.",ct);
    }
}
