using System.Security.Cryptography;
using System.Text.Json;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport
{
    public CapturedBiometricTemplate? Read(string id,long gen,string code,int slot)
    {
        if(slot is <0 or >10)throw new RequestRuleException("Vị trí sinh trắc học không hợp lệ.");
        if(ReadUser(id,gen,code)==null)throw new RequestRuleException("Nhân viên không còn trên máy; dừng lấy dữ liệu.");
        if(slot==0)return ReadStoredFace(id,gen,code);
        return Json<CapturedBiometricTemplate?>(id,gen,"POST",Root+"FingerPrintUpload?format=json",
            new{FingerPrintCond=new{searchID=Guid.NewGuid().ToString("N")[..16],employeeNo=code,cardReaderNo=1,fingerPrintID=slot}},node=>
            {
                var info=Required(node,"FingerPrintInfo");
                if(info.TryGetProperty("employeeNo",out var person)&&person.GetString()!=code)
                    throw new RequestRuleException("Máy trả mẫu của ID khác; không nhập dữ liệu.");
                if(info.TryGetProperty("status",out var status)&&status.GetString()=="NoFP")return null;
                var list=Required(info,"FingerPrintList");
                if(list.ValueKind!=JsonValueKind.Array)throw new RequestRuleException("Danh sách vân tay không hợp lệ.");
                if(list.GetArrayLength()==0&&(!info.TryGetProperty("status",out status)||status.GetString() is "success" or "OK"))return null;
                foreach(var finger in list.EnumerateArray())
                {
                    if(!finger.TryGetProperty("fingerPrintID",out var number)||number.GetInt32()!=slot)continue;
                    var buffer=new byte[16384];
                    try
                    {
                        if(!Convert.TryFromBase64String(Required(finger,"fingerData").GetString()??"",buffer,out var size)||size==0)
                            throw new RequestRuleException("Dữ liệu vân tay trên máy không hợp lệ.");
                        return new(buffer.AsSpan(0,size).ToArray(),null,"Fingerprint");
                    }
                    finally{CryptographicOperations.ZeroMemory(buffer);}
                }
                throw new RequestRuleException("Máy chưa xác nhận mẫu đúng vị trí đã yêu cầu.");
            });
    }

    private CapturedBiometricTemplate? ReadStoredFace(string id,long gen,string code)
    {
        var found=FaceJson<(bool Exists,string? Url,byte[]? Model)>(id,gen,"POST","/ISAPI/Intelligent/FDLib/FDSearch?format=json",
            new{searchResultPosition=0,maxResults=1,faceLibType="blackFD",FDID="1",FPID=code},node=>
            {
                if(node.TryGetProperty("totalMatches",out var count)&&count.TryGetInt32(out var total)&&total==0)return(false,null,null);
                var records=Required(node,"MatchList");
                foreach(var record in records.EnumerateArray())
                {
                    if(!record.TryGetProperty("FPID",out var number)||number.GetString()!=code)continue;
                    if(record.TryGetProperty("modelData",out var data))
                    {
                        var buffer=new byte[FacePayload.MaximumImageBytes];
                        try
                        {
                            if(!Convert.TryFromBase64String(data.GetString()??"",buffer,out var size)||size==0)
                                throw new RequestRuleException("Mẫu khuôn mặt trên máy không hợp lệ.");
                            return(true,null,buffer.AsSpan(0,size).ToArray());
                        }
                        finally{CryptographicOperations.ZeroMemory(buffer);}
                    }
                    return(true,record.TryGetProperty("faceURL",out var url)?url.GetString():null,null);
                }
                throw new RequestRuleException("Máy chưa trả khuôn mặt đúng ID đã yêu cầu.");
            });
        if(!found.Exists)return null;
        if(found.Model!=null)return new(found.Model,null,"FaceModel");
        if(string.IsNullOrWhiteSpace(found.Url))throw new RequestRuleException("Máy có khuôn mặt nhưng không cho tải dữ liệu mẫu/ảnh.");
        using var image=cms.BiometricExchange(id,gen,"GET",FacePayload.DeviceResource(found.Url),null,5000,(bytes,count)=>FacePayload.Parse(bytes,count),2097152);
        if(image.Data==null||image.Data.Length==0)throw new RequestRuleException("Máy không trả ảnh khuôn mặt có thể nhập.");
        return new(image.Data.ToArray(),image.Quality,image.Format);
    }
}
