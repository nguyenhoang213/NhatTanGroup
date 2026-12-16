using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Data;
using Microsoft.EntityFrameworkCore;

namespace NhatTanHRM.Tests.Workspace;

static class PersonalGroupingChecks
{
    public static void Run(ApplicationDbContext db,Action<string,bool> check)
    {
        WorkTaskListItem Row(int id, int? source, int? parent=null) => new(id,"T"+id,"Task "+id,WorkTaskStatus.InProgress,
            WorkTaskPriority.Normal,50,null,"User","User",null,null,0,false,ParentTaskId:parent,WorkspaceId:source);
        WorkPersonalGroupingFact Fact(int id,int? source,int? group=null,int? parent=null,decimal progress=50,bool leaf=true) =>
            new(id,parent,group,source,WorkTaskStatus.InProgress,WorkTaskPriority.Normal,progress,leaf);
        WorkWorkspaceTab[] spaces=[new(1,"Văn Phòng","#dc2626","bi-people",2,false,0,false,""),new(2,"Viễn Thông","#dc2626","bi-people",2,false,0,false,""),new(3,"Nguồn rỗng","#dc2626","bi-people",2,false,0,false,"")];
        WorkPersonalGroupItem[] personal=[new(7,"Theo dõi riêng","#2563eb",1,false,0),new(8,"Nhóm trống","#64748b",0,false,1)];
        WorkPersonalGroupingFact[] facts=[Fact(1,1,leaf:false),Fact(2,1,parent:1,progress:80),Fact(3,2,progress:20),Fact(4,null),Fact(5,1,7),Fact(6,1,7,1)];
        WorkTaskListItem[] rows=[Row(1,1),Row(2,1,1),Row(3,2),Row(4,null),Row(5,1),Row(6,1,1)];
        facts[2]=facts[2] with{Status=WorkTaskStatus.Completed,Priority=WorkTaskPriority.High};
        rows[2]=rows[2] with{Status=WorkTaskStatus.Completed,Priority=WorkTaskPriority.High};
        IReadOnlyDictionary<int,IReadOnlyList<string>> paths=new Dictionary<int,IReadOnlyList<string>>();
        var groups=WorkPersonalGrouping.Build("source",facts,rows,personal,spaces,true,paths);
        check("Automatic source groups are unique by workspace ID",groups.Count(g=>g.Key=="source:1")==1 && groups.Count(g=>g.Key=="source:2")==1);
        check("Empty source groups are absent",groups.All(g=>g.Key!="source:3"));
        check("Personal work has the requested fallback label",groups.Single(g=>g.Key=="personal:unassigned").Name=="Công việc cá nhân");
        check("Explicit personal group wins over automatic workspace",groups.Single(g=>g.Key=="personal:7").TaskCount==2 && groups.Single(g=>g.Key=="source:1").TaskCount==2);
        check("All filtered tasks counted once",groups.Sum(g=>g.TaskCount)==facts.Length);
        check("Leaf progress excludes double-counted parent",groups.Single(g=>g.Key=="source:1").Progress==80m);
        check("Parent and child in same group retain the tree",groups.Single(g=>g.Key=="source:1").Children[1].Single().Id==2);
        check("Explicit child classification retains authorized parent context",groups.Single(g=>g.Key=="personal:7").AncestorPaths[6].SequenceEqual(["Task 1"]));
        check("Source navigation requires current read permission",WorkPersonalGrouping.Build("source",facts,rows,personal,spaces,false,paths).All(g=>g.WorkspaceId==null));
        var page=WorkPersonalGrouping.Build("source",facts,[rows[2]],personal,spaces,true,paths);
        check("Pagination does not show empty automatic source headings",page.Where(g=>g.Key.StartsWith("source:")).Select(g=>g.Key).SequenceEqual(["source:2"]));
        check("Group total reflects filtered scope across pages",page.Single(g=>g.Key=="source:2").TaskCount==1);
        check("Status grouping separates completed and in-progress work",WorkPersonalGrouping.Build("status",facts,rows,personal,spaces,true,paths).Single(g=>g.Key=="status:Completed").TaskCount==1);
        check("Priority grouping separates high and normal work",WorkPersonalGrouping.Build("priority",facts,rows,personal,spaces,true,paths).Single(g=>g.Key=="priority:High").TaskCount==1);
        var now=new DateTime(2026,12,15,12,0,0);
        check("Deadline grouping uses Vietnam local dates and precise overdue time",new[]{now.AddMinutes(-1),now.AddHours(1),now.Date.AddDays(1),now.Date.AddDays(7),now.Date.AddDays(8)}.Select((due,i)=>WorkPersonalGrouping.Key(facts[0] with{DueAt=due},"deadline",now)=="deadline:"+i).All(x=>x));
        check("Missing deadline has its own group",WorkPersonalGrouping.Key(facts[0],"deadline",now)=="deadline:5");
        check("Completed work is never shown as overdue",WorkPersonalGrouping.Key(facts[2] with{DueAt=now.AddDays(-1)},"deadline",now)=="deadline:6");
        foreach(var mode in new[]{"source","personal","status","priority","deadline","none"}){
            var grouped=WorkPersonalGrouping.Build(mode,facts,rows,personal,spaces,true,paths);
            var rendered=grouped.SelectMany(g=>g.Tasks.Concat(g.Children.Values.SelectMany(c=>c))).Select(t=>t.Id).ToArray();
            check("Every grouping retains original IDs once: "+mode,rendered.Length==facts.Length && rendered.Distinct().Count()==facts.Length);
            check("Grouping choice persists in existing filter JSON: "+mode,WorkTablePreferences.Filters(WorkTablePreferences.NormalizeFilters("{\"groupBy\":\""+mode+"\"}"))["groupBy"]==mode);
        }
        var invalid=false;try{WorkTablePreferences.NormalizeFilters("{\"groupBy\":\"arbitrary\"}");}catch(RequestRuleException){invalid=true;}
        check("Unknown grouping preference rejected",invalid);
        var filtered=WorkPersonalGrouping.Build("source",facts.Where(t=>t.Id==2).ToList(),[rows[1]],personal,spaces,true,new Dictionary<int,IReadOnlyList<string>>{{2,["Task 1"]}});
        check("Search preserves off-page authorized ancestor context",filtered.Single(g=>g.Key=="source:1").AncestorPaths[2].SequenceEqual(["Task 1"]));
        foreach(var mode in new[]{"status","priority","deadline","none"}){
            var sharedFacts=facts.Where(t=>t.WorkspaceId==1).Select(t=>t with{PersonalGroupId=null}).ToList();
            var sharedRows=rows.Where(t=>t.WorkspaceId==1).ToList();
            var sharedDisplay=WorkPersonalGrouping.Build(mode,sharedFacts,sharedRows,[],spaces,false,paths);
            var rendered=sharedDisplay.SelectMany(g=>g.Tasks.Concat(g.Children.Values.SelectMany(c=>c))).Select(t=>t.Id).ToArray();
            check("Shared grouping preserves the workspace task tree exactly once: "+mode,rendered.Order().SequenceEqual(sharedRows.Select(t=>t.Id).Order()));
            check("Shared grouping has no personal overlay or source shortcuts: "+mode,sharedDisplay.All(g=>g.PersonalGroupId==null && g.WorkspaceId==null));
        }
        var sql=WorkPersonalGrouping.Query(db,WorkWorkspaceAccess.Personal(db,3).Where(t=>t.Title.Contains("search")),WorkWorkspaceAccess.Readable(db,3),3,true).ToQueryString();
        check("Grouping facts translate to SQL with filtered source and employee-owned overlays",sql.Contains("WorkPersonalGroupTasks") && sql.Contains("EmployeeId") && sql.Contains("Privacy") && sql.Contains("ParentTaskId") && sql.Contains("search"));
    }
}
