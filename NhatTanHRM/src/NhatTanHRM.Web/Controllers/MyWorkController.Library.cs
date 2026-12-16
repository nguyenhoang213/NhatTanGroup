using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
public sealed partial class MyWorkController
{
    private WorkTemplateLibraryService LibraryService(int actor)=>new(db,permissions,UserId??throw new UnauthorizedAccessException(),actor);
    private string LibraryStorage=>Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkTasks");
    private async Task LibraryPeople(IEnumerable<WorkBlueprintNode> nodes,CancellationToken ct)
    {
        var ids=nodes.SelectMany(n=>n.Followers.Concat(n.Collaborators).Append(n.AssigneeId).Concat(n.ReviewerId.HasValue?[n.ReviewerId.Value]:[])).Distinct().ToArray();
        ViewBag.LibraryPeople=await db.Employees.AsNoTracking().Where(e=>ids.Contains(e.EmployeeID)).Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,null,null)).ToListAsync(ct);
    }
    private List<string> LibraryRollback()
    {
        if(HttpContext.Items["WorkLibraryRollbackPaths"] is List<string> existing)return existing;
        var paths=new List<string>();HttpContext.Items["WorkLibraryRollbackPaths"]=paths;HttpContext.Items["WorkTaskUploadRollback"]=(Action)(()=>{foreach(var path in paths){try{System.IO.File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}});return paths;
    }
    [HttpGet]
    public async Task<IActionResult> Library(CancellationToken ct,WorkLibraryKind kind=WorkLibraryKind.Task,string panel="manager",int? id=null,int? version=null,bool duplicate=false,int? sourceTaskId=null,string? keyword=null,WorkLibraryScope? scope=null,string? category=null,string state="active",int? targetTaskId=null,int? targetScheduleId=null)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();var service=LibraryService(actor.Value);
        if(!Enum.IsDefined(kind) || scope.HasValue && !Enum.IsDefined(scope.Value) || state is not ("active" or "archived" or "all"))return BadRequest("Bộ lọc mẫu không hợp lệ.");
        if(Request.Headers["X-Work-Tools"]!="1")return RedirectToAction(nameof(Index),new{tools="templates"});
        ViewBag.LibrarySpaces=await CreatableTaskSpaces(actor.Value,ct);
        var shared=await Repeater(actor.Value).Blueprints.Allowed("PersonalWorkTasks.SharedView",ct);
        if(panel=="composer"){
            await service.Require("Use",ct);
            if(id.HasValue){var(entry,record,snapshot)=await service.Read(id.Value,version,ct,false);return Json(new{entry.Id,entry.Name,record.Version,snapshot.Blueprint,snapshot.Fields});}
            return Json(await service.Visible().AsNoTracking().Where(t=>!t.IsArchived && t.Kind==kind && (t.Scope!=WorkLibraryScope.Workspace || shared)).OrderBy(t=>t.Name).Select(t=>new{t.Id,t.Name}).Take(100).ToListAsync(ct));
        }
        if(panel=="target"){
            await service.Require("Use",ct);await Repeater(actor.Value).Blueprints.Require("PersonalWorkTasks.ManageReportForms",ct);
            var target=await WorkWorkspaceAccess.Writable(db,actor.Value).Where(t=>t.Id==targetTaskId && t.CreatedByEmployeeId==actor && (t.WorkspaceId==null || shared)).Select(t=>new{t.Title,t.RowVersion}).SingleOrDefaultAsync(ct);
            if(target==null)return Forbid();return Json(new{target.Title,rowVersion=Convert.ToBase64String(target.RowVersion)});
        }
        if(panel=="editor"){
            var form=await service.Editor(id,kind,ct,duplicate,sourceTaskId);
            await LibraryPeople(JsonSerializer.Deserialize<List<WorkBlueprintNode>>(form.NodesJson)??[],ct);
            ViewBag.LibraryDocuments=await db.WorkLibraryDocuments.AsNoTracking().Where(d=>form.DocumentIds.Contains(d.Id) && d.TemplateId==form.Id).ToListAsync(ct);
            ViewBag.LibraryReports=await db.WorkLibraryVersions.Where(v=>service.Visible().Any(t=>t.Id==v.TemplateId && (t.Scope!=WorkLibraryScope.Workspace || shared) && t.Kind==WorkLibraryKind.Report && !t.IsArchived && t.CurrentVersion==v.Version)).Select(v=>new WorkLibraryChoice(v.Id,v.Template.Name,v.Version)).ToListAsync(ct);
            return PartialView("_LibraryEditor",form);
        }
        if(panel=="share"){
            if(!id.HasValue)return BadRequest("Chọn mẫu cần chia sẻ.");var entry=await service.Load(id.Value,"Share",ct);ViewBag.LibraryEntry=entry;
            return PartialView("_LibraryShare",new WorkLibraryShareModel{Id=entry.Id,RowVersion=Convert.ToBase64String(entry.RowVersion),Scope=entry.Scope,WorkspaceId=entry.WorkspaceId});
        }
        if(panel is "details" or "history" or "use"){
            if(!id.HasValue)return BadRequest("Chọn mẫu.");var(entry,record,snapshot)=await service.Read(id.Value,version,ct,panel!="use");
            ViewBag.LibraryEntry=entry;ViewBag.LibrarySnapshot=snapshot;
            ViewBag.LibraryDocuments=await db.WorkLibraryDocuments.AsNoTracking().Where(d=>snapshot.DocumentIds.Contains(d.Id) && d.TemplateId==entry.Id).ToListAsync(ct);
            if(panel=="use"){
                ViewBag.LibraryGroups=await db.WorkGroups.AsNoTracking().Where(g=>!g.IsArchived && g.WorkspaceId!=null && WorkWorkspaceAccess.Memberships(db,actor.Value).Any(w=>w.Id==g.WorkspaceId)).Select(g=>new WorkRepeatGroup(g.Id,g.WorkspaceId!.Value,g.Name)).ToListAsync(ct);
                ViewBag.LibraryTargets=await WorkWorkspaceAccess.Writable(db,actor.Value).Where(t=>t.CreatedByEmployeeId==actor && (t.WorkspaceId==null || shared)).OrderByDescending(t=>t.Id).Take(100).Select(t=>new WorkTemplateSourceItem(t.Id,t.Title)).ToListAsync(ct);
                var form=new WorkLibraryUseModel{Id=entry.Id,Version=record.Version,Title=snapshot.Blueprint?.Nodes.Single(n=>n.ParentKey==null).Title??entry.Name,DestinationWorkspaceId=entry.Scope==WorkLibraryScope.Workspace?entry.WorkspaceId:null,NodesJson=JsonSerializer.Serialize(snapshot.Blueprint?.Nodes??[]),TargetTaskId=targetTaskId,TargetScheduleId=targetScheduleId};
                if(targetTaskId.HasValue)form.RowVersion=await WorkWorkspaceAccess.Writable(db,actor.Value).Where(t=>t.Id==targetTaskId && t.CreatedByEmployeeId==actor).Select(t=>Convert.ToBase64String(t.RowVersion)).SingleOrDefaultAsync(ct);
                if(targetScheduleId.HasValue){var schedule=await Repeater(actor.Value).LoadSchedule(targetScheduleId.Value,ct);form.RowVersion=Convert.ToBase64String(schedule.RowVersion);form.DestinationWorkspaceId=schedule.DestinationWorkspaceId;form.WorkGroupId=schedule.WorkGroupId;form.StartsAtLocal=TimeZoneInfo.ConvertTimeFromUtc(schedule.NextRunAtUtc??DateTime.UtcNow,WorkRecurrencePolicy.Zone(schedule.TimeZoneId));}
                await LibraryPeople(snapshot.Blueprint?.Nodes??[],ct);
                return PartialView("_LibraryUse",form);
            }
            // Do not disclose other users' private usage targets through a globally shared library.
            var visibleTaskIds=WorkWorkspaceAccess.Readable(db,actor.Value).Where(t=>t.WorkspaceId==null || shared).Select(t=>t.Id);
            var memberSpaces=WorkWorkspaceAccess.Memberships(db,actor.Value).Select(w=>w.Id);
            var visibleScheduleIds=db.WorkRecurringSchedules.Where(s=>s.OwnerUserId==UserId && s.OwnerEmployeeId==actor && (s.DestinationWorkspaceId==null || shared && memberSpaces.Contains(s.DestinationWorkspaceId.Value))).Select(s=>s.Id);
            ViewBag.LibraryHistory=await db.WorkLibraryUsages.AsNoTracking().Where(u=>u.TemplateId==id && (u.RootTaskId==null && u.ScheduleId==null || u.ActorEmployeeId==actor && (!u.RootTaskId.HasValue || visibleTaskIds.Contains(u.RootTaskId.Value)) && (!u.ScheduleId.HasValue || visibleScheduleIds.Contains(u.ScheduleId.Value)))).OrderByDescending(u=>u.Id).Take(50).ToListAsync(ct);
            ViewBag.LibrarySelectedVersion=record.Version;
            ViewBag.LibraryVersions=await db.WorkLibraryVersions.AsNoTracking().Where(v=>v.TemplateId==id).OrderByDescending(v=>v.Version).Select(v=>new WorkTemplateVersionItem(v.Id,v.Version,v.CreatedAtUtc)).Take(50).ToListAsync(ct);
            return PartialView("_LibraryDetails",snapshot);
        }
        if(panel!="manager")return BadRequest("Mục mẫu không hợp lệ.");
        var canUse=await service.Allowed("Use",ct);var manage=await service.Allowed("Manage",ct);
        var share=await service.Allowed("Share",ct);var archive=await service.Allowed("Archive",ct);var restore=await service.Allowed("Restore",ct);var delete=await service.Allowed("Delete",ct);
        if(!canUse && !manage && !share && !archive && !restore && !delete)return Forbid();
        var model=new WorkLibraryPage{Kind=kind,Keyword=keyword,Scope=scope,Category=category,State=state,CanCreate=manage,TargetTaskId=targetTaskId};
        var query=service.Visible().AsNoTracking().Where(t=>t.Kind==kind && (canUse || t.OwnerUserId==UserId && t.OwnerEmployeeId==actor) && (t.Scope!=WorkLibraryScope.Workspace || shared));
        model.Categories=await query.Where(t=>t.Category!=null).Select(t=>t.Category!).Distinct().OrderBy(s=>s).ToListAsync(ct);
        if(!string.IsNullOrWhiteSpace(keyword))query=query.Where(t=>t.Name.Contains(keyword.Trim()));
        if(scope.HasValue)query=query.Where(t=>t.Scope==scope);if(!string.IsNullOrWhiteSpace(category))query=query.Where(t=>t.Category==category);
        if(state!="all")query=query.Where(t=>t.IsArchived==(state=="archived"));
        var entries=await query.OrderByDescending(t=>t.Id).Take(100).ToListAsync(ct);var ids=entries.Select(t=>t.Id).ToArray();
        var versions=await db.WorkLibraryVersions.AsNoTracking().Where(v=>ids.Contains(v.TemplateId)).Select(v=>new{v.Id,v.TemplateId,v.Version}).ToListAsync(ct);
        var publish=await service.CanPublish(ct);
        var manageable=await WorkWorkspaceAccess.Memberships(db,actor.Value).Include(w=>w.Members).Where(w=>ids.Length>0).ToListAsync(ct);
        foreach(var entry in entries){var owned=entry.OwnerEmployeeId==actor && entry.OwnerUserId==UserId && (entry.Scope!=WorkLibraryScope.System || publish) && (entry.Scope!=WorkLibraryScope.Workspace || manageable.Any(w=>w.Id==entry.WorkspaceId && WorkWorkspaceAccess.CanManage(w,actor.Value)));model.Rows.Add(new(entry,versions.Single(v=>v.TemplateId==entry.Id && v.Version==entry.CurrentVersion).Id,canUse,owned&&manage,owned&&share,owned&&archive,owned&&restore,owned&&delete));}
        return PartialView("_LibraryManager",model);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveLibrary(WorkLibraryEditModel model,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Thông tin mẫu không hợp lệ. Kiểm tra các trường bắt buộc và độ dài.");var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        var entry=await LibraryService(actor.Value).Save(model,LibraryStorage,LibraryRollback(),ct);return Json(new{url=Url.Action(nameof(Library),new{kind=entry.Kind}),id=entry.Id});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewLibrary(WorkLibraryUseModel model,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Thông tin sử dụng mẫu không hợp lệ.");var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();return Json(await LibraryService(actor.Value).Preview(model,ct));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> UseLibrary(WorkLibraryUseModel model,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Thông tin sử dụng mẫu không hợp lệ.");var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        var result=await LibraryService(actor.Value).Use(model,LibraryStorage,LibraryRollback(),ct);return Json(new{taskId=result.TaskId,scheduleId=result.ScheduleId,url=Url.Action(nameof(Library))});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> ShareLibrary(WorkLibraryShareModel model,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Thông tin chia sẻ không hợp lệ.");var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();await LibraryService(actor.Value).Share(model,ct);return Json(new{url=Url.Action(nameof(Library))});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> LibraryState(int id,string command,string rowVersion,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();await LibraryService(actor.Value).State(id,command,rowVersion,ct);return Json(new{url=Url.Action(nameof(Library))});
    }
    [HttpGet]
    public async Task<IActionResult> DownloadLibraryDocument(int id,int version,long documentId,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();var service=LibraryService(actor.Value);var loaded=await service.Read(id,version,ct,true);await service.RequireDocumentRead(loaded.Entry,ct);
        if(!loaded.Snapshot.DocumentIds.Contains(documentId))return NotFound();var doc=await db.WorkLibraryDocuments.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==documentId && d.TemplateId==id,ct);if(doc==null)return NotFound();
        var path=WorkCollaborationPolicy.FilePath(LibraryStorage,doc.StoredName);if(!System.IO.File.Exists(path))return NotFound();return PhysicalFile(path,WorkCollaborationPolicy.Mime(doc.OriginalName),doc.OriginalName);
    }
}
