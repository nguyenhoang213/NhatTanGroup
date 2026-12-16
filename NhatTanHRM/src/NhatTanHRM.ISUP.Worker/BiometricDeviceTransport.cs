using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport(CmsWorker cms,DeviceSessionManager sessions,FaceImageTransfer? faceImages=null):IBiometricDeviceTransport
{
    private const string Root="/ISAPI/AccessControl/";
    private static readonly AsyncLocal<CancellationToken> cancellation=new();
    internal static CancellationToken CurrentCancellation=>cancellation.Value;
    public IDisposable BeginOperation(CancellationToken ct)
    {var previous=cancellation.Value;cancellation.Value=ct;return new CancellationScope(()=>cancellation.Value=previous);}
    private sealed class CancellationScope(Action restore):IDisposable {public void Dispose()=>restore();}
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string,long> probed=new(StringComparer.Ordinal);
    public bool IsProbeCurrent(string deviceId)=>probed.TryGetValue(deviceId,out var generation)&&sessions.TryGetOnline(deviceId,out var session)&&session.Generation==generation;
    public long Generation(string deviceId)=>sessions.TryGetOnline(deviceId,out var session)?session.Generation:throw new RequestRuleException("Thiết bị đang offline.");
    private T Exchange<T>(string id,long gen,string method,string path,object? body,Func<byte[],int,T> parse,uint timeout=5000)
        =>cms.BiometricExchange(id,gen,method,path,body==null?null:JsonSerializer.Serialize(body),timeout,parse);
    private T Json<T>(string id,long gen,string method,string path,object? body,Func<JsonElement,T> parse)
        =>Exchange(id,gen,method,path,body,(bytes,count)=>
        {
            try {using var json=JsonDocument.Parse(bytes.AsMemory(0,count));return parse(json.RootElement);}
            catch(JsonException){throw new RequestRuleException("Thiết bị trả cấu trúc JSON không được hỗ trợ.");}
            catch(RequestRuleException error){throw new RequestRuleException(method+" "+path+": "+error.Message);}
        });
    private static bool Flag(JsonElement node,string key)=>node.TryGetProperty(key,out var x)&&(x.ValueKind==JsonValueKind.True||x.ValueKind==JsonValueKind.String&&x.GetString()=="true");
    private static JsonElement Required(JsonElement node,string key)
    {
        if(node.TryGetProperty(key,out var value))return value;
        var status=node.TryGetProperty("ResponseStatus",out var nested)&&nested.ValueKind==JsonValueKind.Object?nested:node;
        var code=status.TryGetProperty("statusCode",out var number)&&number.TryGetInt32(out var numeric)?numeric.ToString():"không có";
        var sub=status.TryGetProperty("subStatusCode",out var text)&&text.ValueKind==JsonValueKind.String?text.GetString():null;
        var safeSub=sub is "notSupport" or "badJsonContent" or "badParameters" or "invalidOperation" or "userNotExist" or "employeeNoNotExist" or "parameterError" or "notFind" or "notFound"?sub:"không xác định";
        throw new RequestRuleException("Thiết bị không trả "+key+"; statusCode="+code+", subStatusCode="+safeSub+". Chưa xác nhận dữ liệu trên thiết bị.");
    }
    private XDocument Xml(string id,long gen,string path)
        =>cms.BiometricExchange(id,gen,"GET",path,null,5000,(bytes,count)=>
        {
            try {using var stream=new MemoryStream(bytes,0,count,false);using var reader=XmlReader.Create(stream,new(){DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=262144});return XDocument.Load(reader);}
            catch(XmlException){throw new RequestRuleException("Thiết bị trả cấu trúc XML không được hỗ trợ.");}
        });
    private static string Value(XDocument doc,string field)=>doc.Descendants().FirstOrDefault(x=>x.Name.LocalName==field)?.Value.Trim()??"";
    public BiometricDeviceCapability Probe(string id,long gen)
    {
        var info=Xml(id,gen,"/ISAPI/System/deviceInfo");
        if(info.Root?.Name.LocalName!="DeviceInfo")throw new RequestRuleException("Không xác minh được danh tính thiết bị.");
        var cap=new BiometricDeviceCapability{Online=true,Model=Value(info,"model"),Firmware=Value(info,"firmwareVersion"),CheckedAt=DateTimeOffset.UtcNow};
        if(cap.Model.Length>80||cap.Firmware.Length>80)throw new RequestRuleException("Danh tính thiết bị không hợp lệ.");
        // Exact model/firmware family is the conservative compatibility boundary. Never assume all Hikvision templates are interchangeable.
        cap.CompatibilityKey=cap.Model+"/"+cap.Firmware;
        try
        {
            var access=Xml(id,gen,Root+"capabilities");
            var capture=Xml(id,gen,Root+"CaptureFingerPrint/capabilities");
            var finger=capture.Descendants().FirstOrDefault(x=>x.Name.LocalName=="fingerNo");
            cap.CaptureSupported=Value(access,"isSupportCaptureFingerPrint") is "true" or "1"&&
                capture.Root?.Name.LocalName=="CaptureFingerPrint"&&int.TryParse(finger?.Attribute("min")?.Value,out var lo)&&
                int.TryParse(finger?.Attribute("max")?.Value,out var hi)&&lo>=1&&hi<=10&&lo<=hi;
            if(cap.CaptureSupported){cap.FingerMin=int.Parse(finger!.Attribute("min")!.Value);cap.FingerMax=int.Parse(finger.Attribute("max")!.Value);}
        }
        catch(Exception e)when(e is RequestRuleException or InvalidOperationException){cap.CaptureSupported=false;}
        try
        {
            Json(id,gen,"GET",Root+"FingerPrintCfg/capabilities?format=json",null,node=>
            {
                var cfg=Required(node,"FingerPrintCfg");
                cap.EnrollmentSupported=true;cap.EnrollmentMode=Flag(cfg,"isSupportSetUp")?"Setup":"Download";
                cap.OverwriteSupported=Flag(cfg,"isSupportFingerCover");cap.DeleteSupported=cap.EnrollmentMode=="Setup";
                if(cfg.TryGetProperty("fingerPrintID",out var limits)&&limits.TryGetProperty("@min",out var min)&&limits.TryGetProperty("@max",out var max)&&
                    min.TryGetInt32(out var lo)&&max.TryGetInt32(out var hi)&&lo>=1&&hi<=10&&lo<=hi)
                {cap.FingerMin=lo;cap.FingerMax=hi;}
                return true;
            });
            if(!cap.DeleteSupported) cap.DeleteSupported=Json(id,gen,"GET",Root+"FingerPrint/Delete/capabilities?format=json",null,node=>
            {
                var del=Required(node,"FingerPrintDelete");
                return del.TryGetProperty("EmployeeNoDetail",out var detail)&&detail.TryGetProperty("fingerPrintID",out _)&&
                    del.TryGetProperty("mode",out var mode)&&mode.TryGetProperty("@opt",out var opts)&&
                    (opts.GetString()??"").Split(',').Contains("byEmployeeNo");
            });
        }
        catch(Exception e)when(e is RequestRuleException or InvalidOperationException){/* Optional unsupported module. */}
        cap.Message=cap.CaptureSupported?"Hỗ trợ thu thập vân tay.":"Chưa xác nhận hỗ trợ thu thập vân tay.";
        ProbeFace(id,gen,cap);
        if(Generation(id)!=gen)throw new RequestRuleException("Thiết bị đã kết nối lại khi kiểm tra khả năng hỗ trợ.");
        probed[id]=gen;
        return cap;
    }
    public bool UserExists(string id,long gen,string code)=>ReadUser(id,gen,code)!=null;
    public DeviceUser? ReadUser(string id,long gen,string code)=>Json<DeviceUser?>(id,gen,"POST",Root+"UserInfo/Search?format=json",
        new{UserInfoSearchCond=new{searchID=Guid.NewGuid().ToString("N")[..16],searchResultPosition=0,maxResults=1,EmployeeNoList=new[]{new{employeeNo=code}}}},node=>
        {
            var result=Required(node,"UserInfoSearch");
            if(result.TryGetProperty("totalMatches",out var total)&&total.GetInt32()==0)return null;
            var users=Required(result,"UserInfo");
            var found=users.EnumerateArray().Where(u=>u.TryGetProperty("employeeNo",out var n)&&n.GetString()==code).ToArray();
            if(found.Length!=1)throw new RequestRuleException("Máy không trả đúng một hồ sơ cho ID nhân viên đã yêu cầu. Chưa xác nhận chủ sở hữu ID.");
            if(!found[0].TryGetProperty("name",out var name)||name.ValueKind!=JsonValueKind.String||string.IsNullOrWhiteSpace(name.GetString()))
                throw new RequestRuleException("ID "+code+" trên máy đang trống tên nhân viên. Cần đối chiếu và đặt đúng tên tại máy trước khi đồng bộ hoặc thu mẫu; giữ nguyên dữ liệu đang có.");
            return new(code,name.GetString()!);
        });
    public IReadOnlyList<DeviceUser> ListUsers(string id,long gen)
    {
        var users=new List<DeviceUser>();var seen=new HashSet<string>(StringComparer.Ordinal);
        var search=Guid.NewGuid().ToString("N")[..16];int? expected=null;
        while(users.Count<=100000)
        {
            var page=Json(id,gen,"POST",Root+"UserInfo/Search?format=json",
                new{UserInfoSearchCond=new{searchID=search,searchResultPosition=users.Count,maxResults=100}},node=>
                {
                    var result=Required(node,"UserInfoSearch");
                    if(!result.TryGetProperty("totalMatches",out var n)||!n.TryGetInt32(out var total)||total is <0 or >100000)
                        throw new RequestRuleException("Máy không xác nhận tổng số nhân viên; không cấp ID khi danh sách chưa đầy đủ.");
                    if(total==0)return(Total:0,Rows:Array.Empty<DeviceUser>());
                    var list=Required(result,"UserInfo");
                    if(list.ValueKind!=JsonValueKind.Array)throw new RequestRuleException("Danh sách nhân viên trên máy không hợp lệ.");
                    return(Total:total,Rows:list.EnumerateArray().Select(u=>new DeviceUser(Required(u,"employeeNo").GetString()??"",Required(u,"name").GetString()??"")).ToArray());
                });
            if(expected.HasValue&&expected!=page.Total)throw new RequestRuleException("Danh sách ID trên máy đang thay đổi. Dừng cấp ID để đọc lại đầy đủ.");
            expected=page.Total;
            foreach(var user in page.Rows)
            {
                if(string.IsNullOrWhiteSpace(user.Code)||user.Code.Length>80||user.Name.Length>100||!seen.Add(user.Code))
                    throw new RequestRuleException("Danh sách ID trên máy bị lặp hoặc không hợp lệ. Không tự cấp ID.");
                users.Add(user);
            }
            if(users.Count==expected)return users;
            if(page.Rows.Length==0||users.Count>expected)throw new RequestRuleException("Chưa đọc đủ ID trên máy; không cấp ID từ danh sách thiếu.");
        }
        throw new RequestRuleException("Danh sách nhân viên vượt giới hạn kiểm tra ID an toàn.");
    }
    private static bool Accepted(JsonElement node)
    {
        if(node.TryGetProperty("ResponseStatus",out var wrapped)&&wrapped.ValueKind==JsonValueKind.Object)return Accepted(wrapped);
        if(node.TryGetProperty("statusCode",out var resultCode)&&resultCode.ToString()!="1")
        {
            var sub=node.TryGetProperty("subStatusCode",out var s)?s.GetString():null;
            var message=sub switch
            {
                "employeeNoAlreadyExist" or "employeeNoExist"=>"ID đã tồn tại trên máy. Không ghi đè nhân viên khác; giữ ID để đối chiếu.",
                "noFace" or "noface"=>"Máy không tìm thấy khuôn mặt trong ảnh. Chụp ảnh chính diện, đủ ánh sáng.",
                "multipleFaces"=>"Ảnh có nhiều khuôn mặt. Chỉ chụp một người.",
                "lowFaceQuality" or "faceSizeSmall"=>"Chất lượng hoặc kích thước khuôn mặt chưa đạt. Chụp lại gần hơn, đủ ánh sáng.",
                "deviceUserAlreadyExist" or "faceIDAlreadyExist"=>"Máy báo trùng nhân viên/khuôn mặt. Dừng để đối chiếu, không tự ghi đè.",
                "deviceCapacityFull" or "faceLibFull"=>"Bộ nhớ nhân viên hoặc khuôn mặt trên máy đã đầy.",
                _=>null
            };
            if(message!=null)throw new RequestRuleException(message);
        }
        if(node.TryGetProperty("statusCode",out var status)&&status.ValueKind==JsonValueKind.Number)return status.GetInt32()==1;
        if(node.TryGetProperty("FingerPrintStatus",out var fp))
        {
            if(fp.TryGetProperty("status",out var s))return s.GetString()=="success";
            if(fp.TryGetProperty("StatusList",out var list))return list.EnumerateArray().All(x=>
                x.TryGetProperty("cardReaderRecvStatus",out var code)&&code.ToString()=="1");
            return fp.TryGetProperty("totalStatus",out var t)&&t.ToString() is "0" or "1";
        }
        return false;
    }
    private void Command(string id,long gen,string method,string path,object body)
    {
        Json(id,gen,method,path,body,node=>
        {
            if(Accepted(node))return true;
            if(node.TryGetProperty("FingerPrintStatus",out var duplicate)&&duplicate.TryGetProperty("StatusList",out var statuses)&&statuses.ValueKind==JsonValueKind.Array)
            {
                var rows=statuses.EnumerateArray().ToArray();
                if(rows.Length==1&&rows[0].TryGetProperty("cardReaderRecvStatus",out var recv)&&recv.ToString()=="5"&&
                    rows[0].TryGetProperty("errorMsg",out var owner)&&owner.ValueKind==JsonValueKind.String&&BiometricIdentity.TryId(owner.GetString(),out _))
                    throw new DeviceFingerprintDuplicateException(owner.GetString()!);
            }
            var status=node.TryGetProperty("ResponseStatus",out var wrapped)&&wrapped.ValueKind==JsonValueKind.Object?wrapped:node;
            var code=status.TryGetProperty("statusCode",out var value)&&value.TryGetInt32(out var numeric)?numeric.ToString():"không có";
            var sub=status.TryGetProperty("subStatusCode",out var text)&&text.ValueKind==JsonValueKind.String?text.GetString():null;
            var known=sub is "badJsonContent" or "badParameters" or "parameterError" or "invalidOperation" or "notSupport" or "userNotExist" or "employeeNoNotExist" or "invalidContent" or "notEnoughMemory"?sub:"không xác định";
            var fingerprintStatus="";
            if(node.TryGetProperty("FingerPrintStatus",out var fp))
            {
                // Status metadata only: never include fingerData or the raw response.
                var fields=new List<string>();
                foreach(var key in new[]{"status","totalStatus"})
                    if(fp.TryGetProperty(key,out var v)&&System.Text.RegularExpressions.Regex.IsMatch(v.ToString(),"^[a-zA-Z0-9_ -]{1,64}$"))fields.Add(key+"="+v);
                if(fp.TryGetProperty("StatusList",out var list)&&list.ValueKind==JsonValueKind.Array)
                    foreach(var row in list.EnumerateArray())
                        if(row.TryGetProperty("cardReaderRecvStatus",out var v)&&System.Text.RegularExpressions.Regex.IsMatch(v.ToString(),"^[a-zA-Z0-9_ -]{1,64}$"))fields.Add("reader="+v);
                fingerprintStatus=" FingerPrintStatus: "+string.Join(",",fields)+".";
            }
            throw new RequestRuleException("Thiết bị từ chối thao tác; statusCode="+code+", subStatusCode="+known+"."+fingerprintStatus+" Chưa xác nhận thành công; ID đã cấp được giữ nguyên.");
        });
    }
    public void EnsureUser(string id,long gen,string code,string name)
    {
        var prior=ReadUser(id,gen,code);
        if(prior!=null)
        {
            if(BiometricIdentity.Normalize(prior.Name)!=BiometricIdentity.Normalize(name))
                throw new RequestRuleException("ID đã thuộc nhân viên khác trên máy. Không cập nhật hoặc ghi đè.");
            return;
        }
        // Never update an existing user's name, access rights, password or validity.
        Command(id,gen,"POST",Root+"UserInfo/Record?format=json",new{UserInfo=new{employeeNo=code,name,userType="normal",
            doorRight="1",RightPlan=new[]{new{doorNo=1,planTemplateNo="1"}},
            // Older attendance firmware rejects a new user without an explicit validity block.
            // Disabled validity means a normal long-term employee, without adding door/admin rights.
            Valid=new{enable=false,beginTime="2000-01-01T00:00:00",endTime="2037-12-31T23:59:59",timeType="local"}}});
        var created=ReadUser(id,gen,code);
        if(created==null||BiometricIdentity.Normalize(created.Name)!=BiometricIdentity.Normalize(name))throw new RequestRuleException("Chưa xác nhận tạo đúng nhân viên trên thiết bị; giữ nguyên ID để đối chiếu.");
        var record=ReadUserForRename(id,gen,code);
        if(!record.TryGetProperty("doorRight",out var rights)||rights.GetString()!="1")
            throw new RequestRuleException("Đã tạo hồ sơ nhưng máy chưa xác nhận quyền xác thực đầu đọc; giữ ID và mẫu để đối chiếu, chưa báo sẵn sàng chấm công.");
    }
    public CapturedBiometricTemplate Capture(string id,long gen,int slot,int timeoutSeconds,Action<int>? progress=null)
        =>slot==0?CaptureFace(id,gen,timeoutSeconds,progress):cms.BiometricExchange(id,gen,"POST",Root+"CaptureFingerPrint",BiometricProtocol.CaptureBody(slot),(uint)timeoutSeconds*1000,(bytes,count)=>
        {
            var template=new byte[16384];
            try
            {
                using var stream=new MemoryStream(bytes,0,count,false);
                using var reader=XmlReader.Create(stream,new(){DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=262144,IgnoreWhitespace=true});
                reader.MoveToContent();
                if(reader.LocalName!="CaptureFingerPrint")throw new RequestRuleException("Thiết bị đã kết thúc thu nhưng không trả mẫu hợp lệ.");
                var size=0;int? quality=null;int? returnedSlot=null;
                while(!reader.EOF)
                {
                    if(reader.NodeType!=XmlNodeType.Element){reader.Read();continue;}
                    if(reader.LocalName=="fingerData")
                    {
                        int n;while((n=reader.ReadElementContentAsBase64(template,size,template.Length-size))>0)
                        {size+=n;if(size==template.Length)throw new RequestRuleException("Mẫu vượt kích thước được hỗ trợ.");}
                    }
                    else if(reader.LocalName=="fingerPrintQuality"){var q=reader.ReadElementContentAsInt();if(q is >=1 and <=100)quality=q;}
                    else if(reader.LocalName=="fingerNo")returnedSlot=reader.ReadElementContentAsInt();
                    else reader.Read();
                }
                if(size==0||returnedSlot!=slot)throw new RequestRuleException("Thiết bị không trả mẫu đúng vị trí ngón tay.");
                return new CapturedBiometricTemplate(template.AsSpan(0,size).ToArray(),quality);
            }
            catch(XmlException){throw new RequestRuleException("Không đọc được phản hồi thu thập của thiết bị.");}
            finally{CryptographicOperations.ZeroMemory(template);}
        });
    public (bool Exists,bool Matches) Inspect(string id,long gen,string code,int slot,byte[]? expected)
    {
        // Several firmwares reject template queries for users not yet created.
        // Confirmed absence is not an enrollment failure and must not force an
        // unsafe user overwrite just to stage a new employee's capture.
        if(ReadUser(id,gen,code)==null)return(false,false);
        return slot==0?InspectFace(id,gen,code,expected):Json(id,gen,"POST",Root+"FingerPrintUpload?format=json",new{FingerPrintCond=new{searchID=Guid.NewGuid().ToString("N")[..16],employeeNo=code,cardReaderNo=1,fingerPrintID=slot}},node=>
        {
            var result=Required(node,"FingerPrintInfo");
            if(result.TryGetProperty("status",out var status)&&status.GetString()=="NoFP")return(false,false);
            if(!result.TryGetProperty("FingerPrintList",out var list))throw new RequestRuleException("Không xác minh được vân tay trên thiết bị.");
            if(list.ValueKind==JsonValueKind.Array&&list.GetArrayLength()==0&&(!result.TryGetProperty("status",out var emptyStatus)||emptyStatus.GetString() is "success" or "NoFP" or "OK"))return(false,false);
            foreach(var finger in list.EnumerateArray())
            {
                if(!finger.TryGetProperty("fingerPrintID",out var n)||n.GetInt32()!=slot)continue;
                if(expected==null)return(true,false);
                var data=new byte[16384];
                try
                {
                    var encoded=Required(finger,"fingerData").GetString()??"";
                    if(!Convert.TryFromBase64String(encoded,data,out var written))throw new RequestRuleException("Mẫu đọc lại không hợp lệ.");
                    return(true,CryptographicOperations.FixedTimeEquals(expected,data.AsSpan(0,written)));
                }
                finally{CryptographicOperations.ZeroMemory(data);}
            }
            if(result.TryGetProperty("status",out status)&&status.GetString()=="NoFP")return(false,false);
            throw new RequestRuleException("Thiết bị không xác nhận đúng vị trí vân tay.");
        });
    }
    public void Write(string id,long gen,string code,int slot,byte[] template,BiometricDeviceCapability cap)
    {
        if(slot==0){WriteFace(id,gen,code,template,cap);return;}
        Command(id,gen,"POST",Root+(cap.EnrollmentMode=="Setup"?"FingerPrint/SetUp":"FingerPrintDownload")+"?format=json",
            new{FingerPrintCfg=new{employeeNo=code,enableCardReader=new[]{1},fingerPrintID=slot,fingerType="normalFP",fingerData=Convert.ToBase64String(template)}});
    }
    public void Delete(string id,long gen,string code,int slot,BiometricDeviceCapability cap)
    {
        if(slot==0){DeleteFace(id,gen,code,cap);return;}
        if(cap.EnrollmentMode=="Setup")Command(id,gen,"POST",Root+"FingerPrint/SetUp?format=json",
            new{FingerPrintCfg=new{employeeNo=code,enableCardReader=new[]{1},fingerPrintID=slot,fingerType="normalFP",deleteFingerPrint=true}});
        else Command(id,gen,"PUT",Root+"FingerPrint/Delete?format=json",
            new{FingerPrintDelete=new{mode="byEmployeeNo",EmployeeNoDetail=new{employeeNo=code,enableCardReader=new[]{1},fingerPrintID=new[]{slot}}}});
    }
}
