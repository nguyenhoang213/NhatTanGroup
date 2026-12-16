using System.Security.Cryptography;
using System.Text.Json;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport
{
    private void ProbeFace(string id,long gen,BiometricDeviceCapability cap)
    {
        try
        {
            var access=Xml(id,gen,Root+"capabilities");
            cap.FaceCaptureSupported=Value(access,"isSupportCaptureFace") is "true" or "1";
            Json(id,gen,"GET","/ISAPI/Intelligent/FDLib/capabilities?format=json",null,node=>
            {
                var functions=node.TryGetProperty("supportFunction",out var f)?f.ToString():node.TryGetProperty("supportFDFunction",out f)?f.ToString():"";
                var setup=functions.Split(',',StringSplitOptions.TrimEntries).Contains("setUp",StringComparer.OrdinalIgnoreCase)||Flag(node,"isSupportSetUp");
                cap.FaceModelSupported=Flag(node,"isSupportModelData");
                cap.FaceEnrollmentSupported=setup&&(cap.FaceModelSupported||faceImages?.Enabled==true);
                if(setup||cap.FaceCaptureSupported||cap.FaceModelSupported)
                    cap.Message+=faceImages?.Enabled==true?" Đã bật gửi ảnh bằng URL tạm.":" Chưa cấu hình địa chỉ HTTP phục vụ ảnh cho máy tải về.";
                cap.FaceDeleteSupported=setup;return true;
            });
        }
        catch(Exception e)when(e is RequestRuleException or InvalidOperationException){/* Optional unsupported face module. */}
    }
    private CapturedBiometricTemplate CaptureFace(string id,long gen,int timeoutSeconds,Action<int>? progress)
    {
        const string condition="<CaptureFaceDataCond version=\"2.0\" xmlns=\"http://www.isapi.org/ver20/XMLSchema\"><captureInfrared>false</captureInfrared><dataType>binary</dataType></CaptureFaceDataCond>";
        var until=DateTimeOffset.UtcNow.AddSeconds(timeoutSeconds);var first=true;
        do
        {
            using var frame=cms.BiometricExchange(id,gen,first?"POST":"GET",Root+"CaptureFaceData"+(first?"":"/Progress"),first?condition:null,
                (uint)Math.Clamp((until-DateTimeOffset.UtcNow).TotalMilliseconds,1000,5000),(bytes,count)=>FacePayload.Parse(bytes,count),2097152);
            first=false;
            if(frame.Progress==100)
            {
                if(frame.Data!=null)return new(frame.Data.ToArray(),frame.Quality,frame.Format);
                if(frame.Resource!=null)
                {
                    using var image=cms.BiometricExchange(id,gen,"GET",FacePayload.DeviceResource(frame.Resource),null,5000,
                        (bytes,count)=>FacePayload.Parse(bytes,count),2097152);
                    if(image.Data!=null)return new(image.Data.ToArray(),frame.Quality,image.Format);
                }
                throw new DeviceCaptureEndedException();
            }
            if(frame.Ended)throw new DeviceCaptureEndedException();
            if(frame.Progress.HasValue)progress?.Invoke(frame.Progress.Value);
            Thread.Sleep(500);
        }while(DateTimeOffset.UtcNow<until);
        throw new InvalidOperationException("SDK error 10.");
    }
    private T FaceJson<T>(string id,long gen,string method,string path,object? body,Func<JsonElement,T> parser,uint timeout=5000)
        =>cms.BiometricExchange(id,gen,method,path,body==null?null:JsonSerializer.Serialize(body),timeout,(bytes,count)=>ReadFaceJson(bytes,count,parser),2097152);
    private static T ReadFaceJson<T>(byte[] bytes,int count,Func<JsonElement,T> parse)
    {
        var span=bytes.AsSpan(0,count);var start=span.IndexOf((byte)'{');
        if(start<0||start>8192)throw new RequestRuleException("Không đọc được phản hồi danh sách khuôn mặt.");
        try{var reader=new Utf8JsonReader(span[start..],new JsonReaderOptions{MaxDepth=32});using var doc=JsonDocument.ParseValue(ref reader);return parse(doc.RootElement);}
        catch(JsonException){throw new RequestRuleException("Phản hồi khuôn mặt không đúng cấu trúc JSON.");}
    }
    private (bool Exists,bool Matches) InspectFace(string id,long gen,string code,byte[]? expected)
    {
        var found=cms.BiometricExchange(id,gen,"POST","/ISAPI/Intelligent/FDLib/FDSearch?format=json",
            JsonSerializer.Serialize(new{searchResultPosition=0,maxResults=1,faceLibType="blackFD",FDID="1",FPID=code}),5000,(bytes,count)=>
            {
            var recordResult=ReadFaceJson<(bool Exists,bool Match,string? Url)>(bytes,count,node=>
            {
                if(node.TryGetProperty("totalMatches",out var n)&&n.TryGetInt32(out var total)&&total==0)return (Exists:false,Match:false,Url:(string?)null);
                var list=Required(node,"MatchList");
                foreach(var record in list.EnumerateArray())
                {
                    if(!record.TryGetProperty("FPID",out var fpid)||fpid.GetString()!=code)continue;
                    if(expected==null)return(true,false,(string?)null);
                    if(record.TryGetProperty("modelData",out var model)&&!FacePayload.IsJpeg(expected))
                    {
                        var data=new byte[FacePayload.MaximumImageBytes];
                        try{return(true,Convert.TryFromBase64String(model.GetString()??"",data,out var size)&&CryptographicOperations.FixedTimeEquals(expected,data.AsSpan(0,size)),(string?)null);}
                        finally{CryptographicOperations.ZeroMemory(data);}
                    }
                    return(true,false,record.TryGetProperty("faceURL",out var url)?url.GetString():null);
                }
                throw new RequestRuleException("Thiết bị không trả đúng mã khuôn mặt cần kiểm tra.");
            });
            if(recordResult.Exists&&expected!=null&&FacePayload.IsJpeg(expected))
            {
                using var embedded=FacePayload.Parse(bytes,count);
                if(embedded.Format=="FaceJpeg"&&embedded.Data!=null)
                    return (Exists:true,Match:CryptographicOperations.FixedTimeEquals(expected,embedded.Data),Url:(string?)null);
            }
            return recordResult;
            },2097152);
        if(found.Exists&&expected!=null&&found.Url!=null)
        {
            using var image=cms.BiometricExchange(id,gen,"GET",FacePayload.DeviceResource(found.Url),null,5000,(bytes,count)=>FacePayload.Parse(bytes,count),2097152);
            return(true,image.Data!=null&&CryptographicOperations.FixedTimeEquals(expected,image.Data));
        }
        if(found.Exists&&!found.Match&&expected!=null&&FacePayload.IsJpeg(expected)&&found.Url==null)
            throw new FaceImageVerificationUnavailableException();
        return(found.Exists,found.Match);
    }
    private void WriteFace(string id,long gen,string code,byte[] data,BiometricDeviceCapability cap)
    {
        if(FacePayload.IsJpeg(data))
        {
            if(faceImages?.Enabled!=true)
                throw new RequestRuleException("Chưa cấu hình địa chỉ HTTP phục vụ ảnh. Ảnh vẫn được giữ trên server.");
            var user=ReadUser(id,gen,code)??throw new RequestRuleException("Chưa xác nhận nhân viên trước khi ghi ảnh khuôn mặt.");
            var exists=InspectFace(id,gen,code,null).Exists;
            var url=faceImages.Publish(data);
            var accepted=FaceJson(id,gen,exists?"PUT":"POST",exists?"/ISAPI/Intelligent/FDLib/FDSetUp?format=json":"/ISAPI/Intelligent/FDLib/FaceDataRecord?format=json",
                new{faceLibType="blackFD",FDID="1",FPID=code,name=user.Name,faceURL=url,saveFacePic=true},
                node=>Accepted(node)&&(!node.TryGetProperty("FPID",out var fpid)||fpid.GetString()==code),15000);
            if(!accepted)throw new RequestRuleException("Thiết bị từ chối ảnh khuôn mặt từ URL. Chưa xác nhận đăng ký.");
        }
        else
        {
            if(!cap.FaceModelSupported)throw new RequestRuleException("Thiết bị không hỗ trợ định dạng mẫu khuôn mặt nguồn.");
            Command(id,gen,"PUT","/ISAPI/Intelligent/FDLib/FDSetUp?format=json",new{faceLibType="blackFD",FDID="1",FPID=code,modelData=Convert.ToBase64String(data)});
        }
    }
    private void DeleteFace(string id,long gen,string code,BiometricDeviceCapability cap)
    {
        if(!cap.FaceDeleteSupported)throw new RequestRuleException("Thiết bị không hỗ trợ xóa riêng khuôn mặt.");
        Command(id,gen,"PUT","/ISAPI/Intelligent/FDLib/FDSetUp?format=json",new{faceLibType="blackFD",FDID="1",FPID=code,deleteFP=true});
    }
}
