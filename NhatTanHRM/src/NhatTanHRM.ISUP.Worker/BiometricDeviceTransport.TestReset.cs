using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport
{
    public void DeleteTestUser(string id,long gen,string serial,string code)
    {
        if(id!="MCCTEST"||serial!=BiometricTestUserReset.Serial||!BiometricIdentity.TryId(code,out _))
            throw new RequestRuleException("Chỉ cho phép xóa ID hợp lệ trên máy test đã xác nhận.");
        var info=Xml(id,gen,"/ISAPI/System/deviceInfo");
        var liveSerial=Value(info,"serialNumber");
        if(!sessions.TryGetOnline(id,out var session)||session.Generation!=gen||session.SerialNumber!=serial||
            Value(info,"model")!="DS-K1T804AMF"||(liveSerial!=serial&&liveSerial!=serial[^9..]))
            throw new RequestRuleException("Chưa khớp danh tính MCCTEST; chưa xóa. Model="+Value(info,"model")+"; serial đọc lại="+liveSerial[..Math.Min(liveSerial.Length,80)]+".");
        Command(id,gen,"PUT",Root+"UserInfo/Delete?format=json",new{UserInfoDelCond=new{EmployeeNoList=new[]{new{employeeNo=code}}}});
    }
}
