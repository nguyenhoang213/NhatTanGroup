using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkTaskMetadataService
{
    public static async Task<WorkMetadataCatalog> Catalog(ApplicationDbContext db,int workspaceId,CancellationToken ct)=>new(){
        WorkspaceId=workspaceId,
        Statuses=await db.WorkWorkspaceStatuses.AsNoTracking().Where(x=>x.WorkspaceId==workspaceId).OrderBy(x=>x.SortOrder).ThenBy(x=>x.Id).ToListAsync(ct),
        Priorities=await db.WorkWorkspacePriorities.AsNoTracking().Where(x=>x.WorkspaceId==workspaceId).ToListAsync(ct),
        Labels=await db.WorkWorkspaceLabels.AsNoTracking().Where(x=>x.WorkspaceId==workspaceId).OrderBy(x=>x.Name).ToListAsync(ct),
        Fields=await db.WorkCustomFieldDefinitions.AsNoTracking().Include(x=>x.Options).Where(x=>x.WorkspaceId==workspaceId).OrderBy(x=>x.SortOrder).ThenBy(x=>x.Id).ToListAsync(ct)};
    public static async Task Initialize(ApplicationDbContext db,WorkTask task,CancellationToken ct)
    {
        if(task.WorkspaceId==null)return;
        var fields=await db.WorkCustomFieldDefinitions.Include(f=>f.Options).Where(f=>f.WorkspaceId==task.WorkspaceId && !f.IsArchived).ToListAsync(ct);
        task.RequiredFieldIdsJson=JsonSerializer.Serialize(fields.Where(f=>f.IsRequired).Select(f=>f.Id).Order());
        foreach(var field in fields.Where(f=>!string.IsNullOrWhiteSpace(f.DefaultValue))){
            var value=WorkTaskMetadataPolicy.Parse(field,field.DefaultValue);value.Task=task;
            await EmployeeValue(db,task,value,ct);db.WorkTaskFieldValues.Add(value);
        }
    }
    public static async Task EmployeeValue(ApplicationDbContext db,WorkTask task,WorkTaskFieldValue value,CancellationToken ct)
    {
        if(value.EmployeeId is not int id)return;
        if(!await db.Users.AnyAsync(u=>u.EmployeeID==id && u.isActive && u.Employee!=null && u.Employee.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow),ct) ||
           task.WorkspaceId is not int ws || !await WorkWorkspaceAccess.Memberships(db,id).AnyAsync(w=>w.Id==ws,ct))
            throw new RequestRuleException("Giá trị nhân viên phải là thành viên đang hoạt động của không gian.");
    }
    public static async Task Save(ApplicationDbContext db,WorkTask task,WorkTaskMetadataModel form,CancellationToken ct)
    {
        if(task.WorkspaceId is not int ws)throw new RequestRuleException("Nhãn và trường tùy chỉnh thuộc không gian chung của công việc.");
        WorkTaskWorkflowPolicy.StructureChange(task);
        if(await db.WorkTaskOperationalRequests.AnyAsync(r=>r.WorkTaskId==task.Id && r.Status==WorkOperationalStatus.Pending,ct))throw new RequestRuleException("Xử lý yêu cầu đang mở trước khi sửa dữ liệu.");
        if(form.Values.Count>100 || form.LabelIds.Length>100 || form.LabelIds.Distinct().Count()!=form.LabelIds.Length)throw new RequestRuleException("Tối đa 100 trường và nhãn không trùng.");
        var labels=await db.WorkTaskLabels.Include(l=>l.Label).Where(l=>l.WorkTaskId==task.Id).ToListAsync(ct);
        var retained=labels.Select(l=>l.LabelId).ToArray();
        if(await db.WorkWorkspaceLabels.CountAsync(l=>form.LabelIds.Contains(l.Id) && l.WorkspaceId==ws && (!l.IsArchived || retained.Contains(l.Id)),ct)!=form.LabelIds.Length)throw new RequestRuleException("Nhãn khác không gian, đã lưu trữ hoặc không tồn tại.");
        var fields=await db.WorkCustomFieldDefinitions.Include(f=>f.Options).Where(f=>f.WorkspaceId==ws).ToListAsync(ct);
        var values=await db.WorkTaskFieldValues.Where(v=>v.WorkTaskId==task.Id).ToListAsync(ct);
        var required=task.RequiredFieldIdsJson==null?[]:JsonSerializer.Deserialize<int[]>(task.RequiredFieldIdsJson)??[];
        foreach(var (id,raw) in form.Values){
            var field=fields.SingleOrDefault(f=>f.Id==id && (!f.IsArchived || required.Contains(f.Id)))??throw new RequestRuleException("Trường không còn hoạt động trong không gian nguồn.");
            var old=values.SingleOrDefault(v=>v.FieldId==id);
            var parsed=WorkTaskMetadataPolicy.Parse(field,raw,old?.OptionIdsJson==null?[]:JsonSerializer.Deserialize<int[]>(old.OptionIdsJson));
            // Unchanged historical employee values remain valid after membership changes.
            if(old?.EmployeeId!=parsed.EmployeeId)await EmployeeValue(db,task,parsed,ct);
            if(old==null){parsed.WorkTaskId=task.Id;db.WorkTaskFieldValues.Add(parsed);}
            else{old.FieldVersion=parsed.FieldVersion;old.TextValue=parsed.TextValue;old.NumberValue=parsed.NumberValue;old.DateValue=parsed.DateValue;old.BooleanValue=parsed.BooleanValue;old.EmployeeId=parsed.EmployeeId;old.OptionIdsJson=parsed.OptionIdsJson;}
        }
        db.WorkTaskLabels.RemoveRange(labels.Where(l=>!form.LabelIds.Contains(l.LabelId)));
        foreach(var id in form.LabelIds.Except(retained))db.WorkTaskLabels.Add(new(){WorkTaskId=task.Id,LabelId=id});
        task.UpdatedAtUtc=DateTime.UtcNow;db.Entry(task).Property(t=>t.UpdatedAtUtc).IsModified=true;
    }
    public static async Task GuardTransition(ApplicationDbContext db,WorkTask task,WorkTaskStatus next,CancellationToken ct)
    {
        if(next is WorkTaskStatus.InProgress or WorkTaskStatus.PendingReview or WorkTaskStatus.Completed){
            WorkTaskMetadataPolicy.Start(await db.WorkTaskDependencies.AnyAsync(d=>d.SuccessorId==task.Id && (d.Predecessor.IsArchived || d.Predecessor.Status!=WorkTaskStatus.Completed),ct));
        }
        if(task.Status==WorkTaskStatus.Completed && next!=WorkTaskStatus.Completed &&
           await db.WorkTaskDependencies.AnyAsync(d=>d.PredecessorId==task.Id && !d.Successor.IsArchived && d.Successor.Status!=WorkTaskStatus.Todo && d.Successor.Status!=WorkTaskStatus.Cancelled,ct))
            throw new RequestRuleException("Có công việc kế nhiệm đã bắt đầu; cần xử lý phụ thuộc trước khi mở lại tiền nhiệm.");
        if(next is WorkTaskStatus.PendingReview or WorkTaskStatus.Completed){
            var required=task.RequiredFieldIdsJson==null?[]:JsonSerializer.Deserialize<int[]>(task.RequiredFieldIdsJson)??[];
            var values=await db.WorkTaskFieldValues.Where(v=>v.WorkTaskId==task.Id && required.Contains(v.FieldId)).ToListAsync(ct);
            if(required.Except(values.Where(WorkTaskMetadataPolicy.HasValue).Select(v=>v.FieldId)).Any())throw new RequestRuleException("Điền các trường tùy chỉnh bắt buộc trước khi gửi nghiệm thu hoặc hoàn thành.");
        }
    }
    public static async Task GuardArchive(ApplicationDbContext db,int taskId,CancellationToken ct)
    {
        if(await db.WorkTaskDependencies.AnyAsync(d=>d.PredecessorId==taskId && !d.Successor.IsArchived && d.Successor.Status!=WorkTaskStatus.Completed && d.Successor.Status!=WorkTaskStatus.Cancelled,ct))
            throw new RequestRuleException("Còn công việc kế nhiệm đang phụ thuộc. Gỡ phụ thuộc trước khi lưu trữ.");
    }
    public static async Task GuardMove(ApplicationDbContext db,int[] ids,CancellationToken ct)
    {
        if(await db.WorkTaskDependencies.AnyAsync(d=>ids.Contains(d.PredecessorId)||ids.Contains(d.SuccessorId),ct) ||
           await db.WorkTaskLabels.AnyAsync(l=>ids.Contains(l.WorkTaskId),ct) || await db.WorkTaskFieldValues.AnyAsync(v=>ids.Contains(v.WorkTaskId),ct) ||
           await db.WorkTasks.AnyAsync(t=>ids.Contains(t.Id) && (t.CustomStatusId!=null || t.RequiredFieldIdsJson!=null && t.RequiredFieldIdsJson!="[]"),ct))
            throw new RequestRuleException("Công việc đang có metadata hoặc phụ thuộc của nguồn. Cần xử lý và chốt phương án chuyển trước; không tự bỏ dữ liệu.");
    }
}
