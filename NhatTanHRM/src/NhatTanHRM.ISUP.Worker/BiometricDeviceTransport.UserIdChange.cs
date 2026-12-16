using System.Text.Json;
using System.Text.Json.Nodes;
using NhatTanHRM.Services;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport
{
    private static readonly string[] UserReadOnlyFields=["employeeNo","numOfFP","numOfFace","numOfCard","lastModifyTime","lastModified"];
    private JsonElement ReadEmptyProfile(string id,long gen,string code,string expectedName)
    {
        var user=ReadUserForRename(id,gen,code);
        if(Required(user,"name").GetString()!=expectedName||Required(user,"userType").GetString()!="normal")throw new RequestRuleException("Tên hoặc loại hồ sơ trên máy đã thay đổi; chưa chuyển ID.");
        // Optional counters are not evidence of absence. The processor reads the
        // actual template slots and full card list before permitting deletion.
        if(user.TryGetProperty("password",out var password)&&!string.IsNullOrEmpty(password.GetString()))throw new RequestRuleException("Hồ sơ có mật khẩu; không tự chuyển ID.");
        if(user.TryGetProperty("localUIRight",out var local)&&local.ValueKind==JsonValueKind.True)throw new RequestRuleException("Hồ sơ có quyền quản trị tại máy; không tự chuyển ID.");
        return user;
    }
    public string ReadEmptyUserProfile(string id,long gen,string code,string expectedName)=>ReadEmptyProfile(id,gen,code,expectedName).GetRawText();
    private void VerifyEmptyCopy(string id,long gen,string code,string profile)
    {
        using var old=JsonDocument.Parse(profile);
        var actual=ReadEmptyProfile(id,gen,code,Required(old.RootElement,"name").GetString()!);
        foreach(var field in old.RootElement.EnumerateObject().Where(p=>!UserReadOnlyFields.Contains(p.Name)))
            if(!actual.TryGetProperty(field.Name,out var value)||!JsonElement.DeepEquals(value,field.Value))
                throw new RequestRuleException("Cấu hình hồ sơ đích khác hồ sơ cũ; giữ ID cũ để đối chiếu.");
    }
    public void CreateEmptyUserCopy(string id,long gen,string target,string profile)
    {
        if(ReadUser(id,gen,target)==null)
        {
            var body=JsonNode.Parse(profile)!.AsObject();
            foreach(var field in UserReadOnlyFields)body.Remove(field);
            body["employeeNo"]=target;
            Command(id,gen,"POST",Root+"UserInfo/Record?format=json",new{UserInfo=body});
        }
        VerifyEmptyCopy(id,gen,target,profile);
    }
    public void DeleteEmptyUserCopy(string id,long gen,string source,string profile)
    {
        if(ReadUser(id,gen,source)==null)return;
        VerifyEmptyCopy(id,gen,source,profile);
        Command(id,gen,"PUT",Root+"UserInfo/Delete?format=json",new{UserInfoDelCond=new{EmployeeNoList=new[]{new{employeeNo=source}}}});
    }
}
