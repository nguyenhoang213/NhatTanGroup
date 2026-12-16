using System.Text.Json;
namespace NhatTanHRM.Services;

public sealed record WorkAnalyticsWidget(string Id,bool Enabled,int Size=6,bool Collapsed=false);
public sealed class WorkAnalyticsLayout
{
    public string Tab { get; set; }="overview";
    public bool Collapsed { get; set; }
    public WorkAnalyticsWidget[] Widgets { get; set; }=Defaults();
    public WorkTableColumn[] Columns { get; set; }=DefaultColumns();
    public static readonly Dictionary<string,string> WidgetNames=new(){["stats"]="Thống kê tổng quan",["status"]="Trạng thái công việc",["timeline"]="Tiến độ theo thời gian",["branch"]="Tiến độ theo chi nhánh",["workspace"]="Tiến độ theo nhóm",["employee"]="Khối lượng công việc nhân viên",["overdue"]="Công việc quá hạn",["priority"]="Mức độ ưu tiên",["onTime"]="Tỷ lệ hoàn thành đúng hạn",["attention"]="Công việc cần chú ý"};
    public static readonly Dictionary<string,string> ColumnNames=new(){["title"]="Tên công việc",["assignee"]="Người phụ trách",["creator"]="Người giao",["source"]="Không gian / Nhóm",["priority"]="Ưu tiên",["due"]="Deadline",["progress"]="Tiến độ",["status"]="Trạng thái",["actions"]="Thao tác",["branch"]="Chi nhánh",["department"]="Phòng ban",["created"]="Ngày tạo",["start"]="Ngày bắt đầu",["completed"]="Ngày hoàn thành",["labels"]="Nhãn",["checklist"]="Checklist",["collaborators"]="Người tham gia",["followers"]="Người theo dõi",["reviewer"]="Người nghiệm thu",["recurring"]="Công việc lặp lại"};
    public static WorkAnalyticsWidget[] Defaults()=>WidgetNames.Keys.Select(k=>new WorkAnalyticsWidget(k,k is "stats" or "status" or "timeline" or "branch",k is "stats" or "branch"?12:6)).ToArray();
    public static WorkTableColumn[] DefaultColumns()=>ColumnNames.Keys.Select(k=>new WorkTableColumn(k,k=="title"?300:k=="actions"?60:155,Array.IndexOf(ColumnNames.Keys.ToArray(),k)<9)).ToArray();
    public bool Shows(string id)=>!Collapsed && Widgets.Any(w=>w.Id==id && w.Enabled && !w.Collapsed);
    public static WorkAnalyticsLayout Read(string? json){try{return Parse(json);}catch(RequestRuleException){return new();}}
    public static WorkAnalyticsLayout Parse(string? json)
    {
        if(string.IsNullOrWhiteSpace(json))return new();
        if(json.Length>16000)throw new RequestRuleException("Cấu hình Dashboard quá dài.");
        try{
            var value=JsonSerializer.Deserialize<WorkAnalyticsLayout>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new JsonException();
            if(value.Tab is not ("overview" or "all" or "groups" or "employees") || value.Widgets==null || value.Columns==null || value.Widgets.Length!=10 ||
                value.Widgets.Any(w=>w==null || string.IsNullOrEmpty(w.Id)) || value.Widgets.Select(w=>w.Id).Distinct().Count()!=10 || value.Widgets.Any(w=>!WidgetNames.ContainsKey(w.Id) || w.Size is not (4 or 6 or 12)) ||
                value.Columns.Length is <1 or >100 || value.Columns.Any(c=>c==null || string.IsNullOrEmpty(c.Id)) || value.Columns.Select(c=>c.Id).Distinct().Count()!=value.Columns.Length ||
                value.Columns.Any(c=>!(ColumnNames.ContainsKey(c.Id) || c.Id.StartsWith("field_") && int.TryParse(c.Id[6..],out var id) && id>0) || c.Width is <50 or >600) ||
                !value.Columns.Any(c=>c.Id=="title" && c.Visible))throw new JsonException();
            value.Columns=value.Columns.Concat(DefaultColumns().Where(d=>value.Columns.All(c=>c.Id!=d.Id))).ToArray();
            value.Columns=value.Columns.Where(c=>c.Id=="title").Concat(value.Columns.Where(c=>c.Id!="title")).ToArray();
            return value;
        }catch(JsonException){throw new RequestRuleException("Cấu hình Dashboard không hợp lệ.");}
    }
}
