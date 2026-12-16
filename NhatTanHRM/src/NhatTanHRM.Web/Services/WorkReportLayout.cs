using System.Text.Json;
using NhatTanHRM.Models;
namespace NhatTanHRM.Services;

public sealed class WorkReportLayout
{
    public string Tab { get; set; } = "overview";
    public WorkAnalyticsWidget[] Widgets { get; set; } = Names.Keys.Select(k=>new WorkAnalyticsWidget(k,true,k=="metrics"?12:6)).ToArray();
    public WorkTableColumn[] Columns { get; set; } = ColumnNames.Keys.Select(k=>new WorkTableColumn(k,k=="name"?260:140,true)).ToArray();
    public static readonly Dictionary<string,string> Names = new(){
        ["metrics"]="Chỉ số chính",["status"]="Phân bố trạng thái",["timeline"]="Công việc theo thời gian",["deadline"]="Kết quả theo thời hạn",
        ["branch"]="Tiến độ theo chi nhánh",["employee"]="Tiến độ theo nhân viên",["review"]="Kết quả nghiệm thu",
        ["open"]="Công việc đang mở",["progress"]="Tiến độ trung bình việc lá",["overdue"]="Công việc quá hạn",["priority"]="Mức độ ưu tiên",
        ["department"]="Tiến độ theo phòng ban",["workspace"]="Tiến độ theo không gian chung",["results"]="Kết quả công việc",
        ["quality"]="Chất lượng nghiệm thu",["rating"]="Phân bố điểm 1–5",["ratingTime"]="Điểm trung bình theo thời gian",
        ["ratingEmployee"]="Điểm theo nhân viên",["ratingBranch"]="Điểm theo chi nhánh",["ratingWorkspace"]="Điểm theo không gian chung"};
    public static readonly Dictionary<string,string> ColumnNames = new(){["name"]="Đối tượng",["total"]="Tổng bản ghi",["leaves"]="Việc lá",["openLeaves"]="Lá đang mở",["completed"]="Hoàn thành",["overdue"]="Quá hạn",["progress"]="Tiến độ TB lá"};
    public static string[] ForTab(string tab)=>tab switch {
        "progress"=>["timeline","open","progress","overdue","deadline","priority","branch","department","employee","workspace"],
        "results"=>["results","review","quality","rating","ratingTime","ratingEmployee","ratingBranch","ratingWorkspace"],
        "details" or "employees" or "workspaces" or "groups"=>[],_=>["metrics","status","timeline","deadline","branch","employee","review"]};
    public bool Shows(string id)=>Widgets.Any(w=>w.Id==id && w.Enabled && !w.Collapsed);
    public static WorkReportLayout Parse(string? json)
    {
        try{
            var layout=string.IsNullOrWhiteSpace(json)?new():JsonSerializer.Deserialize<WorkReportLayout>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new JsonException();
            if(json?.Length>10000 || layout.Tab is not ("overview" or "progress" or "results" or "details" or "employees" or "workspaces" or "groups") || layout.Widgets==null || layout.Columns==null ||
                layout.Widgets.Length!=Names.Count || layout.Widgets.Any(w=>w==null || !Names.ContainsKey(w.Id) || w.Size is not (4 or 6 or 12)) || layout.Widgets.Select(w=>w.Id).Distinct().Count()!=Names.Count ||
                layout.Columns.Length!=ColumnNames.Count || layout.Columns.Any(c=>c==null || !ColumnNames.ContainsKey(c.Id) || c.Width is <50 or >600) || layout.Columns.Select(c=>c.Id).Distinct().Count()!=ColumnNames.Count || !layout.Columns.Any(c=>c.Id=="name" && c.Visible))throw new JsonException();
            layout.Columns=layout.Columns.OrderBy(c=>c.Id=="name"?0:1).ToArray();return layout;
        }catch(JsonException){throw new RequestRuleException("Cấu hình báo cáo không hợp lệ.");}
    }
}
