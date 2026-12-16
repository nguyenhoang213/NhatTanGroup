using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
namespace NhatTanHRM.Controllers;
public sealed partial class MyWorkController
{
    [HttpGet]
    public async Task<IActionResult> Collaboration(int? workspaceId,CancellationToken ct,string section="all")
    {
        if(section is not ("all" or "trash"))return BadRequest("Mục cộng tác không hợp lệ.");
        var actor=await CurrentEmployeeId(ct);if(actor==null || !await HasPersonalPermission("PersonalWorkTasks.View",actor.Value,ct))return Forbid();
        var source=await Editor(actor.Value).Source(workspaceId,ct);if(workspaceId.HasValue && (source==null || !await HasPersonalPermission("PersonalWorkTasks.SharedView",actor.Value,ct)))return Forbid();
        var prefs=await db.WorkNotificationPreferences.AsNoTracking().Where(p=>p.UserId==UserId).ToListAsync(ct);
        var model=new WorkCollaborationPage{WorkspaceId=workspaceId,Section=section,WorkspaceVersion=source==null?"":Convert.ToBase64String(source.RowVersion),
            CanSavePreferences=await HasPersonalPermission("PersonalWorkTasks.SavePreference",actor.Value,ct),
            Preferences=Enum.GetValues<WorkNoticeKind>().Select(kind=>{var p=prefs.SingleOrDefault(p=>p.Kind==kind);return new WorkPreferenceRow{Kind=kind,Mode=p?.Mode??WorkNoticeMode.InboxAndPush,LeadMinutes=p?.LeadMinutes??60,RowVersion=p==null?"":Convert.ToBase64String(p.RowVersion)};}).ToList()};
        var shared=await HasPersonalPermission("PersonalWorkTasks.SharedView",actor.Value,ct);
        if(await HasPersonalPermission("PersonalWorkTasks.Restore",actor.Value,ct))model.Tasks=await db.WorkTasks.AsNoTracking().Where(WorkWorkspaceAccess.ReadPredicate(actor.Value,true))
            .Where(t=>t.IsArchived && (t.WorkspaceId==null || shared) && (!workspaceId.HasValue || t.WorkspaceId==workspaceId) && (t.CreatedByEmployeeId==actor || t.Workspace!=null && (t.Workspace.OwnerEmployeeId==actor || t.Workspace.Members.Any(m=>m.EmployeeId==actor && m.IsActive && m.Role==WorkWorkspaceRole.Manager))))
            .OrderBy(t=>t.Id).Take(100).ToListAsync(ct);
        if(await HasPersonalPermission("PersonalWorkGroups.Edit",actor.Value,ct))model.PersonalGroups=await db.WorkPersonalGroups.AsNoTracking().Where(g=>g.EmployeeId==actor && g.IsArchived).Take(100).ToListAsync(ct);
        if(shared && await HasPersonalPermission("PersonalWorkspaces.Restore",actor.Value,ct))model.Workspaces=await WorkWorkspaceAccess.Memberships(db,actor.Value).AsNoTracking().Where(w=>w.IsArchived && w.OwnerEmployeeId==actor).Take(100).ToListAsync(ct);
        if(source!=null){
            model.CanManageDocuments=!source.IsArchived && WorkWorkspaceAccess.CanManage(source,actor.Value) && await HasPersonalPermission("PersonalWorkspaces.ManageDocuments",actor.Value,ct);
            model.CanDownload=WorkWorkspaceConfigurationPolicy.Allows(source,actor.Value,"Download") && await HasPersonalPermission("PersonalWorkTasks.Download",actor.Value,ct);
            model.Documents=await db.WorkWorkspaceDocuments.AsNoTracking().Where(d=>d.WorkspaceId==workspaceId && (!d.IsArchived || model.CanManageDocuments)).OrderByDescending(d=>d.Id).Take(100).ToListAsync(ct);
            if(!source.IsArchived && WorkWorkspaceConfigurationPolicy.Allows(source,actor.Value,"EditGroup") && await HasPersonalPermission("PersonalWorkspaces.EditGroup",actor.Value,ct))model.SharedGroups=await db.WorkGroups.AsNoTracking().Where(g=>g.WorkspaceId==workspaceId && g.IsArchived).Take(100).ToListAsync(ct);
        }
        return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveWorkPreferences(WorkPreferenceForm model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null || !await HasPersonalPermission("PersonalWorkTasks.SavePreference",actor.Value,ct))return Forbid();
        if(!ModelState.IsValid || model.Rows.Length!=6 || model.Rows.Select(p=>p.Kind).Distinct().Count()!=6 || model.Rows.Any(p=>!Enum.IsDefined(p.Kind)||!Enum.IsDefined(p.Mode)||p.LeadMinutes is <1 or >10080))return BadRequest("Tùy chọn thông báo không hợp lệ.");
        var existing=await db.WorkNotificationPreferences.Where(p=>p.UserId==UserId).ToListAsync(ct);var before=JsonSerializer.Serialize(existing.Select(p=>new{p.Kind,p.Mode,p.LeadMinutes}));
        foreach(var row in model.Rows){var saved=existing.SingleOrDefault(p=>p.Kind==row.Kind);if(row.RowVersion!=Convert.ToBase64String(saved?.RowVersion??[]))return Conflict("Tùy chọn đã thay đổi. Hãy tải lại.");}
        foreach(var row in model.Rows){var saved=existing.SingleOrDefault(p=>p.Kind==row.Kind);if(saved==null){saved=new(){UserId=UserId!,Kind=row.Kind};db.WorkNotificationPreferences.Add(saved);}saved.Mode=row.Mode;saved.LeadMinutes=row.LeadMinutes;}
        db.WorkPreferenceAudits.Add(new(){UserId=UserId!,BeforeJson=before,AfterJson=JsonSerializer.Serialize(model.Rows.Select(p=>new{p.Kind,p.Mode,p.LeadMinutes}))});
        await db.SaveChangesAsync(ct);return Ok();
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreTask(int id,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();await Editor(actor.Value).Require("PersonalWorkTasks.View",ct);await Editor(actor.Value).Require("PersonalWorkTasks.Restore",ct);
        var task=await db.WorkTasks.Where(WorkWorkspaceAccess.ReadPredicate(actor.Value,true)).Include(t=>t.Participants).SingleOrDefaultAsync(t=>t.Id==id && t.IsArchived,ct);if(task==null)return Forbid();
        if(rowVersion!=Convert.ToBase64String(task.RowVersion))return Conflict("Công việc đã thay đổi.");
        var source=await Editor(actor.Value).Source(task.WorkspaceId,ct);if(task.WorkspaceId.HasValue){await Editor(actor.Value).Require("PersonalWorkTasks.SharedView",ct);if(source==null)return Forbid();}
        WorkCollaborationPolicy.Restore(task,source,actor.Value,task.ParentTaskId.HasValue && await db.WorkTasks.AnyAsync(t=>t.Id==task.ParentTaskId && t.IsArchived,ct),task.WorkGroupId.HasValue && await db.WorkGroups.AnyAsync(g=>g.Id==task.WorkGroupId && g.IsArchived,ct));
        var ancestorIds = WorkTaskTreeQuery.Ancestors(db.WorkTasks, db.WorkTasks.Where(t => t.Id == id));
        var ancestors = await db.WorkTasks.Where(t => ancestorIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id, ct);
        var ancestor=task.ParentTaskId;var seen=new HashSet<int>{task.Id};
        for(var depth=1;ancestor.HasValue;depth++){
            if(depth>=8 || !seen.Add(ancestor.Value))return BadRequest("Cấu trúc công việc có vòng lặp hoặc vượt 8 cấp.");
            if (!ancestors.TryGetValue(ancestor.Value, out var parent)) return BadRequest("Công việc cha không còn hợp lệ.");
            WorkTaskWorkflowPolicy.StructureChange(parent);
            if(parent.IsArchived || parent.WorkspaceId!=task.WorkspaceId)return BadRequest("Khôi phục nguồn và công việc cha hợp lệ trước.");ancestor=parent.ParentTaskId;
        }
        if(task.WorkGroupId.HasValue && !await db.WorkGroups.AnyAsync(g=>g.Id==task.WorkGroupId && g.WorkspaceId==task.WorkspaceId,ct))return BadRequest("Nhóm nguồn không còn phù hợp. Cần rà soát dữ liệu trước khi khôi phục.");
        await Editor(actor.Value).NoOpenRequests(task.Id,ct);
        var openReviews=await db.WorkTaskReviews.CountAsync(r=>r.WorkTaskId==id && r.ReviewedAtUtc==null,ct);
        if(task.Status==WorkTaskStatus.PendingReview?openReviews!=1:openReviews!=0)return BadRequest("Dữ liệu nghiệm thu cần được rà soát; chưa khôi phục hoặc sửa tự động.");
        if(await db.WorkTaskReviews.AnyAsync(r=>r.WorkTaskId==id && (r.Rating!=null && (r.Rating<1 || r.Rating>5) || r.ReviewedByEmployeeId!=null && r.ReviewedByEmployeeId==r.SubmittedByEmployeeId),ct))return BadRequest("Dữ liệu đánh giá hoặc tự nghiệm thu không hợp lệ. Cần rà soát riêng.");
        if(task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled)){
            var roster=new WorkTask{CreatedByEmployeeId=actor.Value,AssignedToEmployeeId=task.AssignedToEmployeeId,ReviewerEmployeeId=task.ReviewerEmployeeId,Participants=task.Participants};
            await Editor(actor.Value).ValidatePeople(roster,source,null,ct,true,false);await Editor(actor.Value).ValidateReviewer(task,ct);
        }
        if(task.Status is WorkTaskStatus.Completed or WorkTaskStatus.PendingReview)WorkTaskWorkflowPolicy.ReadyToFinish(task,
            await db.WorkTaskChecklists.AnyAsync(c=>c.WorkTaskId==id && !c.IsArchived && !c.IsCompleted,ct),
            await db.WorkTasks.AnyAsync(c=>c.ParentTaskId==id && !c.IsArchived && c.Status!=WorkTaskStatus.Completed && c.Status!=WorkTaskStatus.Cancelled,ct),false);
        await Editor(actor.Value).ValidateAggregation(task,ct);
        task.IsArchived=false;task.UpdatedAtUtc=DateTime.UtcNow;Editor(actor.Value).History(task,"TaskRestored",new{IsArchived=true},new{IsArchived=false});await db.SaveChangesAsync(ct);return Ok();
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RestoreTaskDetail(int taskId,long itemId,string kind,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();var code=kind=="checklist"?"Checklist":kind=="file"?"Attach":null;if(code==null)return BadRequest();
        var task=await Editor(actor.Value).Load(taskId,"PersonalWorkTasks."+code,code,rowVersion,ct);
        if(!await CanWorkOnTask(taskId,actor.Value,ct))return Forbid();await Editor(actor.Value).NoOpenRequests(taskId,ct);
        if(kind=="checklist"){
            WorkTaskWorkflowPolicy.StructureChange(task);var item=await db.WorkTaskChecklists.SingleOrDefaultAsync(c=>c.Id==itemId && c.WorkTaskId==taskId && c.IsArchived,ct);if(item==null)return NotFound();item.IsArchived=false;
        }else{
            var item=await db.WorkTaskAttachments.SingleOrDefaultAsync(a=>a.Id==itemId && a.WorkTaskId==taskId && a.IsArchived,ct);if(item==null)return NotFound();if(item.UploadedByEmployeeId!=actor && task.CreatedByEmployeeId!=actor)return Forbid();
            if(!System.IO.File.Exists(WorkCollaborationPolicy.FilePath(Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkTasks"),item.StoredName)))return BadRequest("Không tìm thấy tệp gốc. Chưa khôi phục metadata.");item.IsArchived=false;
        }
        task.UpdatedAtUtc=DateTime.UtcNow;Editor(actor.Value).History(task,"DetailRestored",new{Kind=kind,Id=itemId,IsArchived=true},new{IsArchived=false});await db.SaveChangesAsync(ct);return TaskMutationResult(taskId);
    }
    private async Task<WorkWorkspace> DocumentSource(int workspaceId,int actor,bool write,CancellationToken ct)
    {
        await Editor(actor).Require("PersonalWorkTasks.View",ct);await Editor(actor).Require("PersonalWorkTasks.SharedView",ct);
        var source=await Editor(actor).Source(workspaceId,ct)??throw new UnauthorizedAccessException();
        if(write){await Editor(actor).Require("PersonalWorkspaces.ManageDocuments",ct);if(source.IsArchived || !WorkWorkspaceAccess.CanManage(source,actor))throw new UnauthorizedAccessException();}
        return source;
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadWorkspaceDocument(int workspaceId,string workspaceVersion,IFormFile? file,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();var source=await DocumentSource(workspaceId,actor.Value,true,ct);
        if(workspaceVersion!=Convert.ToBase64String(source.RowVersion))return Conflict("Không gian đã thay đổi.");if(file==null)return BadRequest("Chọn tệp cần tải.");
        var original=Path.GetFileName(file.FileName);WorkCollaborationPolicy.File(original,file.Length);var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(original).ToLowerInvariant();
        var root=Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkspaceDocuments");Directory.CreateDirectory(root);var path=WorkCollaborationPolicy.FilePath(root,stored);
        var created=false;
        HttpContext.Items["WorkTaskUploadRollback"]=(Action)(()=>{try{if(created && System.IO.File.Exists(path))System.IO.File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}});
        await using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){created=true;await file.CopyToAsync(output,ct);}
        db.WorkWorkspaceDocuments.Add(new(){WorkspaceId=workspaceId,UploadedByEmployeeId=actor.Value,OriginalName=original,StoredName=stored,Size=file.Length});
        source.UpdatedAtUtc=DateTime.UtcNow;db.Entry(source).Property(w=>w.UpdatedAtUtc).IsModified=true;
        db.WorkWorkspaceHistories.Add(new(){WorkspaceId=workspaceId,ActorUserId=UserId!,ActorEmployeeId=actor.Value,Action="WorkspaceDocumentUploaded",AfterJson=JsonSerializer.Serialize(new{OriginalName=original,Size=file.Length})});
        await db.SaveChangesAsync(ct);return Ok();
    }
    [HttpGet]
    public async Task<IActionResult> DownloadWorkspaceDocument(int id,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();var document=await db.WorkWorkspaceDocuments.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==id && !d.IsArchived,ct);if(document==null)return NotFound();
        var source=await DocumentSource(document.WorkspaceId,actor.Value,false,ct);await Editor(actor.Value).Require("PersonalWorkTasks.Download",ct);if(!WorkWorkspaceConfigurationPolicy.Allows(source,actor.Value,"Download"))return Forbid();
        var path=WorkCollaborationPolicy.FilePath(Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkspaceDocuments"),document.StoredName);if(!System.IO.File.Exists(path))return NotFound();
        return PhysicalFile(path,WorkCollaborationPolicy.Mime(document.StoredName),document.OriginalName);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SetWorkspaceDocumentState(int id,bool archive,string rowVersion,string workspaceVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();var document=await db.WorkWorkspaceDocuments.SingleOrDefaultAsync(d=>d.Id==id,ct);if(document==null)return NotFound();
        var source=await DocumentSource(document.WorkspaceId,actor.Value,true,ct);if(rowVersion!=Convert.ToBase64String(document.RowVersion)||workspaceVersion!=Convert.ToBase64String(source.RowVersion))return Conflict("Tài liệu hoặc không gian đã thay đổi.");
        if(document.IsArchived==archive)return BadRequest("Trạng thái tài liệu không thay đổi.");
        if(!archive && !System.IO.File.Exists(WorkCollaborationPolicy.FilePath(Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkspaceDocuments"),document.StoredName)))return BadRequest("Không tìm thấy tệp gốc.");
        var before=new{document.Id,document.IsArchived};document.IsArchived=archive;source.UpdatedAtUtc=DateTime.UtcNow;db.Entry(source).Property(w=>w.UpdatedAtUtc).IsModified=true;
        db.WorkWorkspaceHistories.Add(new(){WorkspaceId=source.Id,ActorUserId=UserId!,ActorEmployeeId=actor.Value,Action="WorkspaceDocumentState",BeforeJson=JsonSerializer.Serialize(before),AfterJson=JsonSerializer.Serialize(new{document.Id,document.IsArchived})});
        await db.SaveChangesAsync(ct);return Ok();
    }
}
