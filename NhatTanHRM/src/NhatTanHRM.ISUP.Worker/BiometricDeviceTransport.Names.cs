using System.Text.Json;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport
{
    public void ActivateAttendanceAccess(string id,long gen,string code,string expectedName)
    {
        var before=ReadUserForRename(id,gen,code);
        if(Required(before,"name").GetString()!=expectedName||Required(before,"userType").GetString()!="normal")
            throw new RequestRuleException("Chủ sở hữu hoặc loại nhân viên đã thay đổi; không cấp quyền.");
        var rights=before.TryGetProperty("doorRight",out var oldRights)?oldRights.GetString():null;
        if(rights=="1"&&before.TryGetProperty("RightPlan",out var priorPlan)&&priorPlan.ValueKind==JsonValueKind.Array&&
            priorPlan.EnumerateArray().Any(x=>x.TryGetProperty("doorNo",out var number)&&number.GetInt32()==1&&x.TryGetProperty("planTemplateNo",out var template)&&template.GetString()=="1"))return;
        if(!string.IsNullOrWhiteSpace(rights))throw new RequestRuleException("Nhân viên đã có cấu hình quyền trên máy; không tự thay cấu hình đang có.");
        var hasExisting=before.TryGetProperty("RightPlan",out var existing)&&existing.ValueKind==JsonValueKind.Array&&existing.GetArrayLength()>0;
        var requestedPlans=new List<object>();var foundReader=false;
        if(hasExisting)foreach(var plan in existing.EnumerateArray())
        {
            if(Required(plan,"doorNo").GetInt32()!=1){requestedPlans.Add(plan);continue;}
            foundReader=true;var template=Required(plan,"planTemplateNo").GetString();
            if(!string.IsNullOrEmpty(template)&&template!="1")throw new RequestRuleException("Đầu đọc đã có lịch quyền riêng; cần đối chiếu tại máy.");
            var preserved=plan.EnumerateObject().ToDictionary(p=>p.Name,p=>(object)p.Value);
            preserved["planTemplateNo"]="1";requestedPlans.Add(preserved);
        }
        if(!foundReader)requestedPlans.Add(new{doorNo=1,planTemplateNo="1"});
        var fields=new Dictionary<string,object>{{"employeeNo",code},{"userType","normal"},{"doorRight","1"},{"RightPlan",new[]{new{doorNo=1,planTemplateNo="1"}}}};
        fields["RightPlan"]=requestedPlans;
        if(before.TryGetProperty("Valid",out var validity))fields["Valid"]=validity;
        Command(id,gen,"PUT",Root+"UserInfo/Modify?format=json",new{UserInfo=fields});
        var after=ReadUserForRename(id,gen,code);
        if(Required(after,"name").GetString()!=expectedName||Required(after,"doorRight").GetString()!="1")
            throw new RequestRuleException("Máy chưa xác nhận đúng hồ sơ và quyền đầu đọc.");
        var plans=Required(after,"RightPlan");
        if(plans.ValueKind!=JsonValueKind.Array||!plans.EnumerateArray().Any(x=>Required(x,"doorNo").GetInt32()==1&&Required(x,"planTemplateNo").GetString()=="1"))
            throw new RequestRuleException("Máy chưa xác nhận lịch xác thực đầu đọc 1.");
        foreach(var field in new[]{"userType","Valid","localUIRight","localUIUserType","password","userVerifyMode","belongGroup","closeDelayEnabled","maxOpenDoorTime","doubleLockRight"})
        {
            var had=before.TryGetProperty(field,out var old);var has=after.TryGetProperty(field,out var current);
            if(had!=has||had&&!JsonElement.DeepEquals(old,current))throw new RequestRuleException("Cấu hình khác trên máy đã thay đổi; dừng để đối chiếu.");
        }
    }
    public string? RecognitionStatus(string id,long gen,string code,int slot)
    {
        var person=ReadUserForRename(id,gen,code);
        var rights=person.TryGetProperty("doorRight",out var door)&&door.ValueKind==JsonValueKind.String?door.GetString():null;
        var mode=person.TryGetProperty("userVerifyMode",out var verify)&&verify.ValueKind==JsonValueKind.String?verify.GetString():null;
        var valid=person.TryGetProperty("Valid",out var validity)&&validity.ValueKind==JsonValueKind.Object?validity:default;
        var timed=valid.ValueKind==JsonValueKind.Object&&valid.TryGetProperty("enable",out var enabled)&&enabled.ValueKind==JsonValueKind.True;
        var count=person.TryGetProperty("numOfFP",out var fingers)&&fingers.ValueKind==JsonValueKind.Number?fingers.GetInt32().ToString():"chưa rõ";
        var safeMode=mode!=null&&System.Text.RegularExpressions.Regex.IsMatch(mode,"^[A-Za-z]{1,64}$")?mode:"mặc định";
        var rightText=string.IsNullOrEmpty(rights)?"chưa gán":System.Text.RegularExpressions.Regex.IsMatch(rights,"^[0-9,]{1,32}$")?rights:"chưa rõ";
        var planText="chưa rõ";
        if(person.TryGetProperty("RightPlan",out var plans)&&plans.ValueKind==JsonValueKind.Array)
            planText=string.Join(',',plans.EnumerateArray().Take(3).Select(x=>x.TryGetProperty("doorNo",out var n)&&n.TryGetInt32(out var number)&&x.TryGetProperty("planTemplateNo",out var p)&&p.ValueKind==JsonValueKind.String&&System.Text.RegularExpressions.Regex.IsMatch(p.GetString()??"","^[0-9,]{0,24}$")?number+":"+p.GetString():"không rõ"));
        return "Số mẫu máy báo: "+count+"; quyền đầu đọc/cửa: "+rightText+"; lịch: "+planText+"; xác thực: "+safeMode+"; hiệu lực: "+(timed?"có giới hạn":"dài hạn")+".";
    }
    private JsonElement ReadUserForRename(string id,long gen,string code)=>Json(id,gen,"POST",Root+"UserInfo/Search?format=json",
        new{UserInfoSearchCond=new{searchID=Guid.NewGuid().ToString("N"),searchResultPosition=0,maxResults=2,EmployeeNoList=new[]{new{employeeNo=code}}}},root=>
        {
            var result=Required(root,"UserInfoSearch");
            if(Required(result,"totalMatches").GetInt32()!=1)throw new RequestRuleException("Chưa xác định được duy nhất hồ sơ cần đổi tên trên máy.");
            var users=Required(result,"UserInfo").EnumerateArray().ToArray();
            if(users.Length!=1||Required(users[0],"employeeNo").GetString()!=code)throw new RequestRuleException("Máy trả sai ID; không đổi tên.");
            return users[0].Clone();
        });

    public void RenameUser(string id,long gen,string code,string expectedName,string name)
    {
        var before=ReadUserForRename(id,gen,code);
        if(Required(before,"name").GetString()!=expectedName)throw new RequestRuleException("Tên trên máy vừa thay đổi; dừng để đối chiếu chủ sở hữu.");
        var userType=Required(before,"userType").GetString();
        if(userType is not ("normal" or "visitor" or "blackList"))throw new RequestRuleException("Chưa xác nhận được loại tài khoản trên máy; không đổi tên.");
        var fields=new Dictionary<string,object>{{"employeeNo",code},{"name",name},{"userType",userType!}};
        if(before.TryGetProperty("Valid",out var validity))fields["Valid"]=validity;
        Command(id,gen,"PUT",Root+"UserInfo/Modify?format=json",new{UserInfo=fields});
        var after=ReadUserForRename(id,gen,code);
        if(Required(after,"name").GetString()!=name)throw new RequestRuleException("Máy chưa lưu đúng họ tên có dấu. Không báo đồng bộ thành công; kiểm tra hỗ trợ tiếng Việt của máy.");
        foreach(var field in new[]{"userType","Valid","doorRight","RightPlan","localUIRight","localUIUserType","password","userVerifyMode","belongGroup","closeDelayEnabled","maxOpenDoorTime","doubleLockRight"})
        {
            var had=before.TryGetProperty(field,out var old);var has=after.TryGetProperty(field,out var current);
            if(had!=has||had&&!JsonElement.DeepEquals(old,current))throw new RequestRuleException("Máy trả cấu hình quyền khác sau cập nhật tên; dừng đồng bộ để kiểm tra tại máy.");
        }
    }
}
