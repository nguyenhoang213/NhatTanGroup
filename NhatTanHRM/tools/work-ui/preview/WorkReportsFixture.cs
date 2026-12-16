using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

// Reuses the pre-existing RAM test tasks. No new business records, DbContext or host services.
internal static class WorkReportsFixture
{
    public static WorkspaceReportPage Page(HttpContext http,IReadOnlyList<WorkTask> tasks)
    {
        var query=http.Request.Query;string Value(string name,string fallback)=>query[name].FirstOrDefault()??fallback;
        int? Number(string name)=>int.TryParse(query[name],out var n)?n:null;
        DateTime? Date(string name)=>DateTime.TryParse(query[name],out var d)?d:null;
        var layout=WorkReportLayout.Parse(http.Session.GetString("wr-layout"));
        var f=WorkspaceReportQuery.Normalize(new(){Tab=Value("tab",layout.Tab),DatePreset=Value("datePreset","all"),DateBasis=Value("dateBasis","created"),Dimension=Value("dimension","employee"),
            Metric=Value("metric","all"),From=Date("from"),To=Date("to"),Compare=Value("compare","none"),CompareFrom=Date("compareFrom"),CompareTo=Date("compareTo"),Sheets=query["sheets"].Count>0?query["sheets"].Select(s=>s!).ToArray():WorkReportAnalysisService.SheetNames.Keys.ToArray(),
            BranchId=Number("branchId"),EmployeeId=Number("employeeId"),DrillDimension=query["drillDimension"].FirstOrDefault(),DrillId=Number("drillId"),EventMetric=query["eventMetric"].FirstOrDefault(),EventFrom=Date("eventFrom"),EventTo=Date("eventTo"),
            Resolution=Value("resolution","auto"),Percent=query["percent"]=="true",Tree=Value("tree","all"),Page=Number("page")??1,GroupPage=Number("groupPage")??1},DateTime.UtcNow);
        var facts=WorkspaceReportQuery.Facts(tasks.AsQueryable(),f);var filtered=WorkspaceReportQuery.Filter(facts,f);
        var page=new WorkspaceReportPage{Filter=f,Layout=layout,PreferenceVersion=http.Session.GetString("wr-version")??"",CanExport=true,Summary=WorkspaceReportQuery.Summary(filtered).SingleOrDefault()??new()};
        foreach(var key in new[]{"branch","department","employee","workspace","group","creator","label"})page.Options[key]=key=="employee" || key=="creator"?[new(1,"Nhân viên của fixture hiện có")]:[];
        if(f.Tab=="details"){
            var groups=WorkspaceReportQuery.Groups(filtered,f.Dimension).ToList();page.GroupCount=groups.Count;page.Groups=groups;
            var rows=f.Metric is "reviewed" or "accepted" or "reworked" or "pendingReview" or "rated"?filtered.Where(_=>false):WorkspaceReportQuery.Metric(null!,filtered,f.Metric);
            page.TaskCount=rows.Count();page.Tasks=rows.ToList();return page;
        }
        foreach(var widget in WorkReportLayout.ForTab(f.Tab!).Where(layout.Shows)){
            if(widget is "metrics" or "quality")continue;
            var key=widget is "branch" or "department" or "employee" or "workspace" or "priority" or "status"?widget:"employee";
            var groups=WorkspaceReportQuery.Groups(filtered,key).ToList();
            page.Charts[widget]=new(){Type=widget is "status" or "deadline" or "review" or "results"?"doughnut":"horizontal",Labels=groups.Select(g=>WorkspaceReportQuery.GroupName(g,key)).ToArray(),Series=[new("Công việc",groups.Select(g=>(double?)g.Total).ToArray(),"#dc2626")],Links=groups.Select(g=>WorkReportLinks.Link(f,new{tab="details",drillDimension=key,drillId=g.Id??0})).ToArray()};
            var s=page.Summary;
            if(widget=="deadline")page.Charts[widget]=new(){Type="doughnut",Labels=["Đúng hạn","Trễ hạn","Thiếu dữ liệu"],Series=[new("Công việc",new double?[]{s.OnTime,s.Late,s.UnknownDeadline},"#dc2626")],Links=new[]{"onTime","late","unknown"}.Select(metric=>WorkReportLinks.Link(f,new{tab="details",metric})).ToArray()};
            if(widget=="results")page.Charts[widget]=new(){Type="doughnut",Labels=["Có kết quả","Chưa có kết quả"],Series=[new("Hoàn thành",new double?[]{s.WithResult,s.Completed-s.WithResult},"#dc2626")]};
            if(widget is "open" or "progress" or "overdue")page.Charts[widget].Series=[new(widget=="progress"?"Tiến độ TB lá (%)":"Công việc",groups.Select(g=>widget=="progress"?(double?)g.Progress:widget=="open"?g.OpenLeaves:g.Overdue).ToArray(),"#dc2626")];
            if(widget=="progress")page.Charts[widget].Maximum=100;
            if(widget=="timeline"){
                var dates=filtered.GroupBy(t=>t.CreatedAtUtc.AddHours(7).Date).OrderBy(g=>g.Key).Select(g=>new{Day=g.Key,Count=g.Count()}).ToArray();
                page.Charts[widget]=new(){Type="line",Labels=dates.Select(d=>d.Day.ToString("dd/MM/yyyy")).ToArray(),Series=[new("Được tạo",dates.Select(d=>(double?)d.Count).ToArray(),"#64748b"),new("Hoàn thành hiện hành",dates.Select(_=>(double?)0).ToArray(),"#16a34a")]};
            }
            if(widget is "review" or "rating" or "ratingTime" or "ratingEmployee" or "ratingBranch" or "ratingWorkspace")page.Charts[widget]=new(){Labels=[],Series=[]};
        }
        if(f.Compare!="none")page.Comparisons=[new("total","Bản ghi theo cơ sở ngày",page.Summary.Total,0)];
        return page;
    }
}
