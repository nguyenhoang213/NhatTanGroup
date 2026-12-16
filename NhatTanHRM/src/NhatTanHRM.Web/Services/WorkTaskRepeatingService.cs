using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed partial class WorkTaskRepeatingService(ApplicationDbContext db,PermissionService permissions,string userId,int actor)
{
    public WorkTaskBlueprintService Blueprints=>new(db,permissions,userId,actor);
    public async Task<WorkTaskTemplate> SaveTemplate(WorkTemplateSaveModel form,CancellationToken ct)
    {
        await Blueprints.Require("PersonalWorkTasks.Create",ct);
        if(form.RequestId==Guid.Empty || string.IsNullOrWhiteSpace(form.Name) || form.Name.Trim().Length>120)throw new RequestRuleException("Nhập tên mẫu hợp lệ và mã yêu cầu.");
        var blueprint=await Blueprints.Capture(form.SourceTaskId,ct,form.IncludeChildren);var json=WorkTaskBlueprintPolicy.Serialize(blueprint);var hash=WorkTaskBlueprintPolicy.Hash(json);
        if(form.SourceHash!=hash)throw new DbUpdateConcurrencyException();
        WorkTaskTemplate template;string? before=null;long? beforeVersionId=null;
        if(form.TemplateId.HasValue){
            template=await db.WorkTaskTemplates.SingleOrDefaultAsync(t=>t.Id==form.TemplateId && t.OwnerUserId==userId && t.OwnerEmployeeId==actor && t.SourceTaskId==form.SourceTaskId && !t.IsArchived,ct)??throw new UnauthorizedAccessException();
            if(Convert.ToBase64String(template.RowVersion)!=form.RowVersion)throw new DbUpdateConcurrencyException();
            var previousVersion=await db.WorkTaskTemplateVersions.AsNoTracking().SingleAsync(v=>v.TemplateId==template.Id && v.Version==template.CurrentVersion,ct);
            beforeVersionId=previousVersion.Id;before=WorkTaskRepeatAuditPolicy.Template(template,previousVersion.ContentHash);
            template.CurrentVersion++;
        }else{
            var previous=await db.WorkTaskTemplates.SingleOrDefaultAsync(t=>t.OwnerUserId==userId && t.CreationKey==form.RequestId,ct);
            if(previous!=null){
                if(previous.OwnerEmployeeId!=actor)throw new UnauthorizedAccessException();
                var firstHash=await db.WorkTaskTemplateVersions.Where(v=>v.TemplateId==previous.Id && v.Version==1).Select(v=>v.ContentHash).SingleAsync(ct);
                if(previous.SourceTaskId!=form.SourceTaskId || previous.Name!=form.Name.Trim() || firstHash!=hash)throw new DbUpdateConcurrencyException();return previous;
            }
            if(await db.WorkTaskTemplates.CountAsync(t=>t.OwnerUserId==userId,ct)>=100)throw new RequestRuleException("Mỗi tài khoản lưu tối đa 100 mẫu, gồm cả mẫu đã lưu trữ.");
            template=new(){OwnerUserId=userId,OwnerEmployeeId=actor,SourceTaskId=form.SourceTaskId,WorkspaceId=blueprint.SourceWorkspaceId,CreationKey=form.RequestId};db.WorkTaskTemplates.Add(template);
        }
        template.Name=form.Name.Trim();template.WorkspaceId=blueprint.SourceWorkspaceId;template.UpdatedAtUtc=DateTime.UtcNow;
        template.Versions.Add(new(){Version=template.CurrentVersion,BlueprintJson=json,ContentHash=hash,CreatedByEmployeeId=actor});
        db.WorkTaskHistories.Add(new(){WorkTaskId=form.SourceTaskId,ActorEmployeeId=actor,Action="TemplateVersionSaved",AfterJson=JsonSerializer.Serialize(new{Version=template.CurrentVersion})});
        await db.SaveChangesAsync(ct);
        var savedVersion=await db.WorkTaskTemplateVersions.SingleAsync(v=>v.TemplateId==template.Id && v.Version==template.CurrentVersion,ct);
        db.WorkTaskRepeatAudits.Add(new(){TemplateId=template.Id,BeforeTemplateVersionId=beforeVersionId,AfterTemplateVersionId=savedVersion.Id,ActorUserId=userId,ActorEmployeeId=actor,Action="TemplateVersionSaved",BeforeJson=before,AfterJson=WorkTaskRepeatAuditPolicy.Template(template,hash)});
        await db.SaveChangesAsync(ct);return template;
    }
    public async Task<WorkRecurringSchedule> LoadSchedule(int id,CancellationToken ct,bool tracking=true)
    {
        await Blueprints.Require("PersonalWorkTasks.View",ct);
        IQueryable<WorkRecurringSchedule> query=db.WorkRecurringSchedules.Include(s=>s.TemplateVersion).ThenInclude(v=>v.Template).Where(s=>s.Id==id && s.OwnerUserId==userId && s.OwnerEmployeeId==actor);
        var schedule=await (tracking?query:query.AsNoTracking()).SingleOrDefaultAsync(ct)??throw new UnauthorizedAccessException();
        await ScheduleBlueprint(schedule,ct,true);
        await Blueprints.Source(schedule.DestinationWorkspaceId,ct);
        return schedule;
    }
    public static WorkTaskSpawnModel SpawnModel(WorkRecurringSchedule s)=>new(){TemplateVersionId=s.TemplateVersionId,DestinationWorkspaceId=s.DestinationWorkspaceId,WorkGroupId=s.WorkGroupId,Privacy=s.Privacy,
        AssigneeEmployeeId=s.AssigneeEmployeeId,ReviewerEmployeeId=s.ReviewerEmployeeId,DeadlineOffsetMinutes=s.DeadlineOffsetMinutes,StartsAtLocal=s.StartsAtLocal,TimeZoneId=s.TimeZoneId};
    public static WorkRecurringSchedule From(WorkRecurringScheduleModel form)
    {
        if(form.StartDate.HasValue!=form.StartTime.HasValue)throw new RequestRuleException("Chọn đủ ngày bắt đầu và giờ khởi tạo.");
        if(form.StartDate.HasValue)form.StartsAtLocal=form.StartDate.Value.ToDateTime(form.StartTime!.Value);
        if(form.SelectedWeekdays.Length>7 || form.SelectedWeekdays.Any(d=>d is <0 or >6)||form.SelectedWeekdays.Distinct().Count()!=form.SelectedWeekdays.Length)throw new RequestRuleException("Ngày trong tuần không hợp lệ.");
        return new(){Name=form.Name.Trim(),TemplateVersionId=form.TemplateVersionId??0,DestinationWorkspaceId=form.DestinationWorkspaceId,WorkGroupId=form.WorkGroupId,Privacy=form.Privacy,
            AssigneeEmployeeId=form.AssigneeEmployeeId,ReviewerEmployeeId=form.ReviewerEmployeeId,DeadlineOffsetMinutes=form.DeadlineOffsetMinutes,StartsAtLocal=DateTime.SpecifyKind(form.StartsAtLocal,DateTimeKind.Unspecified),
            TimeZoneId=form.TimeZoneId,EndsAtLocal=form.EndsAtLocal,Frequency=form.Frequency,Interval=form.Interval,Weekdays=form.SelectedWeekdays.Aggregate(0,(mask,day)=>mask|(1<<day)),
            CatchUp=form.CatchUp,MissingDay=form.MissingDay,GraceMinutes=form.GraceMinutes,IsPaused=form.IsPaused};
    }
    public static string CadenceHash(WorkRecurringSchedule s)=>WorkTaskBlueprintPolicy.Hash(JsonSerializer.Serialize(new{s.TemplateVersionId,s.DestinationWorkspaceId,s.WorkGroupId,s.Privacy,s.AssigneeEmployeeId,s.ReviewerEmployeeId,s.DeadlineOffsetMinutes,
        s.Frequency,s.Interval,s.Weekdays,s.MissingDay,s.TimeZoneId,s.StartsAtLocal}));
    public async Task<(WorkRecurringSchedule Schedule,WorkTaskBlueprint Blueprint)> ValidateSchedule(WorkRecurringScheduleModel form,CancellationToken ct)
    {
        await Blueprints.Require("PersonalWorkTasks.Create",ct);
        if(form.TemplateVersionId is not >0 || form.SourceTaskId.HasValue || string.IsNullOrWhiteSpace(form.Name) || form.Name.Trim().Length>120)throw new RequestRuleException("Chọn phiên bản mẫu và tên lịch hợp lệ.");
        var (version,blueprint)=await Blueprints.Version(form.TemplateVersionId.Value,ct);
        if(form.SourceHash!=version.ContentHash)throw new DbUpdateConcurrencyException();
        var schedule=From(form);WorkRecurrencePolicy.Validate(schedule);
        var next=WorkRecurrencePolicy.Next(schedule,0)??throw new RequestRuleException("Không có mốc thực hiện hợp lệ trong khoảng lịch.");
        await Blueprints.Prepare(blueprint,form,next.ScheduledAtUtc,ct,true);
        return(schedule,blueprint);
    }
    public async Task<WorkRecurringSchedule> SaveSchedule(WorkRecurringScheduleModel form,CancellationToken ct)
    {
        if(form.RequestId==Guid.Empty)throw new RequestRuleException("Thiếu mã yêu cầu lịch.");
        var (candidate,_)=await ValidateSchedule(form,ct);
        var requestHash=WorkTaskBlueprintPolicy.Hash(JsonSerializer.Serialize(new{Cadence=CadenceHash(candidate),candidate.Name,candidate.EndsAtLocal,candidate.CatchUp,candidate.GraceMinutes,candidate.IsPaused}));
        WorkRecurringSchedule schedule;var hasOccurrences=false;string? before=null;long? beforeVersionId=null;
        if(form.Id.HasValue){
            schedule=await LoadSchedule(form.Id.Value,ct);
            if(schedule.BlueprintJson!=null)throw new RequestRuleException("Dùng modal quản lý định kỳ để sửa cấu hình độc lập.");
            if(schedule.IsArchived)throw new RequestRuleException("Khôi phục lịch trước khi chỉnh sửa.");
            if(form.RowVersion!=Convert.ToBase64String(schedule.RowVersion))throw new DbUpdateConcurrencyException();
            before=WorkTaskRepeatAuditPolicy.Schedule(schedule);beforeVersionId=schedule.TemplateVersionId;
            hasOccurrences=await db.WorkRecurringOccurrences.AnyAsync(o=>o.ScheduleId==schedule.Id,ct);
            if(hasOccurrences && CadenceHash(schedule)!=CadenceHash(candidate))throw new RequestRuleException("Lịch đã xử lý mốc. Giữ phiên bản mẫu/chu kỳ/đích hiện tại; tạo lịch mới để đổi các phần này.");
            if(!hasOccurrences){
                schedule.TemplateVersionId=candidate.TemplateVersionId;schedule.DestinationWorkspaceId=candidate.DestinationWorkspaceId;schedule.WorkGroupId=candidate.WorkGroupId;
                schedule.Privacy=candidate.Privacy;schedule.AssigneeEmployeeId=candidate.AssigneeEmployeeId;schedule.ReviewerEmployeeId=candidate.ReviewerEmployeeId;schedule.DeadlineOffsetMinutes=candidate.DeadlineOffsetMinutes;
                schedule.Frequency=candidate.Frequency;schedule.Interval=candidate.Interval;schedule.Weekdays=candidate.Weekdays;schedule.MissingDay=candidate.MissingDay;schedule.TimeZoneId=candidate.TimeZoneId;schedule.StartsAtLocal=candidate.StartsAtLocal;
            }
        }else{
            var previous=await db.WorkRecurringSchedules.SingleOrDefaultAsync(s=>s.OwnerUserId==userId && s.CreationKey==form.RequestId,ct);
            if(previous!=null){if(previous.RequestHash!=requestHash)throw new DbUpdateConcurrencyException();return await LoadSchedule(previous.Id,ct);}
            if(await db.WorkRecurringSchedules.CountAsync(s=>s.OwnerUserId==userId,ct)>=100)throw new RequestRuleException("Mỗi tài khoản lưu tối đa 100 lịch, gồm cả lịch đã lưu trữ.");
            schedule=candidate;schedule.OwnerUserId=userId;schedule.OwnerEmployeeId=actor;schedule.CreationKey=form.RequestId;db.WorkRecurringSchedules.Add(schedule);
        }
        schedule.Name=candidate.Name;schedule.EndsAtLocal=candidate.EndsAtLocal;schedule.CatchUp=candidate.CatchUp;schedule.GraceMinutes=candidate.GraceMinutes;schedule.IsPaused=candidate.IsPaused;
        var next=WorkRecurrencePolicy.Next(schedule,hasOccurrences?schedule.NextIndex:0);
        schedule.NextIndex=next?.Index??schedule.NextIndex;schedule.NextRunAtUtc=next?.ScheduledAtUtc;schedule.LastError=null;schedule.UpdatedAtUtc=DateTime.UtcNow;schedule.RequestHash=requestHash;
        db.WorkTaskHistories.Add(new(){WorkTaskId=(await Blueprints.Version(schedule.TemplateVersionId!.Value,ct)).Version.Template.SourceTaskId,ActorEmployeeId=actor,Action="RecurringScheduleSaved"});
        await db.SaveChangesAsync(ct);
        db.WorkTaskRepeatAudits.Add(new(){ScheduleId=schedule.Id,BeforeTemplateVersionId=beforeVersionId,AfterTemplateVersionId=schedule.TemplateVersionId,ActorUserId=userId,ActorEmployeeId=actor,Action="ScheduleSaved",BeforeJson=before,AfterJson=WorkTaskRepeatAuditPolicy.Schedule(schedule)});
        await db.SaveChangesAsync(ct);return schedule;
    }
    public async Task State(int id,string command,string rowVersion,CancellationToken ct,string? storageRoot=null,ICollection<string>? createdFiles=null)
    {
        var schedule=await LoadSchedule(id,ct);
        if(rowVersion!=Convert.ToBase64String(schedule.RowVersion))throw new DbUpdateConcurrencyException();
        var before=WorkTaskRepeatAuditPolicy.Schedule(schedule);
        switch(command){
            case "regenerate":
                if(schedule.IsArchived)throw new RequestRuleException("Cấu hình đã xóa.");
                await Blueprints.Require("PersonalWorkTasks.Create",ct);
                var actualUtc=DateTime.UtcNow;
                var zone=WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh");
                var today=TimeZoneInfo.ConvertTimeFromUtc(actualUtc,zone).Date;
                var dayStart=TimeZoneInfo.ConvertTimeToUtc(today,zone);var dayEnd=TimeZoneInfo.ConvertTimeToUtc(today.AddDays(1),zone);
                var occurrence=await db.WorkRecurringOccurrences.Where(o=>o.ScheduleId==schedule.Id && o.ScheduledAtUtc>=dayStart && o.ScheduledAtUtc<dayEnd && o.RootTaskId!=null).OrderByDescending(o=>o.ScheduledAtUtc).FirstOrDefaultAsync(ct)
                    ??throw new RequestRuleException("Không có kỳ đã sinh trong ngày hôm nay để sinh lại.");
                await GeneratePeriod(schedule,await ScheduleBlueprint(schedule,ct),new(occurrence.ThroughIndex,occurrence.ScheduledAtUtc),actualUtc,ct,storageRoot:storageRoot,createdFiles:createdFiles,regenerate:true);
                break;
            case "now":
                if(schedule.IsArchived || schedule.NextRunAtUtc==null)throw new RequestRuleException("Lịch đã kết thúc hoặc bị xóa.");
                await Blueprints.Require("PersonalWorkTasks.Create",ct);
                var nowBlueprint=await ScheduleBlueprint(schedule,ct);
                var slot=WorkRecurrencePolicy.Next(schedule,schedule.NextIndex)??throw new RequestRuleException("Không còn kỳ hợp lệ.");
                await GeneratePeriod(schedule,nowBlueprint,slot,DateTime.UtcNow,ct,storageRoot:storageRoot,createdFiles:createdFiles);
                var following=WorkRecurrencePolicy.Next(schedule,slot.Index+1);schedule.NextIndex=following?.Index??slot.Index+1;schedule.NextRunAtUtc=following?.ScheduledAtUtc;
                break;
            case "pause":schedule.IsPaused=true;break;
            case "stop":schedule.IsPaused=true;schedule.NextRunAtUtc=null;break;
            case "delete":schedule.IsArchived=true;schedule.IsPaused=true;schedule.NextRunAtUtc=null;break;
            case "resume":
                if(schedule.IsArchived || schedule.NextRunAtUtc==null)throw new RequestRuleException("Lịch đã kết thúc hoặc lưu trữ. Chỉnh lịch hoặc khôi phục trước khi tiếp tục.");
                await Blueprints.Require("PersonalWorkTasks.Create",ct);var blueprint=await ScheduleBlueprint(schedule,ct);
                await Blueprints.Prepare(blueprint,SpawnModel(schedule),schedule.NextRunAtUtc.Value,ct,true);schedule.IsPaused=false;schedule.LastError=null;break;
            case "archive":schedule.IsArchived=true;schedule.IsPaused=true;break;
            case "restore":schedule.IsArchived=false;schedule.IsPaused=true;break;
            default:throw new RequestRuleException("Thao tác lịch không hợp lệ.");
        }
        schedule.UpdatedAtUtc=DateTime.UtcNow;if(schedule.TemplateVersion!=null)db.WorkTaskHistories.Add(new(){WorkTaskId=schedule.TemplateVersion.Template.SourceTaskId,ActorEmployeeId=actor,Action="RecurringScheduleState",AfterJson=JsonSerializer.Serialize(new{schedule.Id,Command=command})});
        db.WorkTaskRepeatAudits.Add(new(){ScheduleId=schedule.Id,BeforeTemplateVersionId=schedule.TemplateVersionId,AfterTemplateVersionId=schedule.TemplateVersionId,ActorUserId=userId,ActorEmployeeId=actor,Action="Schedule:"+command,BeforeJson=before,AfterJson=WorkTaskRepeatAuditPolicy.Schedule(schedule)});
        await db.SaveChangesAsync(ct);
    }
}
