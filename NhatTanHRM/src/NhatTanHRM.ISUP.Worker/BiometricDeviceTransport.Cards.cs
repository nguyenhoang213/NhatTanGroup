using System.Text.Json;
using NhatTanHRM.Services;
using NhatTanHRM.Services.Biometrics;

namespace NhatTanHRM.ISUP.Worker;

public sealed partial class BiometricDeviceTransport
{
    private IReadOnlyList<DeviceAttendanceCard> SearchCards(string id,long gen,string? employee,string? number)
    {
        var result=new List<DeviceAttendanceCard>();var search=Guid.NewGuid().ToString("N");int? expected=null;
        for(var page=0;page<501;page++)
        {
            var condition=new Dictionary<string,object>{{"searchID",search},{"searchResultPosition",result.Count},{"maxResults",30}};
            if(employee!=null)condition["EmployeeNoList"]=new[]{new{employeeNo=employee}};
            if(number!=null)condition["CardNoList"]=new[]{new{cardNo=number}};
            var response=Json<(int Total,string Status,List<DeviceAttendanceCard> Cards)>(id,gen,"POST",Root+"CardInfo/Search?format=json",new{CardInfoSearchCond=condition},root=>
            {
                var info=Required(root,"CardInfoSearch");var total=Required(info,"totalMatches").GetInt32();
                var state=Required(info,"responseStatusStrg").GetString()??"";var rows=new List<DeviceAttendanceCard>();
                if(info.TryGetProperty("CardInfo",out var list))foreach(var item in list.EnumerateArray())
                    rows.Add(new(AttendanceCardNumbers.Normalize(Required(item,"cardNo").GetString()),Required(item,"employeeNo").GetString()??"",Required(item,"cardType").GetString()??""));
                if(Required(info,"numOfMatches").GetInt32()!=rows.Count)throw new RequestRuleException("Số lượng thẻ máy trả không khớp.");
                return(total,state,rows);
            });
            if(response.Total<0||response.Total>15000||expected!=null&&expected!=response.Total)throw new RequestRuleException("Danh sách thẻ trên máy đang thay đổi; đọc lại.");
            expected=response.Total;
            foreach(var card in response.Cards)
            {
                if(employee!=null&&!AttendanceCardNumbers.SameEmployee(employee,card.EmployeeCode)||number!=null&&number!=card.Number||result.Any(x=>x.Number==card.Number))
                    throw new RequestRuleException("Máy trả sai bộ lọc hoặc thẻ trùng; dừng để bảo vệ chủ thẻ.");
                result.Add(card);
            }
            if(result.Count==expected&&response.Status is "OK" or "NO MATCH")return result;
            if(response.Status!="MORE"||response.Cards.Count==0||result.Count>=expected)throw new RequestRuleException("Máy chưa trả đầy đủ danh sách thẻ.");
        }
        throw new RequestRuleException("Danh sách thẻ vượt giới hạn an toàn.");
    }
    public IReadOnlyList<DeviceAttendanceCard> ReadCards(string id,long gen,string employeeCode)=>SearchCards(id,gen,employeeCode,null);
    public DeviceAttendanceCard? ReadCard(string id,long gen,string cardNumber)
    {
        var rows=SearchCards(id,gen,null,AttendanceCardNumbers.Normalize(cardNumber));
        if(rows.Count>1)throw new RequestRuleException("Một số thẻ có nhiều chủ trên máy. Không ghi hoặc xóa.");
        return rows.SingleOrDefault();
    }
    public void CreateCard(string id,long gen,string employeeCode,string cardNumber)
    {
        var number=AttendanceCardNumbers.Normalize(cardNumber);
        var current=ReadCard(id,gen,number);
        if(current!=null)
        {
            if(!AttendanceCardNumbers.SameEmployee(current.EmployeeCode,employeeCode))throw new RequestRuleException("Thẻ đang thuộc người khác; không ghi đè.");
            return;
        }
        // Record is create-only. Never use SetUp/Modify or turn duplicate checking off.
        Command(id,gen,"POST",Root+"CardInfo/Record?format=json",new{CardInfo=new{employeeNo=employeeCode,cardNo=number,cardType="normalCard",checkCardNo=true}});
    }
    public void DeleteCard(string id,long gen,string employeeCode,string cardNumber)
    {
        var number=AttendanceCardNumbers.Normalize(cardNumber);var current=ReadCard(id,gen,number);
        if(current==null)return;
        if(!AttendanceCardNumbers.SameEmployee(current.EmployeeCode,employeeCode))throw new RequestRuleException("Chủ thẻ trên máy đã thay đổi. Không xóa thẻ của người khác.");
        Command(id,gen,"PUT",Root+"CardInfo/Delete?format=json",new{CardInfoDelCond=new{CardNoList=new[]{new{cardNo=number}}}});
    }
}
