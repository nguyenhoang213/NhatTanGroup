using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    private async Task MetadataDetails(WorkTask task,int actor,CancellationToken ct)
    {
        ViewBag.MetadataCatalog=task.WorkspaceId is int ws?await WorkTaskMetadataService.Catalog(db,ws,ct):new WorkMetadataCatalog();
        ViewBag.MetadataValues=await db.WorkTaskFieldValues.AsNoTracking().Where(v=>v.WorkTaskId==task.Id).ToListAsync(ct);
        ViewBag.TaskLabelIds=await db.WorkTaskLabels.Where(l=>l.WorkTaskId==task.Id).Select(l=>l.LabelId).ToListAsync(ct);
        var shared=_managedScope!=null || await HasPersonalPermission("PersonalWorkTasks.SharedView",actor,ct);
        var readable=DetailReadable(actor).Where(t=>t.WorkspaceId==null || shared);
        var predecessorIds=db.WorkTaskDependencies.Where(d=>d.SuccessorId==task.Id).Select(d=>d.PredecessorId);
        var successorIds=db.WorkTaskDependencies.Where(d=>d.PredecessorId==task.Id).Select(d=>d.SuccessorId);
        ViewBag.Dependencies=await readable.AsNoTracking().Where(t=>predecessorIds.Contains(t.Id)||successorIds.Contains(t.Id))
            .Select(t=>new WorkDependencyItem(t.Id,t.Title,t.Status,Convert.ToBase64String(t.RowVersion),predecessorIds.Contains(t.Id))).ToListAsync(ct);
        ViewBag.HiddenDependencies=await db.WorkTaskDependencies.CountAsync(d=>(d.SuccessorId==task.Id && !readable.Any(t=>t.Id==d.PredecessorId)) || (d.PredecessorId==task.Id && !readable.Any(t=>t.Id==d.SuccessorId)),ct)>0;
        ViewBag.MetadataPeople=task.WorkspaceId is int source?await db.Employees.AsNoTracking()
            .Where(e=>e.isActive && db.Users.Any(u=>u.EmployeeID==e.EmployeeID && u.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)) &&
                db.WorkWorkspaces.Any(w=>w.Id==source && (w.OwnerEmployeeId==e.EmployeeID || w.Members.Any(m=>m.EmployeeId==e.EmployeeID && m.IsActive))))
            .OrderBy(e=>e.EmployeeCode).Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,null,null)).ToListAsync(ct):new List<WorkEmployeeLookup>();
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTaskMetadata(WorkTaskMetadataModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Giá trị tùy chỉnh không hợp lệ.");
        var task=await Editor(actor.Value).Load(model.TaskId,"PersonalWorkTasks.Edit","Edit",model.RowVersion,ct);
        var before=new{Labels=await db.WorkTaskLabels.Where(l=>l.WorkTaskId==task.Id).Select(l=>l.LabelId).ToArrayAsync(ct),
            Values=await db.WorkTaskFieldValues.AsNoTracking().Where(v=>v.WorkTaskId==task.Id).Select(v=>new{v.FieldId,v.FieldVersion,v.TextValue,v.NumberValue,v.DateValue,v.BooleanValue,v.EmployeeId,v.OptionIdsJson}).ToArrayAsync(ct)};
        await WorkTaskMetadataService.Save(db,task,model,ct);
        Editor(actor.Value).History(task,"MetadataChanged",before,new{Labels=model.LabelIds,Values=model.Values});
        await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
    [HttpGet]
    public async Task<IActionResult> DependencyTasks(int taskId,string? q,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        var task=await Editor(actor.Value).Load(taskId,"PersonalWorkTasks.Edit","Edit",null,ct,false);
        var shared=await HasPersonalPermission("PersonalWorkTasks.SharedView",actor.Value,ct);var term=q?.Trim()??"";
        return Json(await WorkWorkspaceAccess.Readable(db,actor.Value).AsNoTracking().Where(t=>(t.WorkspaceId==null || shared) && t.WorkspaceId==task.WorkspaceId && t.Id!=taskId &&
            (t.Code.Contains(term)||t.Title.Contains(term))).OrderBy(t=>t.Title).Take(30).Select(t=>new{id=t.Id,name=t.Title,code=t.Code}).ToListAsync(ct));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDependency(int taskId,int predecessorId,bool remove,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        var editor=Editor(actor.Value);var task=await editor.Load(taskId,"PersonalWorkTasks.Edit","Edit",rowVersion,ct);
        WorkTaskWorkflowPolicy.StructureChange(task);await editor.NoOpenRequests(task.Id,ct);
        var predecessor=await WorkWorkspaceAccess.Readable(db,actor.Value).SingleOrDefaultAsync(t=>t.Id==predecessorId && t.WorkspaceId==task.WorkspaceId,ct);
        if(predecessor==null)return Forbid();
        if(predecessor.WorkspaceId!=null && !await HasPersonalPermission("PersonalWorkTasks.SharedView",actor.Value,ct))return Forbid();
        var edge=await db.WorkTaskDependencies.SingleOrDefaultAsync(d=>d.PredecessorId==predecessorId && d.SuccessorId==taskId,ct);
        if(remove){if(edge==null)return NotFound();db.WorkTaskDependencies.Remove(edge);}
        else{
            if(task.Status!=WorkTaskStatus.Todo || task.Progress!=0)return BadRequest("Chỉ thêm tiền nhiệm trước khi công việc bắt đầu.");
            if(edge!=null)return BadRequest("Quan hệ phụ thuộc đã tồn tại.");
            var edges=await db.WorkTaskDependencies.Where(d=>d.Successor.WorkspaceId==task.WorkspaceId).Select(d=>new{d.PredecessorId,d.SuccessorId}).ToListAsync(ct);
            if(edges.Count>=10000)return BadRequest("Không gian đạt giới hạn 10.000 quan hệ phụ thuộc.");
            // Completing a parent may require its children. Include those implicit edges so a parent
            // cannot become a predecessor of a child, including cycles passing through another tree.
            var treeEdges=await db.WorkTasks.Where(t=>t.WorkspaceId==task.WorkspaceId && t.ParentTaskId.HasValue && !t.IsArchived)
                .Select(t=>new{From=t.Id,To=t.ParentTaskId!.Value}).ToListAsync(ct);
            WorkTaskMetadataPolicy.Dependency(predecessorId,taskId,edges.Select(e=>(e.PredecessorId,e.SuccessorId)).Concat(treeEdges.Select(e=>(e.From,e.To))));
            db.WorkTaskDependencies.Add(new(){PredecessorId=predecessorId,SuccessorId=taskId});
        }
        task.UpdatedAtUtc=DateTime.UtcNow;db.Entry(task).Property(t=>t.UpdatedAtUtc).IsModified=true;
        // A successor's history is also readable by people who cannot read its private predecessor.
        editor.History(task,"DependencyChanged",new{Exists=remove},new{Exists=!remove});
        await db.SaveChangesAsync(ct);return TaskMutationResult(task.Id);
    }
}
