using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    private WorkTaskEditor Editor(int actor)=>new(db,permissions,actor,(code,ct)=>HasPersonalPermission(code,actor,ct));
    private IActionResult TaskMutationResult(int id)=>Request.Headers["X-Work-Ajax"]=="1"?Json(new{id}):RedirectToAction(nameof(Details),new{id});
    private async Task PopulateTaskForm(WorkTaskCreateModel model,int actor,CancellationToken ct)
    {
        var available=await SearchAssignableEmployees(actor,null,ct,model.WorkspaceId);ViewBag.Employees=available;
        ViewBag.Groups=await db.WorkPersonalGroups.AsNoTracking().Where(g=>g.EmployeeId==actor && !g.IsArchived).OrderBy(g=>g.SortOrder).Select(g=>new WorkPersonalGroupItem(g.Id,g.Name,g.Color,0,g.IsCollapsed,g.SortOrder,g.RowVersion)).ToListAsync(ct);
        ViewBag.SharedGroups=await db.WorkGroups.AsNoTracking().Where(g=>g.WorkspaceId==model.WorkspaceId && model.WorkspaceId!=null && (!g.IsArchived || g.Id==model.WorkGroupId)).OrderBy(g=>g.SortOrder).Select(g=>new WorkGroupItem(g.Id,g.IsArchived?g.Name+" (đã lưu trữ)":g.Name,g.Color)).ToListAsync(ct);
        ViewBag.TaskWorkspaces=await CreatableTaskSpaces(actor,ct);
        var ids=model.Collaborators.Concat(model.Followers).Append(model.AssignedToEmployeeId).Concat(model.ReviewerEmployeeId is int r?[r]:[]).Distinct().ToArray();
        if(model is not WorkTaskEditModel)ids=ids.Where(id=>id==actor || available.Any(e=>e.Id==id)).ToArray();
        // These selections came from an authorized task (or a validated create form); no general directory lookup.
        ViewBag.SelectedTaskPeople=await db.Employees.AsNoTracking().Where(e=>ids.Contains(e.EmployeeID))
            .Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,e.Branch==null?null:e.Branch.BranchName,e.Department==null?null:e.Department.DepartmentName)).ToListAsync(ct);
    }
    private async Task<List<WorkWorkspaceTab>> CreatableTaskSpaces(int actor,CancellationToken ct)
    {
        if(!await HasPersonalPermission("PersonalWorkTasks.Create",actor,ct) || !await HasPersonalPermission("PersonalWorkTasks.SharedCreate",actor,ct) || !await HasPersonalPermission("PersonalWorkTasks.SharedView",actor,ct))return [];
        return await WorkWorkspaceAccess.Memberships(db,actor).AsNoTracking().Where(w=>!w.IsArchived && (w.OwnerEmployeeId==actor || w.Members.Any(m=>m.EmployeeId==actor && m.IsActive && m.Role==WorkWorkspaceRole.Manager) || w.Settings.MembersCanCreateTasks))
            .Select(w=>new WorkWorkspaceTab(w.Id,w.Name,w.Color,w.Icon,0,false,0,w.IsArchived,Convert.ToBase64String(w.RowVersion))).ToListAsync(ct);
    }
    [HttpGet]
    public async Task<IActionResult> Edit(int id,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        try{
            var task=await Editor(actor.Value).Load(id,"PersonalWorkTasks.Edit","Edit",null,ct,write:false);
            var source=await GetWorkspace(actor.Value,task.WorkspaceId,ct);
            var model=new WorkTaskEditModel{Id=id,RowVersion=Convert.ToBase64String(task.RowVersion),Title=task.Title,Description=task.Description,
                ParentTaskId=task.ParentTaskId,WorkspaceId=task.WorkspaceId,Space=task.WorkspaceId.HasValue?"shared":"personal",WorkGroupId=task.WorkGroupId,
                AssignedToEmployeeId=task.AssignedToEmployeeId,StartAt=task.StartAt,DueAt=task.DueAt,Priority=task.Priority,RequiresReview=task.RequiresReview,
                ReviewerEmployeeId=task.ReviewerEmployeeId,Privacy=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(task),ProgressMethod=task.ProgressMethod,Weight=task.Weight,
                WorkspaceVersion=source==null?"":Convert.ToBase64String(source.RowVersion),
                Collaborators=task.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Collaborator).Select(p=>p.EmployeeId).ToArray(),
                Followers=task.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Follower).Select(p=>p.EmployeeId).ToArray()};
            await PopulateTaskForm(model,actor.Value,ct);
            await StructuredReportDetails(task,actor.Value,ct);
            ViewBag.CanChangeDeadline=actor.Value==task.CreatedByEmployeeId;
            return Request.Headers["X-Work-Panel"]=="1"?PartialView("Edit",model):View(model);
        }catch(UnauthorizedAccessException){return Forbid();}
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDeadline(WorkTaskDeadlineModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        if(!ModelState.IsValid)return BadRequest(new{errors=ModelState.Where(x=>x.Value?.Errors.Count>0).ToDictionary(x=>x.Key,x=>x.Value!.Errors.Select(e=>e.ErrorMessage))});
        await Editor(actor.Value).SetDeadline(model,ct);
        return TaskMutationResult(model.Id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(WorkTaskEditModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        if(!ModelState.IsValid)return BadRequest(new{errors=ModelState.Where(x=>x.Value?.Errors.Count>0).ToDictionary(x=>x.Key,x=>x.Value!.Errors.Select(e=>e.ErrorMessage))});
        await Editor(actor.Value).Edit(model,ct);return TaskMutationResult(model.Id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveSpace(int id,int? destinationId,int? groupId,string rowVersion,string sourceVersion,string destinationVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        if(destinationId==0)destinationId=null;
        await Editor(actor.Value).MoveSpace(id,destinationId,groupId,rowVersion,sourceVersion,destinationVersion,ct);return TaskMutationResult(id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Bulk(WorkTaskBulkModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Thông tin hàng loạt không hợp lệ.");
        await Editor(actor.Value).Bulk(model,ct);return Json(new{count=model.Items.Length});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> EditChecklist(WorkTaskContentModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid || string.IsNullOrWhiteSpace(model.Content) || model.Content.Length>500)return BadRequest("Nội dung checklist không hợp lệ.");
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.Checklist","Checklist",model.RowVersion,ct);
        if(!await CanWorkOnTask(task.Id,actor.Value,ct))return Forbid();
        WorkTaskWorkflowPolicy.StructureChange(task);
        var item=await db.WorkTaskChecklists.SingleOrDefaultAsync(c=>c.Id==model.Id && c.WorkTaskId==task.Id && !c.IsArchived,ct);if(item==null)return NotFound();
        var before=new{item.Content,item.SortOrder};item.Content=model.Content.Trim();item.SortOrder=model.SortOrder;
        Editor(actor.Value).History(task,"ChecklistEdited",before,new{item.Content,item.SortOrder});await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ArchiveChecklist(WorkTaskContentModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.Checklist","Checklist",model.RowVersion,ct);
        if(!await CanWorkOnTask(task.Id,actor.Value,ct))return Forbid();
        WorkTaskWorkflowPolicy.StructureChange(task);
        var item=await db.WorkTaskChecklists.SingleOrDefaultAsync(c=>c.Id==model.Id && c.WorkTaskId==task.Id && !c.IsArchived,ct);if(item==null)return NotFound();
        if(WorkTaskWorkflowPolicy.Rules(task).Checklist && !item.IsCompleted)return BadRequest("Hoàn thành đầu mục bắt buộc trước khi lưu trữ.");
        item.IsArchived=true;Editor(actor.Value).History(task,"ChecklistArchived",new{item.Id,item.Content},new{item.IsArchived});await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> EditComment(WorkTaskContentModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid || string.IsNullOrWhiteSpace(model.Content))return BadRequest("Nội dung bình luận không hợp lệ.");
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.Comment","Comment",model.RowVersion,ct);
        var item=await db.WorkTaskComments.SingleOrDefaultAsync(c=>c.Id==model.Id && c.WorkTaskId==task.Id && c.EmployeeId==actor && !c.IsHidden,ct);if(item==null)return Forbid();
        var before=new{item.Content};item.Content=model.Content.Trim();item.IsEdited=true;item.EditedAtUtc=DateTime.UtcNow;
        Editor(actor.Value).History(task,"CommentEdited",before,new{item.Content});await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> HideComment(WorkTaskContentModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.Comment","Comment",model.RowVersion,ct);
        var item=await db.WorkTaskComments.SingleOrDefaultAsync(c=>c.Id==model.Id && c.WorkTaskId==task.Id && !c.IsHidden,ct);
        if(item==null || item.EmployeeId!=actor && task.CreatedByEmployeeId!=actor)return Forbid();
        item.IsHidden=true;Editor(actor.Value).History(task,"CommentHidden",new{item.Id},new{item.IsHidden});await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ArchiveAttachment(WorkTaskContentModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.Attach","Attach",model.RowVersion,ct);
        if(!await CanWorkOnTask(task.Id,actor.Value,ct))return Forbid();
        var file=await db.WorkTaskAttachments.SingleOrDefaultAsync(a=>a.Id==model.Id && a.WorkTaskId==task.Id && !a.IsArchived,ct);
        if(file==null || file.UploadedByEmployeeId!=actor && task.CreatedByEmployeeId!=actor)return Forbid();
        file.IsArchived=true;Editor(actor.Value).History(task,"AttachmentArchived",new{file.Id,file.OriginalName},new{file.IsArchived});
        await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
    [HttpGet]
    public async Task<IActionResult> MentionPeople(int taskId,string? q,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        try{
            var task=await Editor(actor.Value).Load(taskId,"PersonalWorkTasks.Comment","Comment",null,ct,write:false);
            var source=await Editor(actor.Value).Source(task.WorkspaceId,ct);task.Workspace=source;
            var candidates=source!=null?source.Members.Where(m=>m.IsActive).Select(m=>m.EmployeeId).Append(source.OwnerEmployeeId).ToArray():WorkTaskEditingPolicy.Related(task);
            var permitted=candidates.Where(id=>WorkWorkspaceAccess.ReadPredicate(id).Compile()(task)).ToArray();
            var term=q?.Trim()??"";
            return Json(await db.Employees.AsNoTracking().Where(e=>permitted.Contains(e.EmployeeID) && e.isActive && db.Users.Any(u=>u.EmployeeID==e.EmployeeID && u.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)) &&
                (e.EmployeeCode.Contains(term) || (e.LastName+" "+e.FirstName).Contains(term))).OrderBy(e=>e.EmployeeCode).Take(30)
                .Select(e=>new{id=e.EmployeeID,name=e.LastName+" "+e.FirstName,code=e.EmployeeCode}).ToListAsync(ct));
        }catch(UnauthorizedAccessException){return Forbid();}
    }
}
