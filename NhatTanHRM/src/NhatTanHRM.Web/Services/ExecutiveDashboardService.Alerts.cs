using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed partial class ExecutiveDashboardService
{
    private async Task<ExecutiveBlock> Alerts(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var block=New("alerts",f);var totals=new Dictionary<int,int>();var readable=false;
        void Add(string title,int branch,string name,int count,string metric)
        {if(count==0)return;totals[branch]=totals.GetValueOrDefault(branch)+count;block.Items.Add(new(title,$"{name}: {count}",$"/ExecutiveDashboard/Details?metric={metric}"+(branch>0?$"&branchId={branch}":""),branch,count));}
        try
        {
            var scopes=await Scopes(user,"personnel","Contracts.View",ct);readable=true;
            var q=Apply(db.EmployeeContracts.AsNoTracking(),scopes,c=>c.EmployeeID,c=>c.Employee.BranchID,c=>c.Employee.DepartmentID)
                .Where(c=>(f.BranchId==null||c.Employee.BranchID==f.BranchId)&&(f.DepartmentId==null||c.Employee.DepartmentID==f.DepartmentId))
                .ExpiringWithinWarningPeriod(Today(f).ToDateTime(TimeOnly.MinValue));
            var rows=await q.GroupBy(c=>new{Id=c.Employee.BranchID??0,Name=c.Employee.Branch==null?"Chưa phân chi nhánh":c.Employee.Branch.BranchName}).Select(g=>new{g.Key.Id,g.Key.Name,Count=g.Count()}).ToArrayAsync(ct);
            foreach(var r in rows)Add("Hợp đồng sắp hết hạn",r.Id,r.Name,r.Count,"expiring");
        }catch(UnauthorizedAccessException){}
        try
        {
            var source=await Tasks(user,f,"work",false,ct);readable=true;var facts=WorkTaskTimeStatistics.Project(source,f.AsOf!.Value);
            var rows=await facts.GroupBy(t=>new{Id=t.Task.BranchId??0,Name=t.Task.Branch==null?"Chưa phân chi nhánh":t.Task.Branch.BranchName})
                .Select(g=>new{g.Key.Id,g.Key.Name,Overdue=g.Count(t=>t.Overdue),Soon=g.Count(t=>t.DueSoon)}).ToArrayAsync(ct);
            foreach(var r in rows){Add("Công việc quá hạn",r.Id,r.Name,r.Overdue,"overdueAll");Add("Công việc sắp hạn (7 ngày)",r.Id,r.Name,r.Soon,"dueSoon");}
        }catch(UnauthorizedAccessException){}
        try
        {
            var rows=(await AttendanceRows(user,f,false,ct)).Where(r=>r.Missing).GroupBy(r=>r.BranchId).ToArray();readable=true;
            var names=await db.Branches.AsNoTracking().Where(b=>rows.Select(r=>r.Key).Contains(b.BranchId)).ToDictionaryAsync(b=>b.BranchId,b=>b.BranchName,ct);
            foreach(var r in rows)Add("Nhân viên thiếu chấm công",r.Key,names.GetValueOrDefault(r.Key,"Chưa phân chi nhánh"),r.Count(),"missingPunch");
        }catch(UnauthorizedAccessException){}
        try
        {
            var facts=ReportFacts(ReportFilter(await ReportTasks(user,f,ct),f),f);readable=true;var local=f.AsOf!.Value.AddHours(7);
            var rows=await facts.Where(r=>r.SubmittedAt==null&&r.DueAt<local).GroupBy(r=>new{r.BranchId,r.Branch}).Select(g=>new{g.Key.BranchId,g.Key.Branch,Count=g.Count()}).ToArrayAsync(ct);
            foreach(var r in rows)Add("Báo cáo quá hạn chưa nộp",r.BranchId,r.Branch,r.Count,"reportsOverdue");
        }catch(UnauthorizedAccessException){}
        var warningDays=ApprovalWarningDays;var cutoff=new DateTimeOffset(f.AsOf!.Value,TimeSpan.Zero).AddDays(-warningDays);
        foreach(var kind in Enum.GetValues<WorkRequestKind>())
        {
            try
            {
                var q=await RequestSource(user,f,kind,ct);readable=true;var rows=await q.Where(r=>r.Status==WorkRequestStatus.Pending&&r.CreatedAt<cutoff)
                    .GroupBy(r=>new{r.BranchId,r.Branch.BranchName}).Select(g=>new{g.Key.BranchId,g.Key.BranchName,Count=g.Count()}).ToArrayAsync(ct);
                foreach(var r in rows)Add($"Đơn từ chờ trên {warningDays} ngày",r.BranchId,r.BranchName,r.Count,"pendingOld");
            }catch(UnauthorizedAccessException){}
        }
        try
        {
            var scopes=await Scopes(user,"requests","ProfileChanges.View",ct);readable=true;var localCutoff=cutoff.ToOffset(TimeSpan.FromHours(7)).DateTime;
            var rows=await Apply(db.EmployeeChangeRequests.AsNoTracking(),scopes,r=>r.EmployeeID,r=>r.Employee.BranchID,r=>r.Employee.DepartmentID)
                .Where(r=>r.Status=="Pending"&&r.RequestDate<localCutoff&&(f.BranchId==null||r.Employee.BranchID==f.BranchId)&&(f.DepartmentId==null||r.Employee.DepartmentID==f.DepartmentId))
                .GroupBy(r=>new{Id=r.Employee.BranchID??0,Name=r.Employee.Branch==null?"Chưa phân chi nhánh":r.Employee.Branch.BranchName}).Select(g=>new{g.Key.Id,g.Key.Name,Count=g.Count()}).ToArrayAsync(ct);
            foreach(var r in rows)Add($"Đề nghị hồ sơ chờ trên {warningDays} ngày",r.Id,r.Name,r.Count,"pendingOld");
        }catch(UnauthorizedAccessException){}
        try
        {
            var scopes=await Scopes(user,"attendance","AttendanceDevices.View",ct);readable=true;var cutoffDevice=new DateTimeOffset(f.AsOf!.Value,TimeSpan.Zero).AddSeconds(-90);
            var q=Apply(db.AttendanceDevices.AsNoTracking(),scopes,d=>null,d=>d.BranchId,d=>null).Where(d=>d.IsActive&&d.IsRegistered&&d.IsupDeviceId!=null&&
                (!d.IsupOnline||d.IsupLastSeenAt==null||d.IsupLastSeenAt<cutoffDevice)&&(f.BranchId==null||d.BranchId==f.BranchId));
            // A device has no department membership. Do not disclose branch-wide devices through a department filter.
            if(f.DepartmentId.HasValue)q=q.Where(_=>false);
            var rows=await q.GroupBy(d=>new{Id=d.BranchId??0,Name=d.Branch==null?"Chưa phân chi nhánh":d.Branch.BranchName}).Select(g=>new{g.Key.Id,g.Key.Name,Count=g.Count()}).ToArrayAsync(ct);
            foreach(var r in rows)Add("Máy chấm công mất kết nối",r.Id,r.Name,r.Count,"devices");
        }catch(UnauthorizedAccessException){}
        try
        {
            var scopes=await Scopes(user,"attendance","AttendanceClosing.View",ct);readable=true;var from=Month(f.From!.Value);var to=Month(f.To!.Value);
            var q=Apply(db.AttendanceClosingPeriods.AsNoTracking(),scopes,p=>null,p=>p.BranchId,p=>null).Where(p=>p.Month>=from&&p.Month<=to&&p.Status!=AttendanceClosingStatus.Closed&&(f.BranchId==null||p.BranchId==f.BranchId));
            if(f.DepartmentId.HasValue)q=q.Where(_=>false);
            var rows=await q.GroupBy(p=>new{p.BranchId,p.Branch.BranchName}).Select(g=>new{g.Key.BranchId,g.Key.BranchName,Count=g.Count()}).ToArrayAsync(ct);
            foreach(var r in rows)Add("Kỳ công chưa hoàn thành",r.BranchId,r.BranchName,r.Count,"closing");
        }catch(UnauthorizedAccessException){}
        try
        {
            var scopes=await Scopes(user,"payroll","Payroll.Report",ct);readable=true;var from=Month(f.From!.Value);var to=Month(f.To!.Value);
            var q=Apply(db.PayrollBatches.AsNoTracking(),scopes,b=>null,b=>b.BranchId,b=>null).Where(b=>b.Month>=from&&b.Month<=to&&(f.BranchId==null||b.BranchId==f.BranchId)&&
                !db.PayrollBatchVersions.Any(v=>v.BatchId==b.Id&&v.Number==b.LatestVersion&&v.Status==PayrollBatchStatus.Closed));
            if(f.DepartmentId.HasValue)q=q.Where(_=>false);
            var rows=await q.GroupBy(b=>new{b.BranchId,b.Branch.BranchName}).Select(g=>new{g.Key.BranchId,g.Key.BranchName,Count=g.Count()}).ToArrayAsync(ct);
            foreach(var r in rows)Add("Kỳ lương chưa hoàn thành",r.BranchId,r.BranchName,r.Count,"payrollOpen");
        }catch(UnauthorizedAccessException){}
        if(!readable)throw new UnauthorizedAccessException();
        block.Branches.AddRange(totals.Select(t=>new ExecutiveBranchFacts(t.Key){Alerts=t.Value}));
        block.Notes.Add("Chỉ tổng hợp nguồn được cấp quyền của từng nhóm và module gốc. Số cảnh báo là số trường hợp cần xem xét, không phải điểm xếp hạng cơ sở.");
        block.Notes.Add($"Đơn từ chờ lâu: trên {warningDays} ngày; máy chấm công quá 90 giây không cập nhật được coi là mất kết nối. Chỉ tính kỳ công/lương đã được tạo. Khi lọc phòng ban, không hiển thị trạng thái thiết bị hoặc kỳ của toàn chi nhánh.");return block;
    }
}
