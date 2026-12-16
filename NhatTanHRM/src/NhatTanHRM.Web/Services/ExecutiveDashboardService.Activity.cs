using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed partial class ExecutiveDashboardService
{
    private async Task<ExecutiveBlock> Personnel(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var q=People(f,await Scopes(user,"personnel","Employees.View",ct));var block=New("personnel",f);
        var active=await q.CountAsync(e=>e.isActive,ct);
        block.Metrics.Add(new("employees","Nhân viên đang hoạt động",active,"người","Trạng thái nhân viên hiện tại, không phải số lượng tại một ngày trong quá khứ."));
        var branches=await q.Where(e=>e.isActive).GroupBy(e=>new{Id=e.BranchID??0,Name=e.Branch==null?"Chưa phân chi nhánh":e.Branch.BranchName})
            .Select(g=>new{g.Key.Id,g.Key.Name,Count=g.Count()}).OrderBy(g=>g.Id).ToArrayAsync(ct);
        block.Branches.AddRange(branches.Select(b=>new ExecutiveBranchFacts(b.Id){Employees=b.Count}));
        block.Charts.Add(Chart("headcount","Phân bổ nhân viên đang hoạt động","bar",branches.Select(b=>b.Name),"Nhân viên",branches.Select(b=>(decimal?)b.Count)));
        var months=Enumerable.Range(0,6).Select(i=>Month(f.To!.Value).AddMonths(i-5)).ToArray();var first=months[0].ToDateTime(TimeOnly.MinValue);var end=months[^1].AddMonths(1).ToDateTime(TimeOnly.MinValue);
        var hires=await q.Where(e=>e.StartDate>=first&&e.StartDate<end).GroupBy(e=>new{e.StartDate!.Value.Year,e.StartDate.Value.Month}).Select(g=>new{g.Key.Year,g.Key.Month,Count=g.Count()}).ToArrayAsync(ct);
        block.Charts.Add(Chart("headcount-change","Nhân sự gia nhập theo tháng","line",months.Select(m=>m.ToString("MM/yyyy")),"Ngày vào làm",months.Select(m=>(decimal?)hires.Where(h=>h.Year==m.Year&&h.Month==m.Month).Sum(h=>h.Count)),"Theo ngày vào làm đã lưu; không dựng số nghỉ việc hoặc biến động ròng vì chưa có ngày nghỉ việc tin cậy."));
        block.Notes.Add("Số nhân viên hiện tại không có snapshot kỳ trước. Ngày vào làm thiếu không được suy đoán từ ngày tạo tài khoản.");return block;
    }
    private async Task<ExecutiveBlock> Work(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var source=await Tasks(user,f,"work",false,ct);var q=WorkTaskAnalyticsQuery.DateFilter(source,f.From,f.To,"activity",f.AsOf!.Value.AddHours(7));
        var facts=WorkTaskTimeStatistics.Project(q,f.AsOf.Value);var block=New("work",f);
        var counts=await facts.GroupBy(_=>1).Select(g=>new{Progress=g.Count(t=>t.Task.Status==WorkTaskStatus.InProgress),Overdue=g.Count(t=>t.Overdue)}).SingleOrDefaultAsync(ct);
        var start=UtcStart(f.From!.Value);var end=UtcStart(f.To!.Value.AddDays(1));var completed=WorkTaskTimeStatistics.Project(source.Where(t=>t.CompletedAt>=start&&t.CompletedAt<end&&t.CompletedAt<=f.AsOf),f.AsOf.Value);
        var timely=await completed.GroupBy(_=>1).Select(g=>new{On=g.Count(t=>t.OnTime),Late=g.Count(t=>t.Late),Unknown=g.Count(t=>!t.OnTime&&!t.Late)}).SingleOrDefaultAsync(ct);
        var previous=Previous(f);var pstart=UtcStart(previous.From);var pend=UtcStart(previous.To.AddDays(1));
        var previousTimely=await WorkTaskTimeStatistics.Project(source.Where(t=>t.CompletedAt>=pstart&&t.CompletedAt<pend),f.AsOf.Value).GroupBy(_=>1).Select(g=>new{On=g.Count(t=>t.OnTime),Late=g.Count(t=>t.Late)}).SingleOrDefaultAsync(ct);
        block.Metrics.Add(new("inProgress","Công việc đang thực hiện",counts?.Progress??0,"việc","Phạm vi hoạt động của Quản lý công việc; trạng thái hiện tại, không dựng snapshot quá khứ."));
        block.Metrics.Add(new("overdue","Công việc quá hạn",counts?.Overdue??0,"việc","Dùng WorkTaskTimeStatistics; không gồm Hoàn thành/Hủy, không có hạn không tính quá hạn."));
        block.Metrics.Add(new("onTime","Hoàn thành đúng hạn",Rate(timely?.On??0,(timely?.On??0)+(timely?.Late??0)),"%","Theo ngày hoàn tất trong kỳ; mẫu số chỉ gồm việc có ngày hoàn tất và hạn hoàn tất snapshot.",previousTimely==null?null:Rate(previousTimely.On,previousTimely.On+previousTimely.Late)));
        var states=await q.GroupBy(t=>t.Status).Select(g=>new{Status=g.Key,Count=g.Count()}).ToArrayAsync(ct);
        block.Charts.Add(Chart("work-status","Công việc theo trạng thái","doughnut",states.Select(s=>WorkTaskStatusText.Get(s.Status)),"Công việc",states.Select(s=>(decimal?)s.Count)));
        var branchStates=await facts.GroupBy(t=>new{Id=t.Task.BranchId??0,Name=t.Task.Branch==null?"Chưa phân chi nhánh":t.Task.Branch.BranchName})
            .Select(g=>new{g.Key.Id,g.Key.Name,Progress=g.Count(t=>t.Task.Status==WorkTaskStatus.InProgress),Overdue=g.Count(t=>t.Overdue)}).ToArrayAsync(ct);
        var branchTimely=await completed.GroupBy(t=>new{Id=t.Task.BranchId??0,Name=t.Task.Branch==null?"Chưa phân chi nhánh":t.Task.Branch.BranchName}).Select(g=>new{g.Key.Id,g.Key.Name,On=g.Count(t=>t.OnTime),Late=g.Count(t=>t.Late)}).ToArrayAsync(ct);
        foreach(var id in branchStates.Select(b=>b.Id).Union(branchTimely.Select(b=>b.Id))){var b=branchStates.FirstOrDefault(b=>b.Id==id);var t=branchTimely.FirstOrDefault(b=>b.Id==id);block.Branches.Add(new(id){InProgress=b?.Progress??0,Overdue=b?.Overdue??0,OnTime=t==null?null:Rate(t.On,t.On+t.Late)});}
        block.Charts.Add(Chart("work-on-time","Hoàn thành đúng hạn theo cơ sở","bar",branchTimely.Select(b=>b.Name),"%",branchTimely.Select(b=>Rate(b.On,b.On+b.Late))));
        var created=await source.Where(t=>t.CreatedAtUtc>=start&&t.CreatedAtUtc<end).GroupBy(t=>t.CreatedAtUtc.AddHours(7).Date).Select(g=>new{Day=g.Key,Count=g.Count()}).ToArrayAsync(ct);
        var finished=await source.Where(t=>t.Status==WorkTaskStatus.Completed&&t.CompletedAt>=start&&t.CompletedAt<end&&t.CompletedAt<=f.AsOf).GroupBy(t=>t.CompletedAt!.Value.AddHours(7).Date).Select(g=>new{Day=g.Key,Count=g.Count()}).ToArrayAsync(ct);
        var buckets=WorkAnalyticsCalendar.Buckets(f.From.Value,f.To.Value,"auto");
        block.Charts.Add(new("work-events","Công việc tạo mới và hoàn thành","line",buckets.Select(b=>b.Label).ToArray(),
            [new("Tạo mới",buckets.Select(b=>(decimal?)created.Where(c=>DateOnly.FromDateTime(c.Day)>=b.From&&DateOnly.FromDateTime(c.Day)<=b.To).Sum(c=>c.Count)).ToArray()),
             new("Hoàn thành",buckets.Select(b=>(decimal?)finished.Where(c=>DateOnly.FromDateTime(c.Day)>=b.From&&DateOnly.FromDateTime(c.Day)<=b.To).Sum(c=>c.Count)).ToArray())]));
        block.Notes.Add($"Loại {timely?.Unknown??0} việc thiếu dữ liệu hạn hoàn tất khỏi tỷ lệ đúng hạn. Không thay hạn snapshot bằng deadline hiện tại.");
        block.Notes.Add("Chỉ hiển thị công việc thuộc quyền xem và phạm vi được cấp.");return block;
    }
    private async Task<IQueryable<WorkRequest>> RequestSource(string user,ExecutiveFilter f,WorkRequestKind kind,CancellationToken ct)
    {
        var module=kind switch{WorkRequestKind.Leave=>"Leave",WorkRequestKind.Overtime=>"Overtime",_=>"AttendanceExplanation"};
        return Apply(db.WorkRequests.AsNoTracking(),await Scopes(user,"requests",module+".View",ct),r=>r.EmployeeId,r=>r.BranchId,r=>r.Employee.DepartmentID)
            .Where(r=>r.Kind==kind&&(f.BranchId==null||r.BranchId==f.BranchId)&&(f.DepartmentId==null||r.Employee.DepartmentID==f.DepartmentId));
    }
    private async Task<ExecutiveBlock> Requests(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var block=New("requests",f);var labels=new List<string>();var values=new List<decimal?>();var totals=new Dictionary<WorkRequestStatus,int>();
        var from=new DateTimeOffset(UtcStart(f.From!.Value),TimeSpan.Zero);var until=new DateTimeOffset(UtcStart(f.To!.Value.AddDays(1)),TimeSpan.Zero);var pending=0;var permitted=0;
        foreach(var kind in Enum.GetValues<WorkRequestKind>())
        {
            IQueryable<WorkRequest> q;try{q=await RequestSource(user,f,kind,ct);}catch(UnauthorizedAccessException){continue;}permitted++;
            var grouped=await q.Where(r=>r.CreatedAt>=from&&r.CreatedAt<until).GroupBy(r=>r.Status).Select(g=>new{Status=g.Key,Count=g.Count()}).ToArrayAsync(ct);
            labels.Add(kind switch{WorkRequestKind.Leave=>"Nghỉ phép",WorkRequestKind.Overtime=>"Tăng ca",_=>"Giải trình"});values.Add(grouped.Sum(g=>g.Count));
            foreach(var row in grouped)totals[row.Status]=totals.GetValueOrDefault(row.Status)+row.Count;
            pending+=grouped.Where(r=>r.Status==WorkRequestStatus.Pending).Sum(r=>r.Count);
            var details=await q.Where(r=>r.Status==WorkRequestStatus.Pending&&r.CreatedAt>=from&&r.CreatedAt<until).OrderBy(r=>r.CreatedAt).Take(6)
                .Select(r=>new{r.Id,r.Kind,r.BranchId,Branch=r.Branch.BranchName,r.CreatedAt}).ToArrayAsync(ct);
            block.Items.AddRange(details.Select(r=>new ExecutiveItem($"{labels[^1]} #{r.Id}",$"{r.Branch} · gửi {r.CreatedAt.ToOffset(TimeSpan.FromHours(7)):dd/MM/yyyy}",r.Kind==WorkRequestKind.AttendanceExplanation?$"/AttendanceExplanation/Details/{r.Id}":$"/WorkRequests/Details/{r.Id}",r.BranchId)));
        }
        if(await permissions.GetScopeAsync(user,"ProfileChanges.View",ct)!=null)
        {
            var scopes=await Scopes(user,"requests","ProfileChanges.View",ct);
            var profiles=Apply(db.EmployeeChangeRequests.AsNoTracking(),scopes,r=>r.EmployeeID,r=>r.Employee.BranchID,r=>r.Employee.DepartmentID)
                .Where(r=>(f.BranchId==null||r.Employee.BranchID==f.BranchId)&&(f.DepartmentId==null||r.Employee.DepartmentID==f.DepartmentId)&&r.RequestDate>=f.From.Value.ToDateTime(TimeOnly.MinValue)&&r.RequestDate<f.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));
            var counts=await profiles.GroupBy(r=>r.Status).Select(g=>new{Status=g.Key,Count=g.Count()}).ToArrayAsync(ct);
            labels.Add("Thay đổi hồ sơ");values.Add(counts.Sum(c=>c.Count));pending+=counts.Where(c=>c.Status=="Pending").Sum(c=>c.Count);permitted++;
            foreach(var c in counts){var status=c.Status=="Approved"?WorkRequestStatus.Approved:c.Status=="Rejected"?WorkRequestStatus.Rejected:WorkRequestStatus.Pending;totals[status]=totals.GetValueOrDefault(status)+c.Count;}
        }
        if(permitted==0)throw new UnauthorizedAccessException();
        block.Metrics.Add(new("requests","Đơn từ chờ duyệt",pending,"đơn","Trạng thái hiện tại của các đơn gửi trong kỳ; chỉ các loại được cấp quyền xem."));
        block.Charts.Add(Chart("request-types","Đơn từ theo loại","bar",labels,"Đơn",values));
        var statusLabels=totals.Keys.ToArray();block.Charts.Add(Chart("request-status","Tình trạng xử lý đơn từ","doughnut",statusLabels.Select(s=>s switch{WorkRequestStatus.Approved=>"Đã duyệt",WorkRequestStatus.Rejected=>"Từ chối",WorkRequestStatus.Cancelled=>"Đã hủy",_=>"Chờ duyệt"}),"Đơn",statusLabels.Select(s=>(decimal?)totals[s])));
        block.Notes.Add("Không so sánh số đơn chờ duyệt với trạng thái tại kỳ trước vì chưa có snapshot hàng ngày.");return block;
    }
}
