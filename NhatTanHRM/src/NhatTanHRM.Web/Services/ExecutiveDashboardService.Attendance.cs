using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed record ExecutiveAttendanceFact(int EmployeeId,int BranchId,DateOnly Day,bool Present,bool Late,bool Early,bool Missing);
public sealed partial class ExecutiveDashboardService
{
    public static IReadOnlyList<ExecutiveAttendanceFact> AttendanceFacts(int employee,int branch,PersonalAttendanceViewModel report,DateOnly from,DateOnly to,DateTime nowVietnam)
    {
        var rows=new List<ExecutiveAttendanceFact>();
        // The source includes adjacent dates to resolve overnight shifts and weekly rules.
        // Each monthly batch owns only its calendar month, otherwise boundary days count twice.
        foreach(var day in report.Shifts.Where(d=>d.Key>=from&&d.Key<=to&&d.Key>=report.Month&&d.Key<report.Month.AddMonths(1)))
        {
            var periods=day.Value.SelectMany(s=>s.Periods).Where(p=>p.ExpectedEnd<=nowVietnam&&p.RequiredMinutes>0&&(p.CheckInRequired||p.CheckOutRequired)&&!p.IsFullyExcused&&!p.IsHolidayExcused).ToArray();
            if(periods.Length==0)continue;
            rows.Add(new(employee,branch,day.Key,periods.Any(p=>p.CheckIn.HasValue&&!p.CheckInFromSchedule||p.CheckOut.HasValue&&!p.CheckOutFromSchedule),
                periods.Any(p=>p.HasLateViolation),periods.Any(p=>p.HasEarlyViolation),periods.Any(p=>p.HasMissingPunch||p.RequiresReview)));
        }
        return rows;
    }
    private async Task<List<ExecutiveAttendanceFact>> AttendanceRows(string user,ExecutiveFilter f,bool previous,CancellationToken ct)
    {
        var people=await People(f,await Scopes(user,"attendance","ManagedAttendance.View",ct)).Select(e=>new{e.EmployeeID,e.BranchID}).ToArrayAsync(ct);
        var prior=Previous(f);var from=previous?prior.From:f.From!.Value;var to=EffectiveEnd(f);var result=new List<ExecutiveAttendanceFact>();
        if(to<from)return result;
        foreach(var chunk in people.Chunk(500))
        {
            var ids=chunk.Select(e=>e.EmployeeID).ToArray();var branchById=chunk.ToDictionary(e=>e.EmployeeID,e=>e.BranchID??0);
            for(var month=Month(from);month<=Month(to);month=month.AddMonths(1))
            {
                var confirmations=await db.AttendanceClosingConfirmations.AsNoTracking().Where(c=>ids.Contains(c.EmployeeId)&&c.Period.Month==month&&c.Kind==AttendanceClosingConfirmationKind.Holiday&&
                    db.Employees.Any(e=>e.EmployeeID==c.EmployeeId&&e.BranchID==c.Period.BranchId&&(!e.StartDate.HasValue||c.Day>=DateOnly.FromDateTime(e.StartDate.Value)))).ToArrayAsync(ct);
                var batch=await attendance.BuildManyAsync(ids,month,ct,confirmations);
                foreach(var (id,report) in batch.Reports)result.AddRange(AttendanceFacts(id,branchById[id],report,from,to,f.AsOf!.Value.AddHours(7)));
            }
        }
        return result;
    }
    private async Task<ExecutiveBlock> Attendance(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var block=New("attendance",f);var rows=await AttendanceRows(user,f,true,ct);var current=rows.Where(r=>r.Day>=f.From&&r.Day<=f.To).ToArray();var previous=Previous(f);
        var before=rows.Where(r=>r.Day>=previous.From&&r.Day<=previous.To).ToArray();
        var people=People(f,await Scopes(user,"attendance","ManagedAttendance.View",ct)).Where(e=>e.isActive);
        var today=Today(f);var todayFrom=new DateTimeOffset(UtcStart(today),TimeSpan.Zero);var todayTo=todayFrom.AddDays(1);
        var present=await db.AttendanceEvents.AsNoTracking().Where(e=>e.EmployeeId!=null&&people.Any(p=>p.EmployeeID==e.EmployeeId)&&e.Kind==AttendanceEventKind.Punch&&
            (e.Status==AttendanceEventStatus.Mapped||e.Status==AttendanceEventStatus.Recorded)&&e.OccurredAt>=todayFrom&&e.OccurredAt<todayTo&&e.OccurredAt<=new DateTimeOffset(f.AsOf!.Value,TimeSpan.Zero))
            .Select(e=>e.EmployeeId).Distinct().CountAsync(ct);
        block.Metrics.Add(new("present","Nhân viên có mặt hôm nay",present,"người","Nhân viên đang hoạt động có lượt chấm công hợp lệ hôm nay (giờ Việt Nam); chỉ số này luôn theo hôm nay."));
        block.Metrics.Add(new("attendance","Tỷ lệ chuyên cần",Rate(current.Count(r=>r.Present),current.Length),"%","Số ngày-người có chấm công / ngày-người có khung ca bắt buộc đã kết thúc; loại khung được miễn hoàn toàn/ngày lễ. Không thay công hưởng lương.",Rate(before.Count(r=>r.Present),before.Length)));
        var buckets=WorkAnalyticsCalendar.Buckets(f.From!.Value,f.To!.Value,"auto");
        block.Charts.Add(new("attendance-days","Chấm công theo ngày","line",buckets.Select(b=>b.Label).ToArray(),
            [new("Có chấm công",buckets.Select(b=>(decimal?)current.Count(r=>r.Day>=b.From&&r.Day<=b.To&&r.Present)).ToArray()),
             new("Có ca bắt buộc đã kết thúc",buckets.Select(b=>(decimal?)current.Count(r=>r.Day>=b.From&&r.Day<=b.To)).ToArray())]));
        block.Charts.Add(Chart("attendance-status","Tình trạng chấm công","bar",["Đúng giờ, đủ lượt","Đi muộn","Về sớm","Vắng lượt chấm"],"%",
            [Rate(current.Count(r=>r.Present&&!r.Late&&!r.Early&&!r.Missing),current.Length),Rate(current.Count(r=>r.Late),current.Length),Rate(current.Count(r=>r.Early),current.Length),Rate(current.Count(r=>!r.Present),current.Length)],
            "Đi muộn và về sớm có thể trùng một ngày-người nên các tỷ lệ không cộng thành 100%. Ca chưa kết thúc không bị tính vắng/thiếu."));
        var grouped=current.GroupBy(r=>r.BranchId).ToArray();var names=await db.Branches.AsNoTracking().Where(b=>grouped.Select(g=>g.Key).Contains(b.BranchId)).ToDictionaryAsync(b=>b.BranchId,b=>b.BranchName,ct);
        block.Branches.AddRange(grouped.Select(g=>new ExecutiveBranchFacts(g.Key){Attendance=Rate(g.Count(r=>r.Present),g.Count())}));
        block.Charts.Add(Chart("attendance-branches","Chuyên cần giữa các cơ sở","bar",grouped.Select(g=>names.GetValueOrDefault(g.Key,"Chưa phân chi nhánh")),"%",grouped.Select(g=>Rate(g.Count(r=>r.Present),g.Count()))));
        var missing=current.Count(r=>r.Missing);if(missing>0)block.Items.Add(new("Thiếu chấm công",$"{missing} ngày-người có ca đã kết thúc cần rà soát.","/ExecutiveDashboard/Details?metric=missingPunch",null,missing));
        block.Notes.Add("Đã xét đơn được duyệt, ngày lễ và ca qua đêm. Lượt được tạo tự động từ lịch không tính là có mặt thực tế.");
        block.Notes.Add("Chi nhánh/phòng ban theo hồ sơ nhân viên hiện tại. Không có ca bắt buộc thì tỷ lệ là chưa có dữ liệu; không coi là 0% hay 100%. So sánh cùng số ngày liền trước.");return block;
    }
}
