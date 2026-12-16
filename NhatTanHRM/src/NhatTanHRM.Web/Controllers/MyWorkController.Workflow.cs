using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    private WorkTaskWorkflowService Workflow(int actor)=>new(db,Editor(actor),actor);
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptTask(WorkTaskAcceptanceModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        await Workflow(actor.Value).Accept(model,ct);return TaskMutationResult(model.TaskId);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendAcceptance(int taskId,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        await Workflow(actor.Value).Resend(taskId,rowVersion,ct);return TaskMutationResult(taskId);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestOperation(WorkTaskOperationalModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Thông tin yêu cầu không hợp lệ.");
        await Workflow(actor.Value).Request(model,ct);return TaskMutationResult(model.TaskId);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> DecideOperation(WorkTaskDecisionModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        await Workflow(actor.Value).Decide(model,false,ct);return TaskMutationResult(model.TaskId);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> WithdrawOperation(WorkTaskDecisionModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        await Workflow(actor.Value).Decide(model,true,ct);return TaskMutationResult(model.TaskId);
    }
    [HttpGet]
    public async Task<IActionResult> WorkflowPeople(int taskId,string? q,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        try{
            var task=await Editor(actor.Value).Load(taskId,"PersonalWorkTasks.RequestTransfer","Workflow",null,ct,write:false);
            if(task.AssignedToEmployeeId!=actor && !WorkTaskEditingPolicy.CanOrganize(task,actor.Value,await GetWorkspace(actor.Value,task.WorkspaceId,ct)))return Forbid();
            var source=await GetWorkspace(actor.Value,task.WorkspaceId,ct);
            if(source==null)return Json(await SearchAssignableEmployees(actor.Value,q,ct));
            var ids=source.Members.Where(m=>m.IsActive).Select(m=>m.EmployeeId).Append(source.OwnerEmployeeId).ToArray();var term=q?.Trim()??"";
            return Json(await db.Employees.AsNoTracking().Where(e=>ids.Contains(e.EmployeeID) && e.isActive && db.Users.Any(u=>u.EmployeeID==e.EmployeeID && u.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)) &&
                (e.EmployeeCode.Contains(term) || (e.LastName+" "+e.FirstName).Contains(term))).OrderBy(e=>e.EmployeeCode).Take(30).Select(e=>new{id=e.EmployeeID,name=e.LastName+" "+e.FirstName,code=e.EmployeeCode}).ToListAsync(ct));
        }catch(UnauthorizedAccessException){return Forbid();}
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ReassignReviewer(int taskId,int reviewerEmployeeId,string reason,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        await Editor(actor.Value).ReassignReviewer(taskId,reviewerEmployeeId,reason,rowVersion,ct);return TaskMutationResult(taskId);
    }
    private async Task WorkflowDetails(WorkTask task,int actor,CancellationToken ct)
    {
        var source=await GetWorkspace(actor,task.WorkspaceId,ct);
        if(task.WorkspaceId.HasValue && source==null)throw new UnauthorizedAccessException();
        var active=source==null || !source.IsArchived;
        var rules=WorkTaskWorkflowPolicy.Rules(task);
        ViewBag.WorkflowRules=rules;ViewBag.OperationalRequests=await db.WorkTaskOperationalRequests.AsNoTracking().Where(r=>r.WorkTaskId==task.Id).OrderByDescending(r=>r.Id).Take(50).ToListAsync(ct);
        ViewBag.CanAcceptTask=active && task.Status==WorkTaskStatus.Todo && task.AssignedToEmployeeId==actor && task.AcceptanceState==WorkAcceptanceState.Pending && await HasPersonalPermission("PersonalWorkTasks.Accept",actor,ct);
        ViewBag.CanResendAcceptance=active && task.Status==WorkTaskStatus.Todo && task.AcceptanceState==WorkAcceptanceState.Declined && WorkTaskEditingPolicy.CanOrganize(task,actor,source) && await HasPersonalPermission("PersonalWorkTasks.Edit",actor,ct) && WorkTaskEditingPolicy.CanEdit(task,actor,source);
        var organizer=WorkTaskEditingPolicy.CanOrganize(task,actor,source);
        var capabilities=new HashSet<string>();
        foreach(var kind in Enum.GetValues<WorkOperationalKind>()){
            if(active && !(kind is WorkOperationalKind.Extension or WorkOperationalKind.Cancel && task.CreatedByEmployeeId==actor) && await HasPersonalPermission(WorkTaskWorkflowService.RequestCode(kind),actor,ct) &&
               (kind==WorkOperationalKind.Reopen?task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled && rules.Reopen && (task.CreatedByEmployeeId==actor || task.AssignedToEmployeeId==actor || organizer):(task.AssignedToEmployeeId==actor || kind==WorkOperationalKind.Transfer && organizer) && task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview)))capabilities.Add("Request"+kind);
            if(active && await HasPersonalPermission(WorkTaskWorkflowService.DecideCode(kind),actor,ct))capabilities.Add("Decide"+kind);
        }
        var history=(IEnumerable<WorkTaskOperationalRequest>)ViewBag.OperationalRequests;
        var personIds=history.SelectMany(r=>new[]{r.RequestedByEmployeeId,r.DecidedByEmployeeId??0,r.OriginalAssigneeEmployeeId,r.ProposedAssigneeEmployeeId??0}).Append(task.ReviewerEmployeeId??0).Distinct().ToArray();
        ViewBag.WorkflowPeopleNames=await db.Employees.AsNoTracking().Where(p=>personIds.Contains(p.EmployeeID)).ToDictionaryAsync(p=>p.EmployeeID,p=>p.LastName+" "+p.FirstName,ct);
        ViewBag.ReviewerName = task.ReviewerEmployeeId is int reviewerId ? ((IReadOnlyDictionary<int,string>)ViewBag.WorkflowPeopleNames).GetValueOrDefault(reviewerId,"Theo chỉ định") : null;
        foreach(var kind in Enum.GetValues<WorkOperationalKind>())if(active && await HasPersonalPermission(WorkTaskWorkflowService.RequestCode(kind),actor,ct))capabilities.Add("Withdraw"+kind);
        ViewBag.CanWorkflowCancel=active && task.CreatedByEmployeeId==actor && task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview) && await HasPersonalPermission("PersonalWorkTasks.Progress",actor,ct);
        ViewBag.CanReassignReviewer=active && task.RequiresReview && task.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled) && organizer && await HasPersonalPermission("PersonalWorkTasks.Edit",actor,ct) && await HasPersonalPermission("PersonalWorkTasks.Review",actor,ct) && WorkTaskEditingPolicy.CanEdit(task,actor,source);
        ViewBag.WorkflowCapabilities=capabilities;ViewBag.WorkflowSource=source;
        if(rules.Acceptance && task.AcceptanceState!=WorkAcceptanceState.Accepted)foreach(var key in new[]{"CanProgress","CanAct","CanReview"})ViewData[key]=false;
        if(task.Status is WorkTaskStatus.PendingReview or WorkTaskStatus.Completed or WorkTaskStatus.Cancelled){ViewBag.CanChecklist=false;ViewBag.CanCreateChild=false;}
        if(task.ReviewerEmployeeId==task.AssignedToEmployeeId)ViewBag.CanReview=false;
    }
}
