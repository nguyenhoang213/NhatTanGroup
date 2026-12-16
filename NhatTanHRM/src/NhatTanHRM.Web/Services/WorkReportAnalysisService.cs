using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

// Report-specific leaf/review formulae stay in WorkspaceReportQuery. The two pages
// share authorization scope, date ranges/buckets, chart DTO/rendering and preference storage.
public sealed class WorkReportAnalysisService(ApplicationDbContext db)
{
    public async Task<WorkspaceReportPage> Export(IQueryable<WorkspaceReportFact> q,WorkspaceReportFilter f,CancellationToken ct)
    {
        var page=new WorkspaceReportPage{Filter=f,Summary=await WorkspaceReportQuery.Summary(q).SingleOrDefaultAsync(ct)??new(),Reviews=await WorkspaceReportQuery.Reviews(db,q).SingleOrDefaultAsync(ct)??new()};
        async Task<List<WorkspaceReportFact>> Rows(IQueryable<WorkspaceReportFact> source){var rows=await source.OrderBy(t=>t.Id).Take(10001).ToListAsync(ct);if(rows.Count>10000)throw new RequestRuleException("Báo cáo vượt 10.000 dòng. Thu hẹp bộ lọc; không xuất tệp bị cắt bớt.");return rows;}
        if(f.Sheets.Contains("tasks"))page.Tasks=await Rows(Selected(q,f));
        if(f.Sheets.Contains("results"))page.CompletedTasks=await Rows(q.Where(t=>t.Status==WorkTaskStatus.Completed));
        var groups=new Dictionary<string,IReadOnlyList<WorkspaceReportGroup>>();
        foreach(var dimension in f.Sheets.Where(s=>s is "branch" or "department" or "employee" or "workspace")){
            var rows=await WorkspaceReportQuery.Groups(q,dimension).OrderBy(g=>g.Id).Take(10001).ToListAsync(ct);
            if(rows.Count>10000)throw new RequestRuleException("Tổng hợp vượt 10.000 đối tượng; hãy thu hẹp bộ lọc.");groups[dimension]=rows;
        }
        page.ExportGroups=groups;
        if(f.Sheets.Contains("progress"))page.Timeline=await Timeline(q,f,true,ct);
        if(f.Sheets.Contains("reviews"))await Charts(q,page,new HashSet<string>{"rating"},ct);
        return page;
    }
    public static readonly Dictionary<string,string> SheetNames=new(){["overview"]="Tổng quan",["progress"]="Tiến độ",["branch"]="Theo chi nhánh",["department"]="Theo phòng ban",["employee"]="Theo nhân viên",["workspace"]="Theo không gian chung",["results"]="Kết quả công việc",["reviews"]="Nghiệm thu",["tasks"]="Danh sách công việc"};
    public IQueryable<WorkspaceReportFact> Query(IQueryable<WorkTask> allowed,WorkspaceReportFilter f)
    {
        // Facts must see the full authorized source when determining leaves.
        var facts=WorkspaceReportQuery.Facts(allowed,f);
        var q=WorkspaceReportQuery.Filter(facts,f);
        if(f.LabelId.HasValue)q=q.Where(t=>db.WorkTaskLabels.Any(l=>l.WorkTaskId==t.Id && l.LabelId==f.LabelId));
        if(f.ReviewState!="all")q=WorkspaceReportQuery.Metric(db,q,f.ReviewState);
        if(f.RatingFrom.HasValue || f.RatingTo.HasValue)q=q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id && r.Accepted==true && r.ReviewedAtUtc!=null && r.Rating>=1 && r.Rating<=5 && (!f.RatingFrom.HasValue || r.Rating>=f.RatingFrom) && (!f.RatingTo.HasValue || r.Rating<=f.RatingTo)));
        return q;
    }
    public IQueryable<WorkspaceReportFact> Selected(IQueryable<WorkspaceReportFact> q,WorkspaceReportFilter f)
    {
        if(f.DrillRating.HasValue)q=q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id && r.Accepted==true && r.ReviewedAtUtc!=null && r.Rating==f.DrillRating));
        if(f.DrillDimension=="time" && f.DrillId==0)q=q.Where(t=>t.EventAt==null);
        if(f.DrillDimension=="time" && f.DrillId>0){
            var day=DateTime.ParseExact(f.DrillId!.Value.ToString(),"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture);
            var until=(f.DrillTo??day).AddDays(1);q=q.Where(t=>t.EventAt>=day && t.EventAt<until);
        }
        q=WorkspaceReportQuery.Metric(db,q,f.Metric);
        if(f.DrillDimension!=null)q=f.DrillDimension switch{
            "branch"=>q.Where(t=>(t.BranchId??0)==f.DrillId),"department"=>q.Where(t=>(t.DepartmentId??0)==f.DrillId),"employee"=>q.Where(t=>t.EmployeeId==f.DrillId),
            "workspace"=>q.Where(t=>(t.WorkspaceId??0)==f.DrillId),"group"=>q.Where(t=>(t.GroupId??0)==f.DrillId),"status"=>q.Where(t=>(int)t.Status==f.DrillId),"priority"=>q.Where(t=>(int)t.Priority==f.DrillId),
            "time"=>q,_=>q.Where(t=>false)};
        if(f.EventMetric!=null){var a=f.EventFrom!.Value;var b=f.EventTo!.Value.AddDays(1);
            q=f.EventMetric switch{
                "created"=>q.Where(t=>t.CreatedAtUtc>=a.AddHours(-7) && t.CreatedAtUtc<b.AddHours(-7)),
                "completed"=>q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt>=a.AddHours(-7) && t.CompletedAt<b.AddHours(-7)),
                "rated"=>q.Where(t=>db.WorkTaskReviews.Any(r=>r.WorkTaskId==t.Id && r.Accepted==true && r.Rating>=1 && r.Rating<=5 && r.ReviewedAtUtc>=a.AddHours(-7) && r.ReviewedAtUtc<b.AddHours(-7))),_=>q.Where(t=>false)};
        }
        return q;
    }
    public static IOrderedQueryable<WorkspaceReportGroup> Order(IQueryable<WorkspaceReportGroup> q,WorkspaceReportFilter f)=>f.Sort switch{
        "total"=>f.Descending?q.OrderByDescending(g=>g.Total).ThenBy(g=>g.Id):q.OrderBy(g=>g.Total).ThenBy(g=>g.Id),
        "leaves"=>f.Descending?q.OrderByDescending(g=>g.Leaves).ThenBy(g=>g.Id):q.OrderBy(g=>g.Leaves).ThenBy(g=>g.Id),
        "openLeaves"=>f.Descending?q.OrderByDescending(g=>g.OpenLeaves).ThenBy(g=>g.Id):q.OrderBy(g=>g.OpenLeaves).ThenBy(g=>g.Id),
        "completed"=>f.Descending?q.OrderByDescending(g=>g.Completed).ThenBy(g=>g.Id):q.OrderBy(g=>g.Completed).ThenBy(g=>g.Id),
        "overdue"=>f.Descending?q.OrderByDescending(g=>g.Overdue).ThenBy(g=>g.Id):q.OrderBy(g=>g.Overdue).ThenBy(g=>g.Id),
        "progress"=>f.Descending?q.OrderByDescending(g=>g.Progress).ThenBy(g=>g.Id):q.OrderBy(g=>g.Progress).ThenBy(g=>g.Id),
        _=>f.Descending?q.OrderByDescending(g=>g.Name).ThenBy(g=>g.Id):q.OrderBy(g=>g.Name).ThenBy(g=>g.Id)};
    public async Task<WorkspaceReportPage> Page(string user,WorkspaceReportFilter f,IQueryable<WorkTask> allowed,IQueryable<WorkTask> exportable,bool canExport,CancellationToken ct)
    {
        var preference=await db.WorkUserPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==user,ct);
        var layout=WorkDashboardPreferences.Report(preference?.ManagementDashboardJson);
        f=f with{Tab=f.Tab??layout.Tab};
        f=f with{Dimension=f.Tab=="employees"?"employee":f.Tab=="workspaces"?"workspace":f.Tab=="groups"?"group":f.Dimension};
        var q=Query(allowed,f);
        var model=new WorkspaceReportPage{Filter=f,Panel=f.Tab!,Layout=layout,PreferenceVersion=preference==null?"":Convert.ToBase64String(preference.RowVersion)};
        var exportIds=exportable.Select(t=>t.Id);model.CanExport=canExport && !await q.AnyAsync(t=>!exportIds.Contains(t.Id),ct);
        await Options(WorkspaceReportQuery.Facts(allowed,f),model,ct);
        if(f.Tab is "details" or "employees" or "workspaces" or "groups"){
            var selected=Selected(q,f);var groups=WorkspaceReportQuery.Groups(q,f.Dimension);
            model.TaskCount=await selected.CountAsync(ct);
            if(f.Dimension=="time"){
                var days=await groups.OrderBy(g=>g.Id).ToListAsync(ct);var dated=days.Where(g=>g.Id>0).ToList();var merged=new List<WorkspaceReportGroup>();
                DateOnly Date(int key)=>new(key/10000,key/100%100,key%100);
                if(dated.Count>0)foreach(var bucket in WorkAnalyticsCalendar.Buckets(Date(dated.First().Id!.Value),Date(dated.Last().Id!.Value),f.Resolution)){
                    var from=bucket.From.Year*10000+bucket.From.Month*100+bucket.From.Day;var to=bucket.To.Year*10000+bucket.To.Month*100+bucket.To.Day;var rows=dated.Where(g=>g.Id>=from && g.Id<=to).ToArray();var leaves=rows.Sum(g=>g.Leaves);
                    if(rows.Length>0)merged.Add(new(){Id=from,Name=bucket.Label,PeriodTo=bucket.To.ToDateTime(TimeOnly.MinValue),Total=rows.Sum(g=>g.Total),Leaves=leaves,OpenLeaves=rows.Sum(g=>g.OpenLeaves),Completed=rows.Sum(g=>g.Completed),Overdue=rows.Sum(g=>g.Overdue),Progress=leaves==0?null:rows.Sum(g=>(g.Progress??0)*g.Leaves)/leaves});
                }
                foreach(var undated in days.Where(g=>g.Id==0)){undated.Name="Thiếu mốc ngày";merged.Add(undated);}
                model.GroupCount=merged.Count;model.Groups=Order(merged.AsQueryable(),f).Skip((f.GroupPage-1)*25).Take(25).ToList();
            }else{model.GroupCount=await groups.CountAsync(ct);model.Groups=await Order(groups,f).Skip((f.GroupPage-1)*25).Take(25).ToListAsync(ct);}
            if(f.DrillDimension!=null){var group=await WorkspaceReportQuery.Groups(q,f.DrillDimension).FirstOrDefaultAsync(g=>(g.Id??0)==f.DrillId,ct);model.DrillLabel=group==null?"Không còn đối tượng phù hợp":WorkspaceReportQuery.GroupName(group,f.DrillDimension);}
            model.Tasks=await selected.OrderBy(t=>t.Id).Skip((f.Page-1)*25).Take(25).ToListAsync(ct);
        }else{
            var widgets=WorkReportLayout.ForTab(f.Tab!).Where(layout.Shows).ToHashSet();
            if(widgets.Overlaps(["metrics","deadline","results","open","progress","overdue"]))model.Summary=await WorkspaceReportQuery.Summary(q).SingleOrDefaultAsync(ct)??new();
            if(widgets.Overlaps(["review","quality"]))model.Reviews=await WorkspaceReportQuery.Reviews(db,q).SingleOrDefaultAsync(ct)??new();
            await Charts(q,model,widgets,ct);
        }
        if(f.Compare!="none")model.Comparisons=await Compare(allowed,f,ct);
        return model;
    }
    private async Task Options(IQueryable<WorkspaceReportFact> facts,WorkspaceReportPage page,CancellationToken ct)
    {
        foreach(var dim in new[]{"branch","department","employee","workspace","group"}){
            var options=dim switch{
                "branch"=>facts.Select(t=>new {Id=(int?)(t.BranchId??0),Name=t.BranchName}),"department"=>facts.Select(t=>new {Id=(int?)(t.DepartmentId??0),Name=t.DepartmentName}),
                "workspace"=>facts.Select(t=>new {Id=(int?)(t.WorkspaceId??0),Name=t.WorkspaceName}),"group"=>facts.Select(t=>new {Id=(int?)(t.GroupId??0),Name=t.GroupName}),
                _=>facts.Select(t=>new {Id=(int?)t.EmployeeId,Name=t.EmployeeName})};
            page.Options[dim]=await options.Distinct().OrderBy(o=>o.Name).Take(501).Select(o=>new WorkspaceReportOption(o.Id,o.Name)).ToListAsync(ct);
        }
        page.Options["creator"]=await db.Employees.AsNoTracking().Where(e=>facts.Any(t=>t.CreatorId==e.EmployeeID)).OrderBy(e=>e.EmployeeCode).Select(e=>new WorkspaceReportOption(e.EmployeeID,e.LastName+" "+e.FirstName+" ("+e.EmployeeCode+")")).Take(501).ToListAsync(ct);
        page.Options["label"]=await db.WorkWorkspaceLabels.AsNoTracking().Where(l=>db.WorkTaskLabels.Any(t=>t.LabelId==l.Id && facts.Any(f=>f.Id==t.WorkTaskId))).OrderBy(l=>l.Name).Select(l=>new WorkspaceReportOption(l.Id,l.Name)).Take(501).ToListAsync(ct);
    }
    private static string Drill(WorkspaceReportFilter f,string metric="all",object? extra=null)
    {
        var next=f with{Tab="details",Page=1,GroupPage=1,Metric=metric,DrillDimension=null,DrillId=null,DrillTo=null,DrillRating=null,EventMetric=null,EventFrom=null,EventTo=null};
        return WorkReportLinks.Link(next,extra);
    }
    private async Task Charts(IQueryable<WorkspaceReportFact> q,WorkspaceReportPage model,HashSet<string> widgets,CancellationToken ct)
    {
        var f=model.Filter;var s=model.Summary;var r=model.Reviews;
        WorkReportChart Counts(string[] labels,int[] values,string[] metrics,string type="doughnut")=>new(){Type=type,Labels=labels,Percent=f.Percent,Series=[new("Công việc",values.Select(v=>(double?)v).ToArray(),"#dc2626")],Links=metrics.Select(m=>Drill(f,m)).ToArray()};
        if(widgets.Contains("status")){
            var groups=await WorkspaceReportQuery.Groups(q,"status").OrderBy(g=>g.Id).ToListAsync(ct);
            model.StatusGroups=groups;
            model.Charts["status"]=new(){Type="doughnut",Labels=groups.Select(g=>WorkspaceReportQuery.GroupName(g,"status")).ToArray(),Percent=f.Percent,Series=[new("Công việc",groups.Select(g=>(double?)g.Total).ToArray(),"#dc2626")],Links=groups.Select(g=>Drill(f,extra:new{drillDimension="status",drillId=g.Id})).ToArray()};
        }
        if(widgets.Contains("deadline"))model.Charts["deadline"]=Counts(["Đúng hạn","Trễ hạn","Thiếu dữ liệu hạn hoàn tất"],[s.OnTime,s.Late,s.UnknownDeadline],["onTime","late","unknown"]);
        if(widgets.Contains("results"))model.Charts["results"]=Counts(["Hoàn thành có kết quả","Hoàn thành chưa có kết quả"],[s.WithResult,s.Completed-s.WithResult],["result","noResult"]);
        if(widgets.Contains("review")){
            model.Charts["review"]=Counts(["Lượt chấp nhận","Lượt trả lại","Lượt đang chờ"],[r.Accepted,r.Reworked,r.Pending],["accepted","reworked","pendingReview"]);
            model.Charts["review"].Series=[new("Lượt nghiệm thu",new double?[]{r.Accepted,r.Reworked,r.Pending},"#dc2626")];
            model.Charts["review"].Note="Số lượt của công việc trong tập lọc; danh sách drilldown là công việc duy nhất, có thể ít hơn số lượt. Không lọc riêng ngày gửi/quyết định.";
            model.Charts["review"].Note+=" Tỷ lệ trên biểu đồ dùng tổng lượt đã phân loại (chấp nhận, trả lại, đang chờ); tỷ lệ lượt chấp nhận ở thẻ chỉ số chỉ dùng lượt đã có quyết định.";
        }
        var aggregation=f.Dimension is "branch" or "department" or "employee" or "workspace"?f.Dimension:"employee";
        var groupedCache=new Dictionary<string,List<WorkspaceReportGroup>>();
        foreach(var key in widgets.Where(k=>k is "branch" or "department" or "employee" or "workspace" or "priority" or "open" or "progress" or "overdue")){
            var dimension=key is "open" or "progress" or "overdue"?aggregation:key;
            if(!groupedCache.TryGetValue(dimension,out var rows)){
                rows=await WorkspaceReportQuery.Groups(q,dimension).OrderByDescending(g=>g.Total).ThenBy(g=>g.Id).Take(20).ToListAsync(ct);groupedCache[dimension]=rows;
            }
            var counts=rows.Select(g=>(double?)(key=="progress"?g.Progress:key=="open"?g.OpenLeaves:key=="overdue"?g.Overdue:g.Total)).ToArray();
            var metric=key=="open"?"openLeaves":key=="overdue"?"overdue":key=="progress"?"leaves":"all";
            model.Charts[key]=new(){Type="horizontal",Labels=rows.Select(g=>WorkspaceReportQuery.GroupName(g,dimension)).ToArray(),Percent=f.Percent && key!="progress",Maximum=key=="progress"?100:null,
                Series=[new(key=="progress"?"Tiến độ trung bình việc lá (%)":key=="open"?"Việc lá đang mở":"Công việc",counts,"#dc2626",metric)],
                Links=rows.Select(g=>Drill(f,metric,new{drillDimension=dimension,drillId=g.Id??0})).ToArray(),Note="Tối đa 20 đối tượng theo tổng công việc; trạng thái/tiến độ hiện tại, không phải lịch sử trạng thái."};
            if(f.Percent && key is "open" or "overdue" or "priority"){
                model.Charts[key].PercentBase=key=="open"?s.OpenLeaves:key=="overdue"?s.Overdue:await q.CountAsync(ct);
                model.Charts[key].Note+=" Tỷ lệ dùng toàn bộ số việc phù hợp chỉ số trong tập lọc, không chỉ các đối tượng đang hiển thị.";
            }
            if(key is "branch" or "department" or "employee" or "workspace")model.Charts[key].Series=[
                new("Đang mở",rows.Select(g=>(double?)g.Open).ToArray(),"#94a3b8","open"),
                new("Hoàn thành",rows.Select(g=>(double?)g.Completed).ToArray(),"#16a34a","completed"),new("Đã hủy",rows.Select(g=>(double?)g.Cancelled).ToArray(),"#c4b5fd","cancelled")];
        }
        var reviewIds=q.Select(t=>t.Id);
        var rated=db.WorkTaskReviews.AsNoTracking().Where(v=>reviewIds.Contains(v.WorkTaskId) && v.Accepted==true && v.ReviewedAtUtc!=null && v.Rating>=1 && v.Rating<=5);
        if(widgets.Contains("rating")){
            var ratings=await rated.GroupBy(v=>v.Rating).Select(g=>new{Rating=g.Key,Count=g.Count()}).ToListAsync(ct);
            model.Charts["rating"]=new(){Labels=Enumerable.Range(1,5).Select(i=>i+" điểm").ToArray(),Percent=f.Percent,
                Series=[new("Lượt chấp nhận có điểm",Enumerable.Range(1,5).Select(i=>(double?)(ratings.SingleOrDefault(v=>v.Rating==i)?.Count??0)).ToArray(),"#eab308")],
                Links=Enumerable.Range(1,5).Select(i=>Drill(f,"rated",new{drillRating=i})).ToArray()};
        }
        foreach(var key in widgets.Where(k=>k is "ratingEmployee" or "ratingBranch" or "ratingWorkspace")){
            var dimension=key=="ratingBranch"?"branch":key=="ratingWorkspace"?"workspace":"employee";
            var joined=from review in rated join task in q on review.WorkTaskId equals task.Id select new{
                Id=dimension=="branch"?task.BranchId:dimension=="workspace"?task.WorkspaceId:task.EmployeeId,
                Name=dimension=="branch"?task.BranchName:dimension=="workspace"?task.WorkspaceName:task.EmployeeName,review.Rating};
            var rows=await joined.GroupBy(t=>new{t.Id,t.Name}).Select(g=>new{g.Key.Id,g.Key.Name,Average=g.Average(t=>(double?)t.Rating),Samples=g.Count()}).OrderByDescending(g=>g.Samples).ThenBy(g=>g.Id).Take(20).ToListAsync(ct);
            model.Charts[key]=new(){Type="horizontal",Maximum=5,Labels=rows.Select(g=>g.Name+" · "+g.Samples+" lượt").ToArray(),Series=[new("Điểm TB / 5",rows.Select(g=>g.Average).ToArray(),"#eab308")],Links=rows.Select(g=>Drill(f,"rated",new{drillDimension=dimension,drillId=g.Id??0})).ToArray(),Note="Chỉ lượt chấp nhận có điểm hợp lệ; không quy đổi KPI hoặc tiền thưởng."};
        }
        if(widgets.Overlaps(["timeline","ratingTime"])){
            model.Timeline=await Timeline(q,f,widgets.Contains("ratingTime"),ct);
            foreach(var key in widgets.Where(k=>k is "timeline" or "ratingTime")){
                var rows=model.Timeline;var quality=key=="ratingTime";
                model.Charts[key]=new(){Type="line",Percent=f.Percent && !quality,Maximum=quality?5:null,Samples=quality?rows.Select(t=>t.Rated).ToArray():[],Labels=rows.Select(t=>t.Label).ToArray(),
                    Series=quality?[new("Điểm TB / 5",rows.Select(t=>t.Rating).ToArray(),"#eab308","rated")]:[
                        new("Được tạo",rows.Select(t=>(double?)t.Created).ToArray(),"#64748b","all"),new("Hoàn thành hiện hành",rows.Select(t=>(double?)t.Completed).ToArray(),"#16a34a","completed")],
                    SeriesLinks=(quality?new[]{"rated"}:new[]{"created","completed"}).Select(kind=>rows.Select(t=>Drill(f,kind=="rated"?"rated":"all",new{eventMetric=kind,eventFrom=t.From.ToString("yyyy-MM-dd"),eventTo=t.To.ToString("yyyy-MM-dd")})).ToArray()).ToArray(),
                    Note=quality?"Điểm theo ngày quyết định (VN), kèm số lượt có điểm; ngày không có mẫu để trống.":"Các sự kiện tạo/hoàn thành của tập công việc phù hợp bộ lọc, theo giờ Việt Nam. Không tái dựng trạng thái quá khứ; công việc mở lại không có sự kiện hoàn thành hiện hành."};
                if(f.Percent && !quality)model.Charts[key].Note+=" Mỗi chuỗi chia cho tổng số sự kiện cùng loại trong kỳ; không phải tỷ lệ hoàn thành.";
            }
        }
    }
    public async Task<IReadOnlyList<WorkReportTimelineRow>> Timeline(IQueryable<WorkspaceReportFact> q,WorkspaceReportFilter f,bool quality,CancellationToken ct)
    {
        var now=f.AsOf!.Value.AddHours(7);
        var first=await q.MinAsync(t=>(DateTime?)t.CreatedAtUtc,ct);
        var from=DateOnly.FromDateTime(f.From??(first?.AddHours(7)??now));var to=DateOnly.FromDateTime(f.To??now);
        if(from>to)return [];
        var start=from.ToDateTime(TimeOnly.MinValue).AddHours(-7);var end=to.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-7);
        var created=await q.Where(t=>t.CreatedAtUtc>=start && t.CreatedAtUtc<end).GroupBy(t=>t.CreatedAtUtc.AddHours(7).Date).Select(g=>new{Day=g.Key,Count=g.Count()}).ToListAsync(ct);
        var completed=await q.Where(t=>t.Status==WorkTaskStatus.Completed && t.CompletedAt>=start && t.CompletedAt<end).GroupBy(t=>t.CompletedAt!.Value.AddHours(7).Date).Select(g=>new{Day=g.Key,Count=g.Count(),OnTime=g.Count(t=>t.OnTime),Late=g.Count(t=>t.Late)}).ToListAsync(ct);
        var ids=q.Select(t=>t.Id);
        var ratingQuery=db.WorkTaskReviews.Where(r=>ids.Contains(r.WorkTaskId) && r.Accepted==true && r.Rating>=1 && r.Rating<=5 && r.ReviewedAtUtc>=start && r.ReviewedAtUtc<end);
        var ratings=quality?await ratingQuery.GroupBy(r=>r.ReviewedAtUtc!.Value.AddHours(7).Date).Select(g=>new RatedDay(g.Key,g.Count(),g.Sum(r=>r.Rating!.Value))).ToListAsync(ct):[];
        return WorkAnalyticsCalendar.Buckets(from,to,f.Resolution).Select(bucket=>{
            var a=bucket.From.ToDateTime(TimeOnly.MinValue);var b=bucket.To.AddDays(1).ToDateTime(TimeOnly.MinValue);var samples=ratings.Where(r=>r.Day>=a && r.Day<b).Sum(r=>r.Count);
            return new WorkReportTimelineRow(bucket.From,bucket.To,bucket.Label,created.Where(r=>r.Day>=a && r.Day<b).Sum(r=>r.Count),completed.Where(r=>r.Day>=a && r.Day<b).Sum(r=>r.Count),completed.Where(r=>r.Day>=a && r.Day<b).Sum(r=>r.OnTime),completed.Where(r=>r.Day>=a && r.Day<b).Sum(r=>r.Late),samples,samples==0?null:(double)ratings.Where(r=>r.Day>=a && r.Day<b).Sum(r=>r.Sum)/samples);
        }).ToArray();
    }
    private sealed record RatedDay(DateTime Day,int Count,int Sum);
    private async Task<IReadOnlyList<WorkReportComparison>> Compare(IQueryable<WorkTask> allowed,WorkspaceReportFilter f,CancellationToken ct)
    {
        var now=DateOnly.FromDateTime(f.AsOf!.Value.AddHours(7));
        var preset=f.Compare switch{"month"=>"thisMonth","quarter"=>"thisQuarter","year"=>"thisYear",_=>"custom"};
        var range=WorkTaskDateRange.Resolve(preset,f.From.HasValue?DateOnly.FromDateTime(f.From.Value):null,f.To.HasValue?DateOnly.FromDateTime(f.To.Value):null,now);
        if(range.From==null || range.To==null)throw new RequestRuleException("So sánh cần hai khoảng ngày đầy đủ.");
        var from=range.From.Value;var to=range.To.Value;
        var prevFrom=f.Compare=="custom"?DateOnly.FromDateTime(f.CompareFrom!.Value):f.Compare=="month"?from.AddMonths(-1):f.Compare=="quarter"?from.AddMonths(-3):from.AddYears(-1);
        var prevTo=f.Compare=="custom"?DateOnly.FromDateTime(f.CompareTo!.Value):from.AddDays(-1);
        var current=f with{From=from.ToDateTime(TimeOnly.MinValue),To=to.ToDateTime(TimeOnly.MinValue),DatePreset="custom"};
        var previous=current with{From=prevFrom.ToDateTime(TimeOnly.MinValue),To=prevTo.ToDateTime(TimeOnly.MinValue)};
        var a=Query(allowed,current);var b=Query(allowed,previous);
        // Compare dated cohorts using one source/scope and clock. Never draw a past
        // open/progress snapshot from today's status. Date basis is displayed in UI.
        var sa=await WorkspaceReportQuery.Summary(a).SingleOrDefaultAsync(ct)??new();var sb=await WorkspaceReportQuery.Summary(b).SingleOrDefaultAsync(ct)??new();
        if(f.DateBasis!="completed")return [new("total","Bản ghi theo cơ sở ngày đã chọn",sa.Total,sb.Total)];
        return [new("completed","Hoàn thành hiện hành trong kỳ",sa.Completed,sb.Completed),new("onTime","Hoàn thành đúng hạn",sa.OnTime,sb.OnTime),new("late","Hoàn thành trễ",sa.Late,sb.Late),
            new("onTimeRate","Tỷ lệ đúng hạn có dữ liệu",sa.OnTime+sa.Late==0?null:100d*sa.OnTime/(sa.OnTime+sa.Late),sb.OnTime+sb.Late==0?null:100d*sb.OnTime/(sb.OnTime+sb.Late),true)];
    }
}
