using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskMetadataPolicy
{
    public static bool CanSelect(WorkTask task,int actor,WorkTaskStatus status)
    {
        try{
            if(task.Status==status){if(task.AssignedToEmployeeId!=actor)return false;WorkTaskWorkflowPolicy.StructureChange(task);WorkTaskWorkflowPolicy.Accepted(task);}
            else WorkTaskWorkflowPolicy.Transition(task,actor,status,"Chọn trạng thái",5);
            return true;
        }catch(RequestRuleException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    public static void Appearance(string name, string color)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length>80 || !Regex.IsMatch(color,"^#[0-9a-fA-F]{6}$"))
            throw new RequestRuleException("Nhập tên tối đa 80 ký tự và màu hợp lệ.");
    }
    // Field types and canonical status mappings are immutable. Retire and create a new definition instead.
    public static void Mapping(WorkTaskStatus previous,WorkTaskStatus next,bool existing)
    {
        if(!Enum.IsDefined(next) || existing && previous!=next) throw new RequestRuleException("Không đổi ánh xạ trạng thái đã tạo. Hãy lưu trữ và tạo trạng thái mới.");
    }
    public static bool HasValue(WorkTaskFieldValue value)=>value.TextValue!=null || value.NumberValue.HasValue || value.DateValue.HasValue || value.BooleanValue.HasValue || value.EmployeeId.HasValue || value.OptionIdsJson is not (null or "[]");
    public static WorkTaskFieldValue Parse(WorkCustomFieldDefinition field,string? raw,IEnumerable<int>? retainedOptions=null)
    {
        var v=new WorkTaskFieldValue{FieldId=field.Id,FieldVersion=field.Version};
        raw=raw?.Trim(); if(string.IsNullOrEmpty(raw))return v;
        if(raw.Length>4000)throw new RequestRuleException("Giá trị trường vượt quá 4.000 ký tự.");
        bool Bad()=>throw new RequestRuleException("Giá trị không hợp lệ cho trường “"+field.Name+"”.");
        switch(field.Type){
            case WorkCustomFieldType.Text: if(raw.Length>250)Bad();v.TextValue=raw;break;
            case WorkCustomFieldType.LongText:v.TextValue=raw;break;
            case WorkCustomFieldType.Number: case WorkCustomFieldType.Money:
                // HTML number inputs use invariant decimal notation. Reject ambiguous thousands/culture separators.
                if(!decimal.TryParse(raw,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var n) || Math.Abs(n)>99999999999999m || decimal.Round(n,field.Type==WorkCustomFieldType.Money?2:4)!=n)Bad();
                v.NumberValue=n;break;
            case WorkCustomFieldType.Date:
                if(!System.DateTime.TryParseExact(raw,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var d))Bad();v.DateValue=d;break;
            case WorkCustomFieldType.DateTime:
                if(!DateTimeOffset.TryParseExact(raw,["yyyy-MM-dd'T'HH:mmzzz","yyyy-MM-dd'T'HH:mm:sszzz"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var at))Bad();v.DateValue=at.UtcDateTime;break;
            case WorkCustomFieldType.Boolean:if(!bool.TryParse(raw,out var b))Bad();v.BooleanValue=b;break;
            case WorkCustomFieldType.Employee:if(!int.TryParse(raw,out var id)||id<1)Bad();v.EmployeeId=id;break;
            case WorkCustomFieldType.Url:
                if(!Uri.TryCreate(raw,UriKind.Absolute,out var uri)||uri.Scheme is not ("https" or "http"))Bad();v.TextValue=raw;break;
            case WorkCustomFieldType.SingleSelect:case WorkCustomFieldType.MultiSelect:
                var chunks=raw.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
                if(chunks.Length is <1 or >100 || field.Type==WorkCustomFieldType.SingleSelect && chunks.Length!=1)Bad();
                var ids=new List<int>();foreach(var chunk in chunks){if(!int.TryParse(chunk,out var option)||ids.Contains(option)||!field.Options.Any(o=>o.Id==option && (!o.IsArchived || retainedOptions?.Contains(option)==true)))Bad();ids.Add(option);}
                v.OptionIdsJson=JsonSerializer.Serialize(ids.Order());break;
            default:Bad();break;
        }
        return v;
    }
    public static string Raw(WorkTaskFieldValue v,WorkCustomFieldType type)=>v.TextValue ?? v.NumberValue?.ToString(CultureInfo.InvariantCulture) ??
        (v.DateValue.HasValue?(type==WorkCustomFieldType.Date?v.DateValue.Value.ToString("yyyy-MM-dd"):DateTime.SpecifyKind(v.DateValue.Value,DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm+00:00")):null) ??
        v.BooleanValue?.ToString().ToLowerInvariant() ?? v.EmployeeId?.ToString() ?? (v.OptionIdsJson==null?"":string.Join(',',JsonSerializer.Deserialize<int[]>(v.OptionIdsJson)??[]));
    public static void Dependency(int predecessor,int successor,IEnumerable<(int From,int To)> edges)
    {
        if(predecessor==successor)throw new RequestRuleException("Công việc không thể phụ thuộc chính mình.");
        var graph=edges.ToLookup(e=>e.From,e=>e.To);var seen=new HashSet<int>();var stack=new Stack<int>();stack.Push(successor);
        while(stack.TryPop(out var node)){if(node==predecessor)throw new RequestRuleException("Quan hệ phụ thuộc tạo vòng lặp.");if(seen.Add(node))foreach(var target in graph[node])stack.Push(target);}
    }
    public static void Start(bool unfinished)
    {
        if(unfinished)throw new RequestRuleException("Cần hoàn tất tất cả công việc tiền nhiệm trước khi bắt đầu hoặc hoàn thành.");
    }
    public static string TypeName(WorkCustomFieldType type)=>type switch{
        WorkCustomFieldType.Text=>"Văn bản ngắn",WorkCustomFieldType.LongText=>"Văn bản dài",WorkCustomFieldType.Number=>"Số",WorkCustomFieldType.Money=>"Tiền",
        WorkCustomFieldType.Date=>"Ngày",WorkCustomFieldType.DateTime=>"Ngày giờ",WorkCustomFieldType.Boolean=>"Có/không",WorkCustomFieldType.SingleSelect=>"Chọn một",
        WorkCustomFieldType.MultiSelect=>"Chọn nhiều",WorkCustomFieldType.Employee=>"Nhân viên",WorkCustomFieldType.Url=>"Đường dẫn",_=>""};
}
