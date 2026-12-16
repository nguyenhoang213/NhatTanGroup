using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class MyWorkController
{
    private WorkTaskRepeatingService Repeater(int actor)=>new(db,permissions,UserId??throw new UnauthorizedAccessException(),actor);
    private IActionResult RepeatRedirect(string action,object route)=>Request.Headers["X-Work-Ajax"]=="1"?Json(new{url=Url.Action(action,route)}):RedirectToAction(action,route);
    private async Task PopulateRepeatForm(WorkTaskSpawnModel form,WorkTaskBlueprint blueprint,int actor,CancellationToken ct)
    {
        ViewBag.Blueprint=blueprint;var spaces=await CreatableTaskSpaces(actor,ct);
        if(form.DestinationWorkspaceId is int saved && !spaces.Any(w=>w.Id==saved)){
            var source=await Repeater(actor).Blueprints.Source(saved,ct);
            if(source!=null)spaces.Add(new(source.Id,source.Name+" (chưa thể tạo việc)",source.Color,source.Icon,0,false,0,source.IsArchived,Convert.ToBase64String(source.RowVersion)));
        }
        ViewBag.RepeatWorkspaces=spaces;var sources=spaces.Select(w=>w.Id).ToArray();
        ViewBag.RepeatGroups=await db.WorkGroups.AsNoTracking().Where(g=>g.WorkspaceId.HasValue && sources.Contains(g.WorkspaceId.Value) && (!g.IsArchived || g.Id==form.WorkGroupId)).OrderBy(g=>g.SortOrder).Select(g=>new WorkRepeatGroup(g.Id,g.WorkspaceId!.Value,g.IsArchived?g.Name+" (đã lưu trữ)":g.Name)).ToListAsync(ct);
        var selected=new[]{form.AssigneeEmployeeId,form.ReviewerEmployeeId}.Where(id=>id.HasValue).Select(id=>id!.Value).ToArray();
        ViewBag.RepeatPeople=await db.Employees.AsNoTracking().Where(e=>selected.Contains(e.EmployeeID)).Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,null,null)).ToListAsync(ct);
        ViewBag.TimeZones=TimeZoneInfo.GetSystemTimeZones();
        var sourcePeople=blueprint.Nodes.SelectMany(n=>n.Collaborators.Concat(n.Followers).Append(n.AssigneeId).Concat(n.ReviewerId.HasValue?[n.ReviewerId.Value]:[])).Distinct().ToArray();
        ViewBag.BlueprintPeople=await db.Employees.AsNoTracking().Where(e=>sourcePeople.Contains(e.EmployeeID)).Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,null,null)).ToListAsync(ct);
    }
    [HttpGet]
    public async Task<IActionResult> Repeating(int? workspaceId,CancellationToken ct,string section="all",string? keyword=null,bool pickSource=false,int? templateId=null,string panel="manager",int? scheduleId=null,string state="all")
    {
        if(section is not ("all" or "templates" or "schedules"))return BadRequest("Mục công cụ không hợp lệ.");
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();var service=Repeater(actor.Value);await service.Blueprints.Require("PersonalWorkTasks.View",ct);
        if(workspaceId.HasValue)await service.Blueprints.Source(workspaceId,ct);
        if(Request.Headers["X-Work-Tools"]=="1" && section=="templates")return await TemplateManager(workspaceId,actor.Value,keyword,pickSource,templateId,ct);
        if(section=="schedules" && Request.Headers["X-Work-Tools"]=="1")return await RecurringPanel(actor.Value,workspaceId,keyword,state,panel,scheduleId,ct);
        if(section=="schedules")return RedirectToAction(nameof(Index),new{workspaceId,space=workspaceId.HasValue?"shared":"personal",tools="recurring"});
        var shared=await HasPersonalPermission("PersonalWorkTasks.SharedView",actor.Value,ct);var readable=WorkWorkspaceAccess.Readable(db,actor.Value).Where(t=>t.WorkspaceId==null || shared).Select(t=>t.Id);
        var candidates=section=="schedules"?[]:await db.WorkTaskTemplates.AsNoTracking().Where(t=>readable.Contains(t.SourceTaskId) && (!workspaceId.HasValue || t.WorkspaceId==workspaceId)).OrderByDescending(t=>t.Id).Take(100).ToListAsync(ct);
        var model=new WorkTaskRepeatingPage{WorkspaceId=workspaceId,Section=section};
        foreach(var template in candidates){
            try{
                var recent=await db.WorkTaskTemplateVersions.AsNoTracking().Where(v=>v.TemplateId==template.Id).OrderByDescending(v=>v.Version).Take(20).Select(v=>new WorkTemplateVersionItem(v.Id,v.Version,v.CreatedAtUtc)).ToListAsync(ct);
                var current=recent.Single(v=>v.Version==template.CurrentVersion);await service.Blueprints.Version(current.Id,ct,true);
                // Every historical version has its own audience ceiling; don't expose a version link just because the latest is public.
                var versions=new List<WorkTemplateVersionItem>();foreach(var version in recent){
                    try{await service.Blueprints.Version(version.Id,ct,true);versions.Add(version);}catch(UnauthorizedAccessException){}catch(RequestRuleException){}
                }
                model.Templates.Add(new(template.Id,template.Name,template.CurrentVersion,template.IsArchived,Convert.ToBase64String(template.RowVersion),current.Id,template.OwnerUserId==UserId && template.OwnerEmployeeId==actor.Value,template.SourceTaskId,versions));
            }catch(UnauthorizedAccessException){}catch(RequestRuleException){}
        }
        var schedules=section=="templates"?[]:await db.WorkRecurringSchedules.AsNoTracking().Where(s=>s.OwnerUserId==UserId && s.OwnerEmployeeId==actor && (!workspaceId.HasValue || s.DestinationWorkspaceId==workspaceId)).OrderByDescending(s=>s.Id).Take(100).ToListAsync(ct);
        foreach(var schedule in schedules){try{await service.LoadSchedule(schedule.Id,ct,false);model.Schedules.Add(schedule);}catch(UnauthorizedAccessException){}catch(RequestRuleException){}}
        ViewBag.CanCreateRepeat=await HasPersonalPermission("PersonalWorkTasks.Create",actor.Value,ct);return View(model);
    }
    [HttpGet]
    public async Task<IActionResult> CopyTask(int id,int? templateId,CancellationToken ct,bool includeChildren=true)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        try{
            var blueprint=await Repeater(actor.Value).Blueprints.Capture(id,ct,includeChildren);
            var model=new WorkTaskSpawnModel{SourceTaskId=id,IncludeChildren=includeChildren,Title=blueprint.Nodes.Single(n=>n.ParentKey==null).Title,SourceHash=WorkTaskBlueprintPolicy.Hash(WorkTaskBlueprintPolicy.Serialize(blueprint)),DestinationWorkspaceId=blueprint.SourceWorkspaceId};
            if(templateId.HasValue){
                var template=await db.WorkTaskTemplates.AsNoTracking().SingleOrDefaultAsync(t=>t.Id==templateId && t.SourceTaskId==id && t.OwnerUserId==UserId && t.OwnerEmployeeId==actor && !t.IsArchived,ct);if(template==null)return Forbid();
                ViewBag.TemplateForUpdate=template;
            }
            await PopulateRepeatForm(model,blueprint,actor.Value,ct);
            if(Request.Headers["X-Work-Modal"]=="1")
            {
                var root=blueprint.Nodes.Single(node=>node.ParentKey==null);
                var editor=new WorkTaskCreateModel { Title=root.Title, Description=root.Description, WorkspaceId=model.DestinationWorkspaceId,
                    Space=model.DestinationWorkspaceId.HasValue?"shared":"personal", AssignedToEmployeeId=root.AssigneeId, ReviewerEmployeeId=root.ReviewerId,
                    RequiresReview=root.Rules.Review, Priority=root.Priority, Privacy=root.Privacy, ProgressMethod=root.ProgressMethod, Weight=root.Weight,
                    Collaborators=root.Collaborators, Followers=root.Followers, StartAt=model.StartsAtLocal,
                    DueAt=root.DueOffsetMinutes.HasValue?model.StartsAtLocal.AddMinutes(root.DueOffsetMinutes.Value):null };
                await PopulateTaskForm(editor,actor.Value,ct);
                ViewBag.SelectedTaskPeople=ViewBag.BlueprintPeople;
                ViewBag.CopyTaskEditor=true;
                ViewBag.CopyEditorModel=editor;
                return PartialView("_CopyTaskDialog",model);
            }
            return Request.Headers["X-Work-Tools"]=="1"?PartialView("CopyTask",model):View("CopyTask",model);
        }catch(UnauthorizedAccessException){return Forbid();}catch(RequestRuleException error){return BadRequest(error.Message);}
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> CopyTask(WorkTaskSpawnModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Thông tin tạo việc chưa hợp lệ.");
        var task=await Repeater(actor.Value).Blueprints.Spawn(model,ct);return RepeatRedirect(nameof(Details),new{id=task.Id});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTemplate(WorkTemplateSaveModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Thông tin mẫu chưa hợp lệ.");
        var template=await Repeater(actor.Value).SaveTemplate(model,ct);return RepeatRedirect(nameof(Repeating),new{workspaceId=template.WorkspaceId});
    }
    [HttpGet]
    public async Task<IActionResult> TemplateVersion(long versionId,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        try{
            var service=Repeater(actor.Value);await service.Blueprints.Require("PersonalWorkTasks.Create",ct);var (version,blueprint)=await service.Blueprints.Version(versionId,ct);
            var form=new WorkTaskSpawnModel{TemplateVersionId=versionId,SourceHash=version.ContentHash,DestinationWorkspaceId=blueprint.SourceWorkspaceId};
            // A newer private version may have renamed the template. The old version's own content is the safe label.
            ViewBag.TemplateName=blueprint.Nodes.Single(n=>n.ParentKey==null).Title;ViewBag.TemplateNumber=version.Version;await PopulateRepeatForm(form,blueprint,actor.Value,ct);return Request.Headers["X-Work-Tools"]=="1"?PartialView("CopyTask",form):View("CopyTask",form);
        }catch(UnauthorizedAccessException){return Forbid();}catch(RequestRuleException error){return BadRequest(error.Message);}
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ArchiveTemplate(int id,bool archive,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        var template=await db.WorkTaskTemplates.SingleOrDefaultAsync(t=>t.Id==id && t.OwnerUserId==UserId && t.OwnerEmployeeId==actor,ct);if(template==null)return Forbid();
        var version=await db.WorkTaskTemplateVersions.AsNoTracking().SingleAsync(v=>v.TemplateId==template.Id && v.Version==template.CurrentVersion,ct);
        await Repeater(actor.Value).Blueprints.Version(version.Id,ct,true);
        if(rowVersion!=Convert.ToBase64String(template.RowVersion))return Conflict("Mẫu đã thay đổi. Hãy tải lại.");
        var before=WorkTaskRepeatAuditPolicy.Template(template,version.ContentHash);
        template.IsArchived=archive;template.UpdatedAtUtc=DateTime.UtcNow;db.WorkTaskHistories.Add(new(){WorkTaskId=template.SourceTaskId,ActorEmployeeId=actor.Value,Action="TemplateStateChanged",AfterJson=System.Text.Json.JsonSerializer.Serialize(new{template.Id,template.IsArchived})});
        db.WorkTaskRepeatAudits.Add(new(){TemplateId=template.Id,BeforeTemplateVersionId=version.Id,AfterTemplateVersionId=version.Id,ActorUserId=UserId!,ActorEmployeeId=actor.Value,Action="TemplateStateChanged",BeforeJson=before,AfterJson=WorkTaskRepeatAuditPolicy.Template(template,version.ContentHash)});
        await db.SaveChangesAsync(ct);return RepeatRedirect(nameof(Repeating),new{workspaceId=template.WorkspaceId});
    }
    [HttpGet]
    public async Task<IActionResult> Schedule(int? id,long? templateVersionId,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        try{
            var service=Repeater(actor.Value);WorkRecurringScheduleModel form;WorkTaskBlueprint blueprint;
            if(id.HasValue){
                var schedule=await service.LoadSchedule(id.Value,ct);
                var sourceVersionId=schedule.TemplateVersionId??throw new RequestRuleException("Lịch này không sử dụng mẫu công việc. Không thể chỉnh sửa bằng biểu mẫu lịch từ mẫu.");
                var(version,content)=await service.Blueprints.Version(sourceVersionId,ct,true);blueprint=content;
                form=new(){Id=schedule.Id,RequestId=schedule.CreationKey,RowVersion=Convert.ToBase64String(schedule.RowVersion),Name=schedule.Name,TemplateVersionId=schedule.TemplateVersionId,SourceHash=version.ContentHash,
                    DestinationWorkspaceId=schedule.DestinationWorkspaceId,WorkGroupId=schedule.WorkGroupId,Privacy=schedule.Privacy,AssigneeEmployeeId=schedule.AssigneeEmployeeId,ReviewerEmployeeId=schedule.ReviewerEmployeeId,
                    DeadlineOffsetMinutes=schedule.DeadlineOffsetMinutes,StartsAtLocal=schedule.StartsAtLocal,EndsAtLocal=schedule.EndsAtLocal,TimeZoneId=schedule.TimeZoneId,Frequency=schedule.Frequency,Interval=schedule.Interval,
                    SelectedWeekdays=Enumerable.Range(0,7).Where(d=>(schedule.Weekdays&(1<<d))!=0).ToArray(),MissingDay=schedule.MissingDay,CatchUp=schedule.CatchUp,GraceMinutes=schedule.GraceMinutes,IsPaused=schedule.IsPaused};
                var canShared=await HasPersonalPermission("PersonalWorkTasks.SharedView",actor.Value,ct);var visible=WorkWorkspaceAccess.Readable(db,actor.Value).Where(t=>t.WorkspaceId==null||canShared).Select(t=>t.Id);
                ViewBag.Occurrences=await db.WorkRecurringOccurrences.AsNoTracking().Where(o=>o.ScheduleId==id).OrderByDescending(o=>o.ScheduledAtUtc).Take(50)
                    .Select(o=>new WorkOccurrenceItem(o.ScheduledAtUtc,o.Status,o.RootTaskId.HasValue && visible.Contains(o.RootTaskId.Value)?o.RootTaskId:null,
                        db.WorkTaskTemplateVersions.Where(v=>v.Id==o.TemplateVersionId).Select(v=>(int?)v.Version).FirstOrDefault())).ToListAsync(ct);
                var audit=await db.WorkTaskRepeatAudits.AsNoTracking().Where(a=>a.ScheduleId==id && a.ActorUserId==UserId).OrderByDescending(a=>a.Id).Take(50).ToListAsync(ct);
                var permittedVersions=new HashSet<long>();
                foreach(var versionId in audit.SelectMany(a=>new[]{a.BeforeTemplateVersionId,a.AfterTemplateVersionId}).Where(v=>v.HasValue).Select(v=>v!.Value).Distinct()){
                    try{await service.Blueprints.Version(versionId,ct,true);permittedVersions.Add(versionId);}catch(UnauthorizedAccessException){}catch(RequestRuleException){}
                }
                ViewBag.RepeatAudit=audit.Where(a=>(!a.BeforeTemplateVersionId.HasValue || permittedVersions.Contains(a.BeforeTemplateVersionId.Value)) && (!a.AfterTemplateVersionId.HasValue || permittedVersions.Contains(a.AfterTemplateVersionId.Value))).ToList();
                ViewBag.HasOccurrences=await db.WorkRecurringOccurrences.AnyAsync(o=>o.ScheduleId==id,ct);ViewBag.ScheduleArchived=schedule.IsArchived;ViewBag.ScheduleError=schedule.LastError;
            }else{
                if(templateVersionId==null)return BadRequest("Chọn phiên bản mẫu trước khi tạo lịch.");await service.Blueprints.Require("PersonalWorkTasks.Create",ct);
                var(version,content)=await service.Blueprints.Version(templateVersionId.Value,ct);blueprint=content;
                var title=blueprint.Nodes.Single(n=>n.ParentKey==null).Title;
                form=new(){TemplateVersionId=templateVersionId,Name=title.Length>120?title[..120]:title,SourceHash=version.ContentHash,DestinationWorkspaceId=blueprint.SourceWorkspaceId};
            }
            await PopulateRepeatForm(form,blueprint,actor.Value,ct);return View(form);
        }catch(UnauthorizedAccessException){return Forbid();}catch(RequestRuleException error){return BadRequest(error.Message);}
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Schedule(WorkRecurringScheduleModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Thông tin lịch chưa hợp lệ.");
        var schedule=await Repeater(actor.Value).SaveSchedule(model,ct);return RepeatRedirect(nameof(Schedule),new{id=schedule.Id});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewSchedule(WorkRecurringScheduleModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Thông tin lịch chưa hợp lệ.");
        var(schedule,_)=await Repeater(actor.Value).ValidateSchedule(model,ct);var slots=new List<WorkRepeatPreviewItem>();var cursor=0;
        for(var i=0;i<10;i++){var next=WorkRecurrencePolicy.Next(schedule,cursor);if(next==null)break;slots.Add(new(TimeZoneInfo.ConvertTimeFromUtc(next.ScheduledAtUtc,WorkRecurrencePolicy.Zone(schedule.TimeZoneId)),next.ScheduledAtUtc,schedule.TimeZoneId));cursor=next.Index+1;}
        return Json(new{occurrences=slots});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeSchedule(int id,string command,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest();
        var createdPaths=new List<string>();HttpContext.Items["WorkTaskUploadRollback"]=(Action)(()=>{foreach(var path in createdPaths){try{System.IO.File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}});
        await Repeater(actor.Value).State(id,command,rowVersion,ct,Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkTasks"),createdPaths);return RepeatRedirect(nameof(Repeating),new{});
    }
}
