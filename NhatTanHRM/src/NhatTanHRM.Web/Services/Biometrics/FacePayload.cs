using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

namespace NhatTanHRM.Services.Biometrics;

public sealed class DeviceCaptureEndedException : Exception { }
public sealed class FaceCaptureFrame : IDisposable
{
    public int? Progress {get;set;}
    public bool Ended {get;set;}
    public int? Quality {get;set;}
    public string? Resource {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public byte[]? Data {get;set;}
    public string Format {get;set;}="FaceJpeg";
    public void Dispose(){if(Data!=null)CryptographicOperations.ZeroMemory(Data);}
    public override string ToString()=>"FaceCaptureFrame (sensitive data redacted)";
}

public static class FacePayload
{
    public const int MaximumImageBytes=1024*1024;
    public static bool IsJpeg(ReadOnlySpan<byte> data)=>data.Length>=4&&data[0]==255&&data[1]==216&&data[^2]==255&&data[^1]==217;
    public static string DeviceResource(string url)
    {
        var path=Uri.TryCreate(url,UriKind.Absolute,out var absolute)?absolute.PathAndQuery:url;
        if(!path.StartsWith("/ISAPI/",StringComparison.Ordinal)||path.Length>1024||path.Contains('\r')||path.Contains('\n')||path.Contains("..")||path.Contains('\\'))
            throw new RequestRuleException("Đường dẫn ảnh thiết bị không được hỗ trợ qua ISUP.");
        // Only the path is sent on the already authenticated ISUP session. Never fetch a device URL with HttpClient.
        return path;
    }
    public static FaceCaptureFrame Parse(byte[] bytes,int count)
    {
        if(count is <1 or >2097152)throw new RequestRuleException("Phản hồi khuôn mặt vượt giới hạn.");
        var frame=new FaceCaptureFrame();
        try{Read(bytes.AsSpan(0,count),frame);return frame;}
        catch{frame.Dispose();throw;}
    }
    private static void Read(ReadOnlySpan<byte> bytes,FaceCaptureFrame frame)
    {
        while(!bytes.IsEmpty&&bytes[0] is 10 or 13 or 32 or 9)bytes=bytes[1..];
        if(bytes.StartsWith("HTTP/"u8)||bytes.StartsWith("Content-Type:"u8))
        {
            // Some ISUP firmware prefixes a MIME body with only one Content-Type line,
            // rather than a complete HTTP header block.
            var line=bytes.IndexOf("\r\n"u8);
            if(bytes.StartsWith("Content-Type:"u8)&&line>=0&&bytes[(line+2)..].StartsWith("--"u8))
            {Read(bytes[(line+2)..],frame);return;}
            var split=bytes.IndexOf("\r\n\r\n"u8);
            if(split<0||split>8192)throw new RequestRuleException("Header phản hồi ảnh không hợp lệ.");
            if(bytes.StartsWith("HTTP/"u8)&&!Encoding.ASCII.GetString(bytes[..Math.Min(split,64)]).Contains(" 200 "))
                throw new RequestRuleException("Thiết bị không trả dữ liệu khuôn mặt thành công.");
            Read(bytes[(split+4)..],frame);return;
        }
        if(IsJpeg(bytes))
        {
            if(bytes.Length>MaximumImageBytes)throw new RequestRuleException("Ảnh khuôn mặt vượt 1 MiB.");
            frame.Data=bytes.ToArray();frame.Format="FaceJpeg";frame.Progress??=100;return;
        }
        if(bytes.StartsWith("--"u8))
        {
            var line=bytes.IndexOf("\r\n"u8);if(line is <3 or >128)throw new RequestRuleException("Boundary khuôn mặt không hợp lệ.");
            var boundary=bytes[..line].ToArray();var remaining=bytes[(line+2)..];var parts=0;
            try
            {
                while(!remaining.IsEmpty&&++parts<=8)
                {
                    var headers=remaining.IndexOf("\r\n\r\n"u8);if(headers<0||headers>8192)break;
                    var body=remaining[(headers+4)..];var end=body.IndexOf(boundary);if(end<0)break;
                    var payload=body[..end];if(payload.EndsWith("\r\n"u8))payload=payload[..^2];
                    Read(payload,frame);remaining=body[(end+boundary.Length)..];
                    if(remaining.StartsWith("--"u8))break;if(remaining.StartsWith("\r\n"u8))remaining=remaining[2..];
                }
                return;
            }
            finally{CryptographicOperations.ZeroMemory(boundary);}
        }
        if(bytes.StartsWith("{"u8))
        {
            using var json=JsonDocument.Parse(bytes.ToArray());var root=json.RootElement;
            if(root.TryGetProperty("statusCode",out var status)&&status.TryGetInt32(out var code)&&code is not (0 or 1))throw new DeviceCaptureEndedException();
            if(root.TryGetProperty("CaptureFaceData",out var nested))root=nested;
            if(root.TryGetProperty("captureProgress",out var p)&&p.TryGetInt32(out var progress)&&progress is >=0 and <=100)frame.Progress=progress;
            if(root.TryGetProperty("isCurRequestOver",out var ended))frame.Ended=ended.ValueKind==JsonValueKind.True;
            if(root.TryGetProperty("faceQuality",out var quality)&&quality.TryGetInt32(out var q)&&q is >=1 and <=100)frame.Quality=q;
            foreach(var name in new[]{"faceDataUrl","faceURL"})if(root.TryGetProperty(name,out var url))frame.Resource=url.GetString();
            foreach(var name in new[]{"modelData","faceData"})
            {
                if(!root.TryGetProperty(name,out var encoded)||encoded.ValueKind!=JsonValueKind.String)continue;
                var buffer=new byte[MaximumImageBytes];
                try
                {
                    if(!Convert.TryFromBase64String(encoded.GetString()??"",buffer,out var size)||size==0)throw new RequestRuleException("Dữ liệu khuôn mặt không hợp lệ.");
                    var jpeg=IsJpeg(buffer.AsSpan(0,size));
                    if(!jpeg&&name!="modelData")throw new RequestRuleException("Định dạng ảnh khuôn mặt không được hỗ trợ.");
                    frame.Data=buffer.AsSpan(0,size).ToArray();frame.Format=jpeg?"FaceJpeg":"FaceModel";
                }
                finally{CryptographicOperations.ZeroMemory(buffer);}
            }
            return;
        }
        if(bytes.StartsWith("<"u8))
        {
            using var stream=new MemoryStream(bytes.ToArray());using var reader=XmlReader.Create(stream,new(){DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=2097152});
            var doc=XDocument.Load(reader);string? Field(string name)=>doc.Descendants().FirstOrDefault(x=>x.Name.LocalName==name)?.Value;
            if(doc.Root?.Name.LocalName=="ResponseStatus")
            {if(Field("statusCode") is not ("0" or "1"))throw new DeviceCaptureEndedException();frame.Progress=0;return;}
            if(int.TryParse(Field("captureProgress"),out var progress)&&progress is >=0 and <=100)frame.Progress=progress;
            frame.Ended=Field("isCurRequestOver") is "true" or "1";
            if(int.TryParse(Field("faceQuality"),out var quality)&&quality is >=1 and <=100)frame.Quality=quality;
            frame.Resource=Field("faceDataUrl")??Field("faceURL");return;
        }
        throw new RequestRuleException("Định dạng phản hồi khuôn mặt chưa được hỗ trợ. Không lưu dữ liệu không xác minh.");
    }
    public static byte[] EnrollmentHttp(string employeeCode,byte[] image,string? name=null,bool replace=true)
    {
        if(!System.Text.RegularExpressions.Regex.IsMatch(employeeCode,"^[A-Za-z0-9_-]{1,32}$")||!IsJpeg(image)||image.Length>MaximumImageBytes)
            throw new RequestRuleException("Mã nhân viên hoặc ảnh khuôn mặt không hợp lệ.");
        var boundary="isup-face-"+Guid.NewGuid().ToString("N");
        var metadata=JsonSerializer.Serialize(new{faceLibType="blackFD",FDID="1",FPID=employeeCode,name=name??employeeCode});
        var prefix=Encoding.UTF8.GetBytes("--"+boundary+"\r\nContent-Disposition: form-data; name=\"FaceDataRecord\"\r\nContent-Type: application/json\r\n\r\n"+metadata+"\r\n--"+boundary+"\r\nContent-Disposition: form-data; name=\"img\"; filename=\"face.jpg\"\r\nContent-Type: image/jpeg\r\n\r\n");
        var suffix=Encoding.ASCII.GetBytes("\r\n--"+boundary+"--\r\n");
        var length=prefix.Length+image.Length+suffix.Length;
        var endpoint=replace?"PUT /ISAPI/Intelligent/FDLib/FDSetUp?format=json":"POST /ISAPI/Intelligent/FDLib/FaceDataRecord?format=json";
        var header=Encoding.ASCII.GetBytes(endpoint+" HTTP/1.1\r\nHost: isup-device\r\nContent-Type: multipart/form-data; boundary="+boundary+"\r\nContent-Length: "+length+"\r\nConnection: close\r\n\r\n");
        var request=new byte[header.Length+length];header.CopyTo(request,0);prefix.CopyTo(request,header.Length);image.CopyTo(request,header.Length+prefix.Length);suffix.CopyTo(request,header.Length+prefix.Length+image.Length);return request;
    }
}
