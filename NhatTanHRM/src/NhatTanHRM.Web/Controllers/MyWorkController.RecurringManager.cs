using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
public sealed partial class MyWorkController
{
    private async Task<IActionResult> RecurringPanel(int actor,int? workspaceId,string? keyword,string state,string panel,int? scheduleId,CancellationToken ct)
    {
        var service=Repeater(actor);
        if(panel is "editor" or "records"){
            WorkRecurringSchedule? saved=scheduleId.HasValue?await service.LoadSchedule(scheduleId.Value,ct,false):null;
            if(panel=="records"){
                if(saved==null)return BadRequest("Chọn lịch cần xem.");
                var recordReadable=WorkWorkspaceAccess.Readable(db,actor);
                if(!await HasPersonalPermission("PersonalWorkTasks.SharedView",actor,ct))recordReadable=recordReadable.Where(t=>t.WorkspaceId==null);
                var visible=recordReadable.Select(t=>t.Id);
                ViewBag.RecordTasks=await db.WorkRecurringOccurrences.AsNoTracking().Where(o=>o.ScheduleId==saved.Id && (!o.RootTaskId.HasValue || visible.Contains(o.RootTaskId.Value))).OrderByDescending(o=>o.ScheduledAtUtc).Take(50).ToListAsync(ct);
                ViewBag.RecordHistory=await db.WorkTaskRepeatAudits.AsNoTracking().Where(a=>a.ScheduleId==saved.Id && a.ActorUserId==UserId).OrderByDescending(a=>a.Id).Take(50).ToListAsync(ct);
                return PartialView("_RecurringRecords",saved);
            }
            await service.Blueprints.Require("PersonalWorkTasks.Create",ct);
            var model=new WorkRecurringDraftModel{WorkspaceId=workspaceId,AssigneeEmployeeId=actor,TitlePeriodUnit="Day"};
            if(saved!=null){
                var blueprint=saved.BlueprintJson==null?await service.ScheduleBlueprint(saved,ct,true):WorkTaskBlueprintPolicy.Read(saved.BlueprintJson);var root=blueprint.Nodes.Single(n=>n.ParentKey==null);
                var deadline=WorkTaskRepeatingService.DeadlineDisplay((int?)root.DueOffsetMinutes);
                model=new(){Id=saved.Id,RequestId=saved.CreationKey,RowVersion=Convert.ToBase64String(saved.RowVersion),Name=saved.Name,Description=root.Description,WorkspaceId=saved.DestinationWorkspaceId,WorkGroupId=saved.WorkGroupId,
                    AssigneeEmployeeId=root.AssigneeId,ReviewerEmployeeId=root.ReviewerId,Followers=root.Followers,Privacy=saved.Privacy,Priority=root.Priority,ProgressMethod=root.ProgressMethod,RequireAcceptance=root.Rules.Acceptance,RequiresReview=root.Rules.Review,
                    DeadlineValue=deadline.Value,DeadlineUnit=blueprint.RecurringDeadlineTime.HasValue?"clock":deadline.Unit,DeadlineTime=blueprint.RecurringDeadlineTime,NodesJson=JsonSerializer.Serialize(blueprint.Nodes),ChecklistText=string.Join('\n',root.Checklists),CreationMode=saved.CreationMode,IncludeChildren=saved.IncludeChildren,Frequency=saved.Frequency,Interval=saved.Interval,
                    TitlePeriodUnit=blueprint.RecurringTitleDate?.Unit??"None",TitlePeriodOffset=blueprint.RecurringTitleDate?.Offset??0,TitleDateFormat=blueprint.RecurringTitleDate?.Format??"{dd}/{MM}/{yyyy}",
                    Weekdays=Enumerable.Range(0,7).Where(d=>(saved.Weekdays&(1<<d))!=0).ToArray(),MonthDay=saved.UseMonthEnd?0:saved.MonthDay??saved.StartsAtLocal.Day,StartDate=DateOnly.FromDateTime(saved.StartsAtLocal),StartTime=TimeOnly.FromDateTime(saved.StartsAtLocal),
                    EndMode=saved.MaxOccurrences.HasValue?"count":saved.EndsAtLocal.HasValue?"date":"none",EndDate=saved.EndsAtLocal.HasValue?DateOnly.FromDateTime(saved.EndsAtLocal.Value):null,MaxOccurrences=saved.MaxOccurrences,SkipIfPreviousIncomplete=saved.SkipIfPreviousIncomplete,IsPaused=saved.IsPaused,CatchUp=saved.CatchUp,MissingDay=saved.MissingDay};
            }
            ViewBag.RecurringSpaces=await CreatableTaskSpaces(actor,ct);
            var spaces=((List<WorkWorkspaceTab>)ViewBag.RecurringSpaces).Select(s=>s.Id).ToArray();
            ViewBag.RecurringGroups=await db.WorkGroups.AsNoTracking().Where(g=>g.WorkspaceId.HasValue && spaces.Contains(g.WorkspaceId.Value) && !g.IsArchived).Select(g=>new WorkRepeatGroup(g.Id,g.WorkspaceId!.Value,g.Name)).ToListAsync(ct);
            var selected=new[]{model.AssigneeEmployeeId,model.ReviewerEmployeeId??0}.Concat(model.Followers).Concat(JsonSerializer.Deserialize<List<WorkBlueprintNode>>(model.NodesJson)!.SelectMany(n=>n.Collaborators.Concat(n.Followers).Append(n.AssigneeId).Append(n.ReviewerId??0))).Distinct().ToArray();
            ViewBag.RecurringPeople=await db.Employees.AsNoTracking().Where(e=>selected.Contains(e.EmployeeID)).Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,null,null)).ToListAsync(ct);
            var selectedSource=await service.Blueprints.Source(model.WorkspaceId,ct);
            ViewBag.CanDesignRecurringReport=await service.Blueprints.Allowed("PersonalWorkTasks.ManageReportForms",ct) && (selectedSource==null || WorkWorkspaceConfigurationPolicy.Allows(selectedSource,actor,"ReportForm"));
            if(saved!=null && ViewBag.CanDesignRecurringReport is true){var root=JsonSerializer.Deserialize<List<WorkBlueprintNode>>(model.NodesJson)!.Single(n=>n.ParentKey==null);if(root.ReportSchemaJson!=null)model.Fields=WorkTaskReportService.Read(root.ReportSchemaJson).ToList();}
            ViewBag.RecurringFiles=saved==null?new List<WorkRecurringTemplateFile>():await db.WorkRecurringTemplateFiles.AsNoTracking().Where(f=>f.ScheduleId==saved.Id && !f.IsArchived).ToListAsync(ct);
            ViewBag.CanAttachRecurring=await service.Blueprints.Allowed("PersonalWorkTasks.Attach",ct) && (selectedSource==null || WorkWorkspaceConfigurationPolicy.Allows(selectedSource,actor,"Attach"));
            return PartialView("_RecurringEditor",model);
        }
        if(state is not ("all" or "running" or "paused" or "ended"))return BadRequest("Trạng thái không hợp lệ.");
        var shared=await HasPersonalPermission("PersonalWorkTasks.SharedView",actor,ct);
        var memberships=await WorkWorkspaceAccess.Memberships(db,actor).AsNoTracking().Include(w=>w.Members).Include(w=>w.Settings).ToListAsync(ct);
        var workspaceIds=memberships.Select(w=>w.Id).ToArray();
        var candidates=await db.WorkRecurringSchedules.AsNoTracking().Where(s=>s.OwnerUserId==UserId && s.OwnerEmployeeId==actor && !s.IsArchived && (!workspaceId.HasValue || s.DestinationWorkspaceId==workspaceId) && (s.DestinationWorkspaceId==null || shared && workspaceIds.Contains(s.DestinationWorkspaceId.Value))).OrderByDescending(s=>s.Id).Take(100).ToListAsync(ct);
        var versionIds=candidates.Where(s=>s.TemplateVersionId.HasValue).Select(s=>s.TemplateVersionId!.Value).ToArray();
        var versions=await db.WorkTaskTemplateVersions.AsNoTracking().Where(v=>versionIds.Contains(v.Id)).ToDictionaryAsync(v=>v.Id,ct);
        var definitions=new Dictionary<int,WorkTaskBlueprint>();
        foreach(var candidate in candidates){try{
            var json=candidate.BlueprintJson??(candidate.TemplateVersionId.HasValue && versions.TryGetValue(candidate.TemplateVersionId.Value,out var version)?version.BlueprintJson:null);
            if(json==null)continue;var b=WorkTaskBlueprintPolicy.Read(json);
            if(WorkTaskBlueprintPolicy.CanRead(b,actor,memberships.SingleOrDefault(w=>w.Id==candidate.DestinationWorkspaceId)))definitions[candidate.Id]=b;
        }catch(RequestRuleException){}}
        var sourceIds=definitions.Values.Where(b=>!b.Standalone).SelectMany(b=>b.Nodes.Select(n=>n.SourceTaskId)).Distinct().ToArray();
        var readable=WorkWorkspaceAccess.Readable(db,actor).Where(t=>t.WorkspaceId==null || shared);
        var allowedSources=(await readable.Where(t=>sourceIds.Contains(t.Id)).Select(t=>t.Id).ToListAsync(ct)).ToHashSet();
        candidates=candidates.Where(s=>definitions.TryGetValue(s.Id,out var b) && (b.Standalone || b.Nodes.All(n=>allowedSources.Contains(n.SourceTaskId)))).ToList();
        var ids=candidates.Select(s=>s.Id).ToArray();var visibleIds=readable.Select(t=>t.Id);
        var generated=await db.WorkRecurringOccurrences.Where(o=>ids.Contains(o.ScheduleId) && o.RootTaskId.HasValue && visibleIds.Contains(o.RootTaskId.Value)).GroupBy(o=>o.ScheduleId).Select(g=>new{Id=g.Key,Count=g.Count()}).ToDictionaryAsync(g=>g.Id,g=>g.Count,ct);
        var canCreate=await HasPersonalPermission("PersonalWorkTasks.Create",actor,ct);
        var zone=WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh");var today=TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,zone).Date;
        var todayUtc=TimeZoneInfo.ConvertTimeToUtc(today,zone);var tomorrowUtc=TimeZoneInfo.ConvertTimeToUtc(today.AddDays(1),zone);
        var todaySchedules=(await db.WorkRecurringOccurrences.Where(o=>ids.Contains(o.ScheduleId) && o.ScheduledAtUtc>=todayUtc && o.ScheduledAtUtc<tomorrowUtc && o.RootTaskId.HasValue).Select(o=>o.ScheduleId).Distinct().ToListAsync(ct)).ToHashSet();
        var rows=candidates.Select(s=>new WorkRecurringListItem(s.Id,s.Name,WorkRecurrencePolicy.FrequencyName(s.Frequency),s.CreationMode,s.IncludeChildren,s.NextRunAtUtc,generated.GetValueOrDefault(s.Id),s.NextRunAtUtc==null?"ended":s.IsPaused?"paused":"running",Convert.ToBase64String(s.RowVersion),canCreate && s.NextRunAtUtc.HasValue,canCreate,canCreate && todaySchedules.Contains(s.Id))).ToList();
        var counts=new[]{"all","running","paused","ended"}.ToDictionary(s=>s,s=>rows.Count(r=>s=="all" || r.State==s));
        rows=rows.Where(r=>(state=="all" || r.State==state) && (string.IsNullOrWhiteSpace(keyword) || r.Name.Contains(keyword.Trim(),StringComparison.OrdinalIgnoreCase))).ToList();
        return PartialView("_RecurringManager",new WorkRecurringManagerPage{WorkspaceId=workspaceId,Keyword=keyword,State=state,CanCreate=canCreate,Counts=counts,Schedules=rows,Total=rows.Count});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveRecurring(WorkRecurringDraftModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();
        if(!ModelState.IsValid)return BadRequest("Thông tin lịch chưa hợp lệ: "+string.Join("; ",ModelState.Where(s=>s.Value?.Errors.Count>0).Select(s=>s.Key+": "+string.Join(", ",s.Value!.Errors.Select(e=>string.IsNullOrEmpty(e.ErrorMessage)?"Giá trị không hợp lệ.":e.ErrorMessage)))));
        var service=Repeater(actor.Value);var storage=Path.Combine(environment.ContentRootPath,"PrivateUploads","WorkTasks");
        var createdPaths=new List<string>();HttpContext.Items["WorkTaskUploadRollback"]=(Action)(()=>{foreach(var path in createdPaths){try{System.IO.File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}}});
        var saved=await service.SaveDraft(model,ct,async(schedule,token)=>{
            if(model.TemplateFiles.Length==0 && model.RemoveFileIds.Length==0)return;
            await service.Blueprints.Require("PersonalWorkTasks.Attach",token);var source=await service.Blueprints.Source(schedule.DestinationWorkspaceId,token);
            if(source!=null && !WorkWorkspaceConfigurationPolicy.Allows(source,actor.Value,"Attach"))throw new UnauthorizedAccessException();
            var current=await db.WorkRecurringTemplateFiles.Where(f=>f.ScheduleId==schedule.Id && !f.IsArchived).ToListAsync(token);
            if(model.RemoveFileIds.Any(id=>current.All(f=>f.Id!=id)))throw new RequestRuleException("Tài liệu mẫu đã thay đổi. Tải lại trước khi lưu.");
            var retained=current.Where(f=>!model.RemoveFileIds.Contains(f.Id)).ToList();
            if(retained.Count+model.TemplateFiles.Length>10 || retained.Sum(f=>f.Size)+model.TemplateFiles.Sum(f=>f.Length)>20971520)throw new RequestRuleException("Tối đa 10 tài liệu mẫu, tổng dung lượng 20 MB.");
            foreach(var item in current.Where(f=>model.RemoveFileIds.Contains(f.Id)))item.IsArchived=true;
            foreach(var upload in model.TemplateFiles){var original=Path.GetFileName(upload.FileName);WorkCollaborationPolicy.File(original,upload.Length);var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(original).ToLowerInvariant();Directory.CreateDirectory(storage);var path=WorkCollaborationPolicy.FilePath(storage,stored);
                await using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){createdPaths.Add(path);await upload.CopyToAsync(stream,token);}
                db.WorkRecurringTemplateFiles.Add(new(){ScheduleId=schedule.Id,OriginalName=original,StoredName=stored,Size=upload.Length});
            }
            await db.SaveChangesAsync(token);
        },storage,createdPaths);
        return Json(new{url=Url.Action(nameof(Repeating),new{section="schedules",workspaceId=saved.DestinationWorkspaceId})});
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> PreviewRecurring(WorkRecurringDraftModel model,CancellationToken ct)
    {
        var actor=await CurrentEmployeeId(ct);if(actor==null)return Forbid();if(!ModelState.IsValid)return BadRequest("Thông tin lịch chưa hợp lệ.");
        var service=Repeater(actor.Value);var previous=model.Id.HasValue?await service.LoadSchedule(model.Id.Value,ct,false):null;
        var(candidate,b)=await service.Draft(model,ct,previous);var preview=await service.Preview(candidate,b,ct,previous?.Id);
        var title=b.Nodes.Single(n=>n.ParentKey==null).Title;
        return Json(new{periods=preview.Slots.Count,tasks=preview.TotalTasks,finite=preview.Finite,dates=preview.Slots.Select(s=>TimeZoneInfo.ConvertTimeFromUtc(s.ScheduledAtUtc,WorkRecurrencePolicy.Zone(candidate.TimeZoneId)).ToString("dd/MM/yyyy HH:mm")),
            titles=preview.Slots.Select(s=>WorkRecurringTitlePolicy.Title(title,s.ScheduledAtUtc,candidate.TimeZoneId,b.RecurringTitleDate))});
    }
}
