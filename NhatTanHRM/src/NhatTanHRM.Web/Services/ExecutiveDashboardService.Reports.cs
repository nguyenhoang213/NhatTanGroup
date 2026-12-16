using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed class ExecutiveReportFact
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public int BranchId { get; set; }
    public string Branch { get; set; } = "";
    public DateTime? DueAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? Template { get; set; }
}
public sealed partial class ExecutiveDashboardService
{
    private async Task<IQueryable<WorkTask>> ReportTasks(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var q=(await Tasks(user,f,"reports",true,ct)).Where(t=>t.ReportSchema!=null&&t.ReportSchema.SchemaJson!="[]"&&t.Status!=WorkTaskStatus.Cancelled);
        var start=f.From!.Value.ToDateTime(TimeOnly.MinValue);var end=f.To!.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
        return q.Where(t=>t.DueAt!=null?t.DueAt>=start&&t.DueAt<end:t.CreatedAtUtc>=start.AddHours(-7)&&t.CreatedAtUtc<end.AddHours(-7));
    }
    private IQueryable<WorkTask> ReportFilter(IQueryable<WorkTask> q,ExecutiveFilter f)
    {
        if(f.TemplateId.HasValue)
        {
            var versions=db.WorkTaskTemplateVersions.Where(v=>v.TemplateId==f.TemplateId).Select(v=>v.Id);
            var rootIds=db.WorkTaskSpawns.Where(s=>s.TemplateVersionId!=null&&versions.Contains(s.TemplateVersionId.Value)).Select(s=>s.RootTaskId);
            var scheduleIds=db.WorkRecurringSchedules.Where(s=>s.TemplateVersionId!=null&&versions.Contains(s.TemplateVersionId.Value)).Select(s=>s.Id);
            q=q.Where(t=>rootIds.Contains(t.Id)||t.RecurringScheduleId!=null&&scheduleIds.Contains(t.RecurringScheduleId.Value)||
                db.WorkTaskTemplates.Any(template=>template.Id==f.TemplateId&&template.SourceTaskId==t.Id));
        }
        if(f.ScheduleId.HasValue)q=q.Where(t=>t.RecurringScheduleId==f.ScheduleId);
        return q;
    }
    private IQueryable<ExecutiveReportFact> ReportFacts(IQueryable<WorkTask> q,ExecutiveFilter f)=>q.Select(t=>new ExecutiveReportFact
    {
        Id=t.Id,Title=t.Title,BranchId=t.BranchId??0,Branch=t.Branch==null?"Chưa phân chi nhánh":t.Branch.BranchName,DueAt=t.DueAt,
        SubmittedAt=db.WorkTaskReportSubmissions.Where(s=>s.WorkTaskId==t.Id&&s.SchemaVersion==t.ReportSchema!.Version&&s.SubmittedAtUtc<=f.AsOf).OrderByDescending(s=>s.Id).Select(s=>(DateTime?)s.SubmittedAtUtc).FirstOrDefault(),
        Template=db.WorkRecurringSchedules.Where(s=>s.Id==t.RecurringScheduleId).Select(s=>s.Name).FirstOrDefault()
    });
    private async Task<ExecutiveBlock> Reports(string user,ExecutiveFilter f,CancellationToken ct)
    {
        var source=await ReportTasks(user,f,ct);var q=ReportFacts(ReportFilter(source,f),f);var block=New("reports",f);var local=f.AsOf!.Value.AddHours(7);
        var counts=await q.GroupBy(_=>1).Select(g=>new{Expected=g.Count(),Submitted=g.Count(r=>r.SubmittedAt!=null),Overdue=g.Count(r=>r.SubmittedAt==null&&r.DueAt<local),Late=g.Count(r=>r.SubmittedAt!=null&&r.DueAt!=null&&r.SubmittedAt.Value.AddHours(7)>r.DueAt)}).SingleOrDefaultAsync(ct);
        block.Total=counts?.Expected??0;
        block.Metrics.Add(new("reports","Báo cáo chưa nộp",(counts?.Expected??0)-(counts?.Submitted??0),"báo cáo","Công việc đã tạo có biểu mẫu, theo hạn nộp trong kỳ (không có hạn thì theo ngày tạo). Chỉ công nhận phiên bản biểu mẫu hiện tại."));
        block.Charts.Add(Chart("report-submission","Tổng hợp nộp báo cáo","bar",["Cần nộp","Đã nộp","Chưa nộp","Quá hạn chưa nộp"],"Báo cáo",[counts?.Expected??0,counts?.Submitted??0,(counts?.Expected??0)-(counts?.Submitted??0),counts?.Overdue??0]));
        var branches=await q.GroupBy(r=>r.BranchId).Select(g=>new{Id=g.Key,Expected=g.Count(),Submitted=g.Count(r=>r.SubmittedAt!=null)}).ToArrayAsync(ct);
        block.Branches.AddRange(branches.Select(b=>new ExecutiveBranchFacts(b.Id){Reports=Rate(b.Submitted,b.Expected)}));
        var rows=await q.OrderBy(r=>r.SubmittedAt!=null).ThenBy(r=>r.DueAt).ThenBy(r=>r.Id).Skip((f.Page-1)*25).Take(25).ToArrayAsync(ct);
        block.Reports.AddRange(rows.Select(r=>new ExecutiveReportRow(r.Id,r.Title,r.Branch,r.DueAt,r.SubmittedAt,r.SubmittedAt==null&&r.DueAt<local,r.Template)));
        var sourceIds=source.Select(t=>t.Id);var scheduleIds=source.Where(t=>t.RecurringScheduleId!=null).Select(t=>t.RecurringScheduleId!.Value);
        block.Schedules.AddRange(await db.WorkRecurringSchedules.AsNoTracking().Where(s=>scheduleIds.Contains(s.Id)).OrderBy(s=>s.Name).Select(s=>new ExecutiveOption(s.Id,s.Name)).ToArrayAsync(ct));
        var versionIds=db.WorkTaskSpawns.Where(s=>sourceIds.Contains(s.RootTaskId)).Select(s=>s.TemplateVersionId)
            .Concat(db.WorkRecurringSchedules.Where(s=>scheduleIds.Contains(s.Id)).Select(s=>s.TemplateVersionId));
        var templateIds=db.WorkTaskTemplateVersions.Where(v=>versionIds.Contains(v.Id)).Select(v=>v.TemplateId);
        block.Templates.AddRange(await db.WorkTaskTemplates.AsNoTracking().Where(t=>templateIds.Contains(t.Id)||sourceIds.Contains(t.SourceTaskId)).OrderBy(t=>t.Name).Select(t=>new ExecutiveOption(t.Id,t.Name)).ToArrayAsync(ct));
        block.Notes.Add($"{counts?.Late??0} báo cáo đã nộp trễ. Biểu mẫu và lịch lấy từ Workspace, không cố định danh sách loại báo cáo; lịch chưa sinh công việc không được giả định là một báo cáo thiếu.");
        block.Notes.Add("Nhấn báo cáo để xem nội dung. Mỗi công việc tính một báo cáo, các lần nộp không làm tăng số đã nộp.");return block;
    }
    public async Task<RecordDetailsViewModel> ReportContent(string user,int id,ExecutiveFilter filter,CancellationToken ct)
    {
        var f=Normalize(filter,DateTime.UtcNow);await ValidateScope(user,f,ct);
        var task=await ReportFilter(await ReportTasks(user,f,ct),f).Where(t=>t.Id==id).Select(t=>new{t.Id,t.Title,t.ReportSchema!.Version}).SingleOrDefaultAsync(ct)??throw new UnauthorizedAccessException();
        var submission=await db.WorkTaskReportSubmissions.AsNoTracking().Where(s=>s.WorkTaskId==id&&s.SchemaVersion==task.Version&&s.SubmittedAtUtc<=f.AsOf).OrderByDescending(s=>s.Id).FirstOrDefaultAsync(ct);
        var fields=new List<RecordDetailField>{new("Công việc",task.Title),new("Trạng thái",submission==null?"Chưa nộp":"Đã nộp"),new("Thời điểm nộp",submission?.SubmittedAtUtc.AddHours(7).ToString("dd/MM/yyyy HH:mm"))};
        if(submission!=null)
        {
            try
            {
                using var values=JsonDocument.Parse(submission.ValuesJson);
                foreach(var field in WorkTaskReportService.Read(submission.SchemaJson))
                    fields.Add(new(field.Name,values.RootElement.TryGetProperty(field.Key,out var value)?value.ToString():"Chưa nhập"));
            }
            catch(Exception error) when(error is JsonException or InvalidOperationException){fields.Add(new("Nội dung","Dữ liệu báo cáo không đọc được. Vui lòng xem tại công việc nguồn."));}
        }
        return new("Nội dung báo cáo","ExecutiveDashboard",id,fields,CanEdit:false);
    }
}
