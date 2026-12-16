using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed class ExecutiveRequestDetailFact
{
    public int Id { get; set; }
    public string Name { get; set; }="";
    public string Branch { get; set; }="";
    public string Detail { get; set; }="";
    public string Url { get; set; }="";
}
public sealed partial class ExecutiveDashboardService
{
    public static string DetailGroup(string metric)=>MetricGroups.GetValueOrDefault(metric)??metric switch
    {"missingPunch" or "devices" or "closing"=>"attendance","expiring"=>"personnel","dueSoon" or "overdueAll"=>"work","pendingOld"=>"requests","payrollOpen"=>"payroll","reportsOverdue"=>"reports",_=>throw new RequestRuleException("Chỉ số không hợp lệ.")};
    public async Task<ExecutiveDetails> Details(string user,string metric,ExecutiveFilter filter,CancellationToken ct)
    {
        var f=Normalize(filter,DateTime.UtcNow);await ValidateScope(user,f,ct);var group=DetailGroup(metric);await Scope(user,Permission(group),ct);
        if(!MetricGroups.ContainsKey(metric)&&metric!="missingPunch")await Scope(user,Permission("alerts"),ct);
        var skip=(f.Page-1)*50;
        if(metric=="employees"||metric=="present")
        {
            var q=People(f,await Scopes(user,group,metric=="employees"?"Employees.View":"ManagedAttendance.View",ct)).Where(e=>e.isActive);
            if(metric=="present")
            {
                var from=new DateTimeOffset(UtcStart(Today(f)),TimeSpan.Zero);var to=from.AddDays(1);var now=new DateTimeOffset(f.AsOf!.Value,TimeSpan.Zero);
                q=q.Where(e=>db.AttendanceEvents.Any(p=>p.EmployeeId==e.EmployeeID&&p.Kind==AttendanceEventKind.Punch&&(p.Status==AttendanceEventStatus.Mapped||p.Status==AttendanceEventStatus.Recorded)&&p.OccurredAt>=from&&p.OccurredAt<to&&p.OccurredAt<=now));
            }
            var total=await q.CountAsync(ct);var rows=await q.OrderBy(e=>e.EmployeeCode).Skip(skip).Take(50).Select(e=>new{e.EmployeeID,e.EmployeeCode,e.LastName,e.FirstName,Branch=e.Branch==null?"Chưa phân chi nhánh":e.Branch.BranchName}).ToArrayAsync(ct);
            return new(metric=="employees"?"Nhân viên đang hoạt động":"Nhân viên có chấm công hôm nay",f,metric,total,rows.Select(e=>new ExecutiveDetailRow(e.LastName+" "+e.FirstName,e.Branch,e.EmployeeCode,metric=="employees"?$"/Employee/Details/{e.EmployeeID}":$"/ManagedAttendance?keyword={Uri.EscapeDataString(e.EmployeeCode)}")).ToArray(),"Danh sách chỉ trong phạm vi được cấp quyền; chỉ số có mặt luôn theo hôm nay giờ Việt Nam.");
        }
        if(metric is "attendance" or "missingPunch")
        {
            var facts=(await AttendanceRows(user,f,false,ct)).Where(r=>metric!="missingPunch"||r.Missing).OrderBy(r=>r.Day).ThenBy(r=>r.EmployeeId).ToArray();var selected=facts.Skip(skip).Take(50).ToArray();var ids=selected.Select(r=>r.EmployeeId).Distinct().ToArray();
            var names=await People(f,await Scopes(user,"attendance","ManagedAttendance.View",ct)).Where(e=>ids.Contains(e.EmployeeID)).Select(e=>new{e.EmployeeID,Name=e.LastName+" "+e.FirstName,e.EmployeeCode,Branch=e.Branch==null?"Chưa phân chi nhánh":e.Branch.BranchName}).ToDictionaryAsync(e=>e.EmployeeID,ct);
            return new(metric=="attendance"?"Chi tiết ngày-người chuyên cần":"Thiếu chấm công cần rà soát",f,metric,facts.Length,selected.Select(r=>new ExecutiveDetailRow(names[r.EmployeeId].Name,names[r.EmployeeId].Branch,$"{r.Day:dd/MM/yyyy} · {(r.Present?"Có chấm":"Vắng lượt chấm")}{(r.Late?" · Muộn":"")}{(r.Early?" · Về sớm":"")}{(r.Missing?" · Thiếu/cần rà soát":"")}",$"/ManagedAttendance?month={r.Day.Month}&year={r.Day.Year}&keyword={Uri.EscapeDataString(names[r.EmployeeId].EmployeeCode)}")).ToArray(),"Khung ca bắt buộc đã kết thúc, theo chính bộ tính chấm công; mỗi nhân viên/ngày tính một lần.");
        }
        if(group=="work")
        {
            var q=await Tasks(user,f,"work",false,ct);
            if(metric is "inProgress" or "overdue")q=WorkTaskAnalyticsQuery.DateFilter(q,f.From,f.To,"activity",f.AsOf!.Value.AddHours(7));
            var facts=WorkTaskTimeStatistics.Project(q,f.AsOf!.Value);
            facts=metric switch{"inProgress"=>facts.Where(r=>r.Task.Status==WorkTaskStatus.InProgress),"overdue" or "overdueAll"=>facts.Where(r=>r.Overdue),"dueSoon"=>facts.Where(r=>r.DueSoon),_=>facts.Where(r=>r.Task.Status==WorkTaskStatus.Completed&&r.Task.CompletedAt>=UtcStart(f.From!.Value)&&r.Task.CompletedAt<UtcStart(f.To!.Value.AddDays(1))&&r.Task.CompletedAt<=f.AsOf)};
            var total=await facts.CountAsync(ct);var rows=await facts.OrderBy(r=>r.Task.DueAt).ThenBy(r=>r.Task.Id).Skip(skip).Take(50).Select(r=>new{r.Task.Id,r.Task.Title,r.Task.Status,r.Task.DueAt,r.OnTime,r.Late,Branch=r.Task.Branch==null?"Chưa phân chi nhánh":r.Task.Branch.BranchName}).ToArrayAsync(ct);
            return new("Chi tiết công việc",f,metric,total,rows.Select(r=>new ExecutiveDetailRow(r.Title,r.Branch,$"{WorkTaskStatusText.Get(r.Status)} · hạn {r.DueAt:dd/MM/yyyy HH:mm}{(metric=="onTime"?r.OnTime?" · Đúng hạn":r.Late?" · Trễ hạn":" · Thiếu hạn snapshot":"")}",$"/WorkManagement/Details/{r.Id}")).ToArray(),"Giữ quyền riêng tư, membership và công thức WorkTaskTimeStatistics; không coi deadline hiện tại là hạn hoàn tất snapshot.");
        }
        if(metric is "reports" or "reportsOverdue")
        {
            var q=ReportFacts(ReportFilter(await ReportTasks(user,f,ct),f),f).Where(r=>r.SubmittedAt==null);if(metric=="reportsOverdue"){var now=f.AsOf!.Value.AddHours(7);q=q.Where(r=>r.DueAt<now);}
            var total=await q.CountAsync(ct);var rows=await q.OrderBy(r=>r.DueAt).ThenBy(r=>r.Id).Skip(skip).Take(50).ToArrayAsync(ct);
            return new("Báo cáo chưa nộp",f,metric,total,rows.Select(r=>new ExecutiveDetailRow(r.Title,r.Branch,$"Chưa nộp · hạn {r.DueAt:dd/MM/yyyy HH:mm}",$"/ExecutiveDashboard/Report{FilterQuery(f)}&id={r.Id}")).ToArray(),"Chỉ công việc đã được tạo và có biểu mẫu; một lần nộp đúng phiên bản biểu mẫu được tính đã nộp.");
        }
        if(metric=="payroll")
        {
            var q=(await SalaryResults(user,f,false,ct)).Where(r=>r.BatchVersion.Batch.Month>=Month(f.From!.Value)&&r.BatchVersion.Batch.Month<=Month(f.To!.Value));var total=await q.CountAsync(ct);
            var rows=await q.OrderBy(r=>r.EmployeeCode).ThenBy(r=>r.Id).Skip(skip).Take(50).Select(r=>new{r.EmployeeName,r.EmployeeCode,Branch=r.BatchVersion.Batch.Branch.BranchName,r.BatchVersion.Batch.Month,r.TotalIncome,r.Net}).ToArrayAsync(ct);
            return new("Kết quả lương dự kiến đã tính",f,metric,total,rows.Select(r=>new ExecutiveDetailRow(r.EmployeeName,r.Branch,$"{r.Month:MM/yyyy} · Thu nhập {r.TotalIncome:N2} · Thực lĩnh {r.Net:N2} VNĐ")).ToArray(),"Chỉ phiên bản mới nhất đã tính hợp lệ. Không tính lại lương hoặc giả định người chưa có kết quả là 0.");
        }
        if(group=="requests")return await RequestDetails(user,f,metric,ct);
        if(metric=="expiring")
        {
            var q=Apply(db.EmployeeContracts.AsNoTracking(),await Scopes(user,"personnel","Contracts.View",ct),c=>c.EmployeeID,c=>c.Employee.BranchID,c=>c.Employee.DepartmentID)
                .Where(c=>(f.BranchId==null||c.Employee.BranchID==f.BranchId)&&(f.DepartmentId==null||c.Employee.DepartmentID==f.DepartmentId)).ExpiringWithinWarningPeriod(Today(f).ToDateTime(TimeOnly.MinValue));
            var total=await q.CountAsync(ct);var rows=await q.OrderBy(c=>c.EndDate).Skip(skip).Take(50).Select(c=>new{c.ContractID,c.ContractCode,c.EndDate,Name=c.Employee.LastName+" "+c.Employee.FirstName,Branch=c.Employee.Branch==null?"Chưa phân chi nhánh":c.Employee.Branch.BranchName}).ToArrayAsync(ct);
            return new("Hợp đồng sắp hết hạn",f,metric,total,rows.Select(r=>new ExecutiveDetailRow(r.Name,r.Branch,$"{r.ContractCode} · hết hạn {r.EndDate:dd/MM/yyyy}",$"/EmployeeContract/Details/{r.ContractID}")).ToArray(),"Dùng quy tắc cảnh báo hết hạn của hợp đồng hiện có.");
        }
        if(metric=="devices")
        {
            var cutoff=new DateTimeOffset(f.AsOf!.Value,TimeSpan.Zero).AddSeconds(-90);
            var q=Apply(db.AttendanceDevices.AsNoTracking(),await Scopes(user,"attendance","AttendanceDevices.View",ct),d=>null,d=>d.BranchId,d=>null).Where(d=>d.IsActive&&d.IsRegistered&&d.IsupDeviceId!=null&&(!d.IsupOnline||d.IsupLastSeenAt==null||d.IsupLastSeenAt<cutoff)&&(f.BranchId==null||d.BranchId==f.BranchId));
            if(f.DepartmentId!=null)q=q.Where(_=>false);var total=await q.CountAsync(ct);var rows=await q.OrderBy(d=>d.Id).Skip(skip).Take(50).Select(d=>new{d.Id,d.Name,d.Code,Branch=d.Branch==null?"Chưa phân chi nhánh":d.Branch.BranchName}).ToArrayAsync(ct);
            return new("Thiết bị ISUP mất kết nối",f,metric,total,rows.Select(r=>new ExecutiveDetailRow(r.Name,r.Branch,r.Code,$"/Attendance/DeviceDetails/{r.Id}")).ToArray(),"Ngưỡng online 90 giây như trang thiết bị; không tải khóa kết nối hoặc thông tin xác thực thiết bị.");
        }
        if(metric=="closing")
        {
            var q=Apply(db.AttendanceClosingPeriods.AsNoTracking(),await Scopes(user,"attendance","AttendanceClosing.View",ct),p=>null,p=>p.BranchId,p=>null).Where(p=>p.Month>=Month(f.From!.Value)&&p.Month<=Month(f.To!.Value)&&p.Status!=AttendanceClosingStatus.Closed&&(f.BranchId==null||p.BranchId==f.BranchId));
            if(f.DepartmentId!=null)q=q.Where(_=>false);var total=await q.CountAsync(ct);var rows=await q.OrderBy(p=>p.Month).Skip(skip).Take(50).Select(p=>new{p.Month,p.Status,p.BranchId,p.Branch.BranchName}).ToArrayAsync(ct);
            return new("Kỳ công chưa hoàn thành",f,metric,total,rows.Select(r=>new ExecutiveDetailRow($"Kỳ {r.Month:MM/yyyy}",r.BranchName,r.Status.ToString(),$"/AttendanceClosing?month={r.Month.Month}&year={r.Month.Year}&branchId={r.BranchId}")).ToArray(),"Kỳ đã tồn tại, chưa ở trạng thái Chốt; không tự tạo kỳ hoặc hiển thị dữ liệu toàn chi nhánh qua bộ lọc phòng ban.");
        }
        if(metric=="payrollOpen")
        {
            var q=Apply(db.PayrollBatches.AsNoTracking(),await Scopes(user,"payroll","Payroll.Report",ct),b=>null,b=>b.BranchId,b=>null).Where(b=>b.Month>=Month(f.From!.Value)&&b.Month<=Month(f.To!.Value)&&(f.BranchId==null||b.BranchId==f.BranchId)&&!db.PayrollBatchVersions.Any(v=>v.BatchId==b.Id&&v.Number==b.LatestVersion&&v.Status==PayrollBatchStatus.Closed));
            if(f.DepartmentId!=null)q=q.Where(_=>false);var total=await q.CountAsync(ct);var rows=await q.OrderBy(b=>b.Month).Skip(skip).Take(50).Select(b=>new{b.Month,b.BranchId,b.Branch.BranchName}).ToArrayAsync(ct);
            return new("Kỳ lương chưa hoàn thành",f,metric,total,rows.Select(r=>new ExecutiveDetailRow($"Kỳ {r.Month:MM/yyyy}",r.BranchName,"Chưa chốt phiên bản mới nhất",$"/Payroll?month={r.Month:yyyy-MM-dd}&branchId={r.BranchId}")).ToArray(),"Chỉ trạng thái kỳ; không ghi dữ liệu bảng lương.");
        }
        throw new RequestRuleException("Chỉ số không hợp lệ.");
    }
    private async Task<ExecutiveDetails> RequestDetails(string user,ExecutiveFilter f,string metric,CancellationToken ct)
    {
        IQueryable<ExecutiveRequestDetailFact>? query=null;var from=new DateTimeOffset(UtcStart(f.From!.Value),TimeSpan.Zero);var end=new DateTimeOffset(UtcStart(f.To!.Value.AddDays(1)),TimeSpan.Zero);var old=new DateTimeOffset(f.AsOf!.Value,TimeSpan.Zero).AddDays(-ApprovalWarningDays);
        foreach(var kind in Enum.GetValues<WorkRequestKind>())
        {
            IQueryable<WorkRequest> source;try{source=await RequestSource(user,f,kind,ct);}catch(UnauthorizedAccessException){continue;}
            source=source.Where(r=>r.Status==WorkRequestStatus.Pending);source=metric=="pendingOld"?source.Where(r=>r.CreatedAt<old):source.Where(r=>r.CreatedAt>=from&&r.CreatedAt<end);
            var label=kind switch{WorkRequestKind.Leave=>"Nghỉ phép",WorkRequestKind.Overtime=>"Tăng ca",_=>"Giải trình"};var prefix=kind==WorkRequestKind.AttendanceExplanation?"/AttendanceExplanation/Details/":"/WorkRequests/Details/";
            var part=source.Select(r=>new ExecutiveRequestDetailFact{Id=r.Id,Name=r.Employee.LastName+" "+r.Employee.FirstName,Branch=r.Branch.BranchName,Detail=label,Url=prefix+r.Id});
            query=query==null?part:query.Concat(part);
        }
        if(await permissions.GetScopeAsync(user,"ProfileChanges.View",ct)!=null)
        {
            var source=Apply(db.EmployeeChangeRequests.AsNoTracking(),await Scopes(user,"requests","ProfileChanges.View",ct),r=>r.EmployeeID,r=>r.Employee.BranchID,r=>r.Employee.DepartmentID)
                .Where(r=>r.Status=="Pending"&&(f.BranchId==null||r.Employee.BranchID==f.BranchId)&&(f.DepartmentId==null||r.Employee.DepartmentID==f.DepartmentId));
            source=metric=="pendingOld"?source.Where(r=>r.RequestDate<old.ToOffset(TimeSpan.FromHours(7)).DateTime):source.Where(r=>r.RequestDate>=f.From.Value.ToDateTime(TimeOnly.MinValue)&&r.RequestDate<f.To!.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));
            var part=source.Select(r=>new ExecutiveRequestDetailFact{Id=r.RequestID,Name=r.Employee.LastName+" "+r.Employee.FirstName,Branch=r.Employee.Branch==null?"Chưa phân chi nhánh":r.Employee.Branch.BranchName,Detail="Thay đổi hồ sơ",Url="/EmployeeChangeRequests/Details/"+r.RequestID});query=query==null?part:query.Concat(part);
        }
        if(query==null)throw new UnauthorizedAccessException();var total=await query.CountAsync(ct);var rows=await query.OrderBy(r=>r.Id).ThenBy(r=>r.Detail).Skip((f.Page-1)*50).Take(50).ToArrayAsync(ct);
        return new("Đơn từ chờ duyệt",f,metric,total,rows.Select(r=>new ExecutiveDetailRow(r.Name,r.Branch,r.Detail+" · #"+r.Id,r.Url)).ToArray(),metric=="pendingOld"?$"Đơn chờ trên {ApprovalWarningDays} ngày.":"Đơn gửi trong kỳ, đang chờ xử lý; chỉ loại đơn được phép xem.");
    }
}
