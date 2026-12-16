using NhatTanHRM.Services;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport
{
    public void DeleteUserForReplacement(string id,long generation,string code,string expectedName,string expectedSerial)
    {
        if(!sessions.TryGetOnline(id,out var session)||session.Generation!=generation)throw new RequestRuleException("Phiên kết nối thiết bị đã thay đổi; chưa xóa nhân viên. Đọc lại thiết bị rồi xác nhận lại.");
        var info=Xml(id,generation,"/ISAPI/System/deviceInfo");var serial=Value(info,"serialNumber");
        if(!DeviceSerialIdentity.Matches(expectedSerial,session.SerialNumber,session.ShortSerialNumber,serial))
            throw new RequestRuleException("Serial thiết bị chưa khớp; chưa xóa. Server="+DeviceSerialIdentity.Describe(expectedSerial)+"; ISUP="+DeviceSerialIdentity.Describe(session.SerialNumber)+"; ISUP ngắn="+DeviceSerialIdentity.Describe(session.ShortSerialNumber)+"; đọc trực tiếp="+DeviceSerialIdentity.Describe(serial)+".");
        var current=ReadUser(id,generation,code)??throw new RequestRuleException("Không còn nhân viên cũ tại ID cần thay.");
        if(current.Name!=expectedName)throw new RequestRuleException("Nhân viên tại ID đã thay đổi; không xóa người khác.");
        var user=ReadUserForRename(id,generation,code);
        if(user.TryGetProperty("localUIRight",out var admin)&&admin.ValueKind==System.Text.Json.JsonValueKind.True)throw new RequestRuleException("Hồ sơ đang có quyền quản trị tại máy; cần đối chiếu trước khi xóa.");
        Command(id,generation,"PUT",Root+"UserInfo/Delete?format=json",new{UserInfoDelCond=new{EmployeeNoList=new[]{new{employeeNo=code}}}});
    }
}
