using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkReportSubjectGrouping
{
    public static readonly IReadOnlyDictionary<string,string> Options=new Dictionary<string,string>{
        ["source"]="Không gian",["group"]="Nhóm công việc",["status"]="Trạng thái",["assignee"]="Người phụ trách",
        ["priority"]="Mức ưu tiên",["deadline"]="Hạn xử lý",["none"]="Không nhóm"};

    public static IReadOnlyList<WorkPersonalDisplayGroup> Build(IReadOnlyList<WorkTaskListItem> tasks,string mode,DateTime now)
    {
        if(!Options.ContainsKey(mode))throw new RequestRuleException("Cách nhóm công việc không hợp lệ.");
        var all=tasks.ToDictionary(t=>t.Id);
        string Key(WorkTaskListItem t)=>mode switch{
            "none"=>"all","source"=>"source:"+(t.WorkspaceId??0),
            "group"=>"group:"+(t.WorkspaceId??0)+":"+(t.WorkGroupId??0),
            "status"=>"status:"+t.Status,"assignee"=>"employee:"+t.AssignedToEmployeeId,"priority"=>"priority:"+t.Priority,
            _=>WorkPersonalGrouping.Key(new(t.Id,t.ParentTaskId,null,t.WorkspaceId,t.Status,t.Priority,t.Progress,t.ChildCount==0,t.DueAt),"deadline",now)};
        string Name(WorkTaskListItem t)=>mode switch{
            "none"=>"Tất cả công việc","source"=>t.WorkspaceName??"Cá nhân",
            "group"=>(t.WorkspaceName??"Cá nhân")+" · "+(t.Group??"Chưa phân nhóm"),
            "status"=>Models.WorkTaskStatusText.Get(t.Status),"assignee"=>t.Assignee,"priority"=>WorkspaceReportQuery.PriorityName(t.Priority),
            _=>Key(t) switch{"deadline:0"=>"Quá hạn","deadline:1"=>"Hôm nay","deadline:2"=>"Ngày mai","deadline:3"=>"7 ngày tới","deadline:4"=>"Sau đó","deadline:5"=>"Không có hạn",_=>"Đã kết thúc"}};
        return tasks.GroupBy(Key).Select(bucket=>{
            var rows=bucket.ToList();var ids=rows.Select(t=>t.Id).ToHashSet();
            var children=rows.Where(t=>t.ParentTaskId is int parent && ids.Contains(parent)).GroupBy(t=>t.ParentTaskId!.Value)
                .ToDictionary(g=>g.Key,g=>(IReadOnlyList<WorkTaskListItem>)g.ToList());
            var roots=rows.Where(t=>!t.ParentTaskId.HasValue || !ids.Contains(t.ParentTaskId.Value)).ToList();
            var paths=new Dictionary<int,IReadOnlyList<string>>();
            foreach(var root in roots){
                var names=new List<string>();var visited=new HashSet<int>{root.Id};var cursor=root;
                while(cursor.ParentTaskId is int parent && visited.Add(parent) && all.TryGetValue(parent,out var ancestor)){
                    names.Insert(0,ancestor.Title);cursor=ancestor;
                }
                if(names.Count>0)paths[root.Id]=names;
            }
            return new WorkPersonalDisplayGroup(bucket.Key,Name(rows[0]),"bi-collection","#64748b",rows.Count,
                rows.Where(t=>t.ChildCount==0).Select(t=>(decimal?)t.Progress).Average()??0,null,null,false,roots,children,paths);
        }).OrderBy(g=>mode=="deadline"?g.Key:g.Name).ToList();
    }
}
