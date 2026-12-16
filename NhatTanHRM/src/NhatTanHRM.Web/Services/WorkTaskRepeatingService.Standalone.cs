using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;
public sealed partial class WorkTaskRepeatingService
{
    public const int MaxGeneratedTasks=200;
    public async Task<WorkTaskBlueprint> ScheduleBlueprint(WorkRecurringSchedule schedule,CancellationToken ct,bool allowArchived=false)
    {
        WorkTaskBlueprint blueprint;
        if(schedule.BlueprintJson!=null){
            blueprint=WorkTaskBlueprintPolicy.Read(schedule.BlueprintJson);
            if(!blueprint.Standalone || blueprint.SourceWorkspaceId!=schedule.DestinationWorkspaceId)throw new RequestRuleException("Định nghĩa lịch không khớp không gian.");
            await Blueprints.CheckRead(blueprint,ct);
        }else blueprint=(await Blueprints.Version(schedule.TemplateVersionId??throw new RequestRuleException("Thiếu định nghĩa công việc."),ct,allowArchived)).Blueprint;
        if(!schedule.IncludeChildren){blueprint.Nodes=blueprint.Nodes.Where(n=>n.ParentKey==null).ToList();blueprint.Dependencies.Clear();}
        return blueprint;
    }
    public static int? RelativeDeadline(decimal? value,string unit)
    {
        if(!value.HasValue)return null;
        var factor=unit switch{"days"=>1440m,"hours"=>60m,"minutes"=>1m,_=>throw new RequestRuleException("Đơn vị thời hạn không hợp lệ.")};
        if(value.Value<0 || value.Value>525600m/factor)throw new RequestRuleException("Thời hạn phải từ 0 đến 365 ngày.");
        return (int)decimal.Ceiling(value.Value*factor);
    }
    public static int ClockDeadline(TimeOnly start,TimeOnly? deadline)
    {
        if (!deadline.HasValue) throw new RequestRuleException("Chọn giờ hoàn thành công việc.");
        var minutes=(int)(deadline.Value.ToTimeSpan()-start.ToTimeSpan()).TotalMinutes;
        return minutes<0?minutes+1440:minutes;
    }
    public static (decimal? Value,string Unit) DeadlineDisplay(int? minutes) => !minutes.HasValue ? (null,"days")
        : minutes%1440==0 ? (minutes/1440m,"days") : minutes%60==0 ? (minutes/60m,"hours") : (minutes,"minutes");
    public async Task<(WorkRecurringSchedule Candidate,WorkTaskBlueprint Blueprint)> Draft(WorkRecurringDraftModel model,CancellationToken ct,WorkRecurringSchedule? previous=null)
    {
        await Blueprints.Require("PersonalWorkTasks.Create",ct);
        if(model.RequestId==Guid.Empty || string.IsNullOrWhiteSpace(model.Name) || model.Name.Length>120 || model.Description?.Length>10000 || model.NodesJson.Length>1048576 || !Enum.IsDefined(model.Privacy) || !Enum.IsDefined(model.Priority) || !Enum.IsDefined(model.ProgressMethod))throw new RequestRuleException("Thông tin công việc định kỳ không hợp lệ.");
        var source=await Blueprints.Source(model.WorkspaceId,ct);
        if(source!=null && (source.IsArchived || !WorkWorkspaceConfigurationPolicy.Allows(source,actor,"Create")))throw new UnauthorizedAccessException();
        if(source!=null)await Blueprints.Require("PersonalWorkTasks.SharedCreate",ct);
        var canReports=await Blueprints.Allowed("PersonalWorkTasks.ManageReportForms",ct) && (source==null || WorkWorkspaceConfigurationPolicy.Allows(source,actor,"ReportForm"));
        WorkTaskBlueprint? old=previous==null?null:await ScheduleBlueprint(previous,ct,true);
        List<WorkBlueprintNode> nodes;
        try{nodes=JsonSerializer.Deserialize<List<WorkBlueprintNode>>(model.NodesJson)??[];}catch(JsonException){throw new RequestRuleException("Cây công việc định kỳ không hợp lệ.");}
        if(nodes.Count>100)throw new RequestRuleException("Cây công việc tối đa 100 việc và 8 cấp.");
        if(nodes.Count(n=>n.ParentKey==null)>1)throw new RequestRuleException("Cây phải có đúng một công việc chính.");
        var root=nodes.SingleOrDefault(n=>n.ParentKey==null);
        if(root==null){if(nodes.Count>0)throw new RequestRuleException("Cây phải có đúng một công việc chính.");root=new(){Key=1};nodes.Add(root);}
        root.Title=model.Name.Trim();root.Description=model.Description?.Trim();root.AssigneeId=model.AssigneeEmployeeId;root.ReviewerId=model.ReviewerEmployeeId;root.Followers=model.Followers;
        root.Priority=model.Priority;root.ProgressMethod=model.ProgressMethod;root.Weight=1;root.StartOffsetMinutes=0;root.DueOffsetMinutes=model.DeadlineUnit=="clock"?ClockDeadline(model.StartTime,model.DeadlineTime):RelativeDeadline(model.DeadlineValue,model.DeadlineUnit);
        root.Checklists=(model.ChecklistText??"").Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).ToList();
        root.Rules=new(model.RequireAcceptance,model.RequiresReview,true,true,true,true,true);
        if(canReports){WorkTaskReportService.Validate(model.Fields);root.ReportSchemaJson=model.Fields.Count==0?(model.EditReportForm?null:old?.Nodes.Single(n=>n.ParentKey==null).ReportSchemaJson):JsonSerializer.Serialize(model.Fields);}
        else if(model.Fields.Count>0 || model.EditReportForm)throw new UnauthorizedAccessException();
        foreach(var node in nodes){
            node.SourceTaskId=node.Key;node.SourceVersion="";if(node==root || node.Privacy==0)node.Privacy=model.Privacy;
            node.OriginalAudience=node.Collaborators.Concat(node.Followers).Append(actor).Append(node.AssigneeId).Concat(node.ReviewerId.HasValue?[node.ReviewerId.Value]:[]).Distinct().ToArray();
            node.Rules=node.Rules with {Children=true,CancelReason=true};
            if(node.StartOffsetMinutes is <0 or >525600 || node.DueOffsetMinutes is <0 or >525600)throw new RequestRuleException("Thời hạn tương đối của công việc con không hợp lệ.");
            if(model.ApplyReportFormToChildren && canReports && !node.HasOwnReportForm)node.ReportSchemaJson=root.ReportSchemaJson;
            if(!canReports && node.ReportSchemaJson!=old?.Nodes.SingleOrDefault(n=>n.Key==node.Key)?.ReportSchemaJson)throw new UnauthorizedAccessException();
        }
        var blueprint=new WorkTaskBlueprint{Standalone=true,SourceWorkspaceId=model.WorkspaceId,Nodes=nodes,TemplateDocumentNodes=old?.TemplateDocumentNodes,RecurringDeadlineTime=model.DeadlineUnit=="clock"?model.DeadlineTime:null,
            RecurringTitleDate=WorkRecurringTitlePolicy.Settings(model.TitlePeriodUnit,model.TitlePeriodOffset,model.TitleDateFormat)};WorkTaskBlueprintPolicy.Validate(blueprint);
        if(model.Weekdays.Length>7 || model.Weekdays.Distinct().Count()!=model.Weekdays.Length || model.Weekdays.Any(d=>d is <0 or >6) || model.EndMode is not ("none" or "date" or "count"))throw new RequestRuleException("Ngày lặp hoặc điều kiện kết thúc không hợp lệ.");
        if(model.EndMode=="date" && model.EndDate==null || model.EndMode=="count" && model.MaxOccurrences is not (>=1 and <=10000))throw new RequestRuleException("Chọn ngày kết thúc hoặc số lần lặp hợp lệ.");
        if(model.CreationMode==WorkRecurringCreationMode.PreGenerate && model.EndMode=="none")throw new RequestRuleException("Tạo trước toàn bộ phải có ngày kết thúc hoặc số lần lặp.");
        var monthly=model.Frequency is WorkRepeatFrequency.Monthly or WorkRepeatFrequency.Quarterly;
        var candidate=new WorkRecurringSchedule{Name=model.Name.Trim(),OwnerEmployeeId=actor,OwnerUserId=userId,CreationKey=model.RequestId,BlueprintJson=WorkTaskBlueprintPolicy.Serialize(blueprint),TemplateVersionId=null,
            DestinationWorkspaceId=model.WorkspaceId,WorkGroupId=model.WorkGroupId,Privacy=model.Privacy,AssigneeEmployeeId=model.AssigneeEmployeeId,ReviewerEmployeeId=model.ReviewerEmployeeId,DeadlineOffsetMinutes=root.DueOffsetMinutes.HasValue?(int)root.DueOffsetMinutes.Value:null,
            CreationMode=model.CreationMode,IncludeChildren=model.IncludeChildren,SkipIfPreviousIncomplete=model.CreationMode==WorkRecurringCreationMode.Scheduled && model.SkipIfPreviousIncomplete,
            Frequency=model.Frequency,Interval=model.Interval,Weekdays=model.Weekdays.Aggregate(0,(mask,d)=>mask|(1<<d)),MonthDay=monthly && model.MonthDay!=0?model.MonthDay:null,UseMonthEnd=monthly && model.MonthDay==0,
            TimeZoneId="Asia/Ho_Chi_Minh",StartsAtLocal=model.StartDate.ToDateTime(model.StartTime),EndsAtLocal=model.EndMode=="date"?model.EndDate!.Value.ToDateTime(TimeOnly.MaxValue):null,MaxOccurrences=model.EndMode=="count"?model.MaxOccurrences:null,
            CatchUp=model.CatchUp,MissingDay=model.MissingDay,IsPaused=model.IsPaused};
        WorkRecurrencePolicy.Validate(candidate);
        var selected=Scope(blueprint,candidate.IncludeChildren);
        var next=WorkRecurrencePolicy.Next(candidate,0)??throw new RequestRuleException("Không có kỳ lặp hợp lệ trong cấu hình đã chọn.");
        await Blueprints.Prepare(selected,SpawnModel(candidate),next.ScheduledAtUtc,ct,true);
        return(candidate,blueprint);
    }
    private static WorkTaskBlueprint Scope(WorkTaskBlueprint blueprint,bool children)=>children?blueprint:new(){Standalone=blueprint.Standalone,SourceWorkspaceId=blueprint.SourceWorkspaceId,Nodes=blueprint.Nodes.Where(n=>n.ParentKey==null).ToList(),TemplateDocumentNodes=blueprint.TemplateDocumentNodes,RecurringTitleDate=blueprint.RecurringTitleDate,RecurringDeadlineTime=blueprint.RecurringDeadlineTime};
    public async Task<WorkRecurringPreview> Preview(WorkRecurringSchedule candidate,WorkTaskBlueprint blueprint,CancellationToken ct,int? existingId=null)
    {
        var nodeCount=candidate.IncludeChildren?blueprint.Nodes.Count:1;
        var slots=new List<WorkRepeatSlot>();var index=0;var all=candidate.CreationMode==WorkRecurringCreationMode.PreGenerate;
        while(true){var slot=WorkRecurrencePolicy.Next(candidate,index);if(slot==null)break;slots.Add(slot);index=slot.Index+1;if(!all && slots.Count>=10)break;if(all && slots.Count*nodeCount>MaxGeneratedTasks)throw new RequestRuleException($"Mỗi lần chỉ tạo trước tối đa {MaxGeneratedTasks} công việc, gồm công việc con. Hãy thu hẹp khoảng lặp.");}
        if(existingId.HasValue && all){var times=slots.Select(s=>s.ScheduledAtUtc).ToArray();var existing=await db.WorkRecurringOccurrences.Where(o=>o.ScheduleId==existingId && times.Contains(o.ScheduledAtUtc)).Select(o=>o.ScheduledAtUtc).ToListAsync(ct);slots.RemoveAll(s=>existing.Contains(s.ScheduledAtUtc));}
        return new(slots,nodeCount,checked(slots.Count*nodeCount),all);
    }
    public async Task<WorkRecurringSchedule> SaveDraft(WorkRecurringDraftModel model,CancellationToken ct,Func<WorkRecurringSchedule,CancellationToken,Task>? saveFiles=null,string? storageRoot=null,ICollection<string>? createdFiles=null)
    {
        WorkRecurringSchedule? previous=null;
        if(model.Id.HasValue){previous=await LoadSchedule(model.Id.Value,ct);if(previous.IsArchived)throw new RequestRuleException("Cấu hình đã xóa.");if(model.RowVersion!=Convert.ToBase64String(previous.RowVersion))throw new DbUpdateConcurrencyException();}
        var(candidate,blueprint)=await Draft(model,ct,previous);
        var requestHash=WorkTaskBlueprintPolicy.Hash(JsonSerializer.Serialize(new{candidate.Name,candidate.BlueprintJson,candidate.DestinationWorkspaceId,candidate.WorkGroupId,candidate.CreationMode,candidate.IncludeChildren,candidate.SkipIfPreviousIncomplete,candidate.Frequency,candidate.Interval,candidate.Weekdays,candidate.MonthDay,candidate.UseMonthEnd,candidate.StartsAtLocal,candidate.EndsAtLocal,candidate.MaxOccurrences,candidate.CatchUp,candidate.MissingDay,model.CreateFirstNow,Files=model.TemplateFiles.Select(f=>new{f.FileName,f.Length}),model.RemoveFileIds}));
        if(previous==null){
            var retry=await db.WorkRecurringSchedules.SingleOrDefaultAsync(s=>s.OwnerUserId==userId && s.CreationKey==model.RequestId,ct);
            if(retry!=null){if(retry.RequestHash!=requestHash)throw new DbUpdateConcurrencyException();return retry;}
            if(await db.WorkRecurringSchedules.CountAsync(s=>s.OwnerUserId==userId,ct)>=100)throw new RequestRuleException("Mỗi tài khoản tối đa 100 cấu hình định kỳ, gồm cấu hình đã xóa.");
        }
        var preview=await Preview(candidate,blueprint,ct,previous?.Id);
        if(candidate.CreationMode==WorkRecurringCreationMode.PreGenerate && (!model.ConfirmBulk || model.ConfirmedPeriods!=preview.Slots.Count || model.ConfirmedTasks!=preview.TotalTasks))throw new RequestRuleException("Xem trước và xác nhận số kỳ, số công việc trước khi tạo hàng loạt.");
        var before=previous==null?null:WorkTaskRepeatAuditPolicy.Schedule(previous);
        var schedule=previous??candidate;
        if(previous!=null){
            var immutable=new HashSet<string>{nameof(WorkRecurringSchedule.Id),nameof(WorkRecurringSchedule.OwnerUserId),nameof(WorkRecurringSchedule.OwnerEmployeeId),nameof(WorkRecurringSchedule.CreationKey),nameof(WorkRecurringSchedule.CreatedAtUtc),nameof(WorkRecurringSchedule.RowVersion)};
            foreach(var property in db.Entry(previous).Properties.Where(p=>!immutable.Contains(p.Metadata.Name)))property.CurrentValue=db.Entry(candidate).Property(property.Metadata.Name).CurrentValue;
        }else db.WorkRecurringSchedules.Add(schedule);
        schedule.RequestHash=requestHash;schedule.UpdatedAtUtc=DateTime.UtcNow;schedule.LastError=null;
        var next=WorkRecurrencePolicy.Next(schedule,0);
        if(previous!=null){
            var last=await db.WorkRecurringOccurrences.Where(o=>o.ScheduleId==schedule.Id).Select(o=>(DateTime?)o.ScheduledAtUtc).MaxAsync(ct);
            if(last.HasValue){var lastSlot=WorkRecurrencePolicy.Latest(schedule,last.Value,0);next=WorkRecurrencePolicy.Next(schedule,(lastSlot?.Index??-1)+1);while(next!=null && next.ScheduledAtUtc<=last.Value)next=WorkRecurrencePolicy.Next(schedule,next.Index+1);}
        }
        schedule.NextIndex=next?.Index??0;schedule.NextRunAtUtc=next?.ScheduledAtUtc;
        await db.SaveChangesAsync(ct);
        if(saveFiles!=null)await saveFiles(schedule,ct);
        if(schedule.CreationMode==WorkRecurringCreationMode.PreGenerate){
            foreach(var slot in preview.Slots)await GeneratePeriod(schedule,Scope(blueprint,schedule.IncludeChildren),slot,DateTime.UtcNow,ct,storageRoot:storageRoot,createdFiles:createdFiles);
            schedule.NextRunAtUtc=null;
        }else if(model.CreateFirstNow && next!=null){await GeneratePeriod(schedule,Scope(blueprint,schedule.IncludeChildren),next,DateTime.UtcNow,ct,storageRoot:storageRoot,createdFiles:createdFiles);var following=WorkRecurrencePolicy.Next(schedule,next.Index+1);schedule.NextIndex=following?.Index??next.Index+1;schedule.NextRunAtUtc=following?.ScheduledAtUtc;}
        db.WorkTaskRepeatAudits.Add(new(){ScheduleId=schedule.Id,ActorUserId=userId,ActorEmployeeId=actor,Action="ScheduleSaved",BeforeJson=before,AfterJson=WorkTaskRepeatAuditPolicy.Schedule(schedule)});
        await db.SaveChangesAsync(ct);return schedule;
    }
    public static void ValidateRegeneration(WorkRecurringOccurrence occurrence,WorkTask? previous,DateTime actualUtc)
    {
        var zone=WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh");
        if(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(occurrence.ScheduledAtUtc,DateTimeKind.Utc),zone).Date!=TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(actualUtc,DateTimeKind.Utc),zone).Date)
            throw new RequestRuleException("Chỉ sinh lại kỳ trong ngày hôm nay theo giờ Việt Nam; không sinh lại ngày đã qua hoặc ngày tương lai.");
        if(previous==null || occurrence.RootTaskId!=previous.Id || !previous.IsArchived && previous.Status!=WorkTaskStatus.Cancelled)
            throw new RequestRuleException("Công việc của kỳ này vẫn còn. Chỉ sinh lại khi công việc cũ đã xóa hoặc hủy.");
    }
    public async Task<int?> GeneratePeriod(WorkRecurringSchedule schedule,WorkTaskBlueprint blueprint,WorkRepeatSlot slot,DateTime actualUtc,CancellationToken ct,int? fromIndex=null,bool skip=false,string? storageRoot=null,ICollection<string>? createdFiles=null,bool regenerate=false)
    {
        if(db.Database.CurrentTransaction==null)throw new InvalidOperationException("Sinh công việc định kỳ phải nằm trong transaction.");
        var existing=await db.WorkRecurringOccurrences.SingleOrDefaultAsync(o=>o.ScheduleId==schedule.Id && o.ScheduledAtUtc==slot.ScheduledAtUtc,ct);
        var previousRoot=existing?.RootTaskId;
        if(regenerate){
            if(existing==null)throw new RequestRuleException("Chưa có công việc đã sinh cho kỳ hôm nay.");
            var previous=await db.WorkTasks.SingleOrDefaultAsync(t=>t.Id==existing.RootTaskId && t.RecurringScheduleId==schedule.Id,ct);
            ValidateRegeneration(existing,previous,actualUtc);
            var descendants=WorkTaskTreeQuery.Descendants(db.WorkTasks,previous!.Id,8);
            if(await db.WorkTasks.AnyAsync(t=>descendants.Contains(t.Id) && !t.IsArchived && t.Status!=WorkTaskStatus.Cancelled,ct))
                throw new RequestRuleException("Còn công việc con của kỳ cũ chưa xóa hoặc hủy. Chưa thể sinh lại cả cây.");
        }else if(existing!=null)return existing.RootTaskId;
        var spawn=SpawnModel(schedule);
        if(blueprint.RecurringDeadlineTime.HasValue)spawn.DeadlineOffsetMinutes=ClockDeadline(TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(slot.ScheduledAtUtc,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"))),blueprint.RecurringDeadlineTime);
        var plan=await Blueprints.Prepare(blueprint,spawn,slot.ScheduledAtUtc,ct,true);
        if(schedule.SkipIfPreviousIncomplete && !skip && !regenerate){var previous=await db.WorkRecurringOccurrences.Where(o=>o.ScheduleId==schedule.Id && o.RootTaskId!=null && o.ScheduledAtUtc<slot.ScheduledAtUtc).OrderByDescending(o=>o.ScheduledAtUtc).Select(o=>o.RootTask!.Status).FirstOrDefaultAsync(ct);if(await db.WorkRecurringOccurrences.AnyAsync(o=>o.ScheduleId==schedule.Id && o.RootTaskId!=null && o.ScheduledAtUtc<slot.ScheduledAtUtc,ct) && previous is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled))skip=true;}
        var files=await db.WorkRecurringTemplateFiles.Where(f=>f.ScheduleId==schedule.Id && !f.IsArchived).ToListAsync(ct);
        files=files.Where(f=>blueprint.TemplateDocumentNodes==null || !blueprint.TemplateDocumentNodes.TryGetValue(f.StoredName,out var key) || blueprint.Nodes.Any(n=>n.Key==key)).ToList();
        if(files.Count>0 && (storageRoot==null || files.Any(f=>!File.Exists(WorkCollaborationPolicy.FilePath(storageRoot,f.StoredName)))))throw new RequestRuleException("Thiếu tài liệu mẫu. Công việc chưa được sinh.");
        if(!skip){
            plan.Root.Title=WorkRecurringTitlePolicy.Title(plan.Root.Title,slot.ScheduledAtUtc,schedule.TimeZoneId,blueprint.RecurringTitleDate);
            var anchor=TimeZoneInfo.ConvertTimeFromUtc(slot.ScheduledAtUtc,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"));
            foreach(var task in plan.Tasks){task.RecurringScheduleId=schedule.Id;task.RecurringPeriodUtc=slot.ScheduledAtUtc;task.StartAt??=anchor;if(task.DueAt<task.StartAt)throw new RequestRuleException("Hạn xử lý không được trước ngày bắt đầu kỳ.");}
            WorkReportSourcePolicy.ValidateTree(blueprint);
            await Blueprints.Persist(plan,$"schedule:{schedule.Id}:{slot.ScheduledAtUtc.Ticks}"+(regenerate?$":regenerate:{previousRoot}":""),schedule.TemplateVersionId,ct,true);
            WorkReportSourcePolicy.Map(blueprint,plan);
            foreach(var file in files){
                var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(file.StoredName);
                var path=WorkCollaborationPolicy.FilePath(storageRoot!,stored);
                createdFiles?.Add(path);
                File.Copy(WorkCollaborationPolicy.FilePath(storageRoot!,file.StoredName),path,false);
                var nodeKey=blueprint.TemplateDocumentNodes?.GetValueOrDefault(file.StoredName)??0;
                var taskId=nodeKey==0?plan.Root.Id:plan.Tasks[blueprint.Nodes.FindIndex(n=>n.Key==nodeKey)].Id;
                db.WorkTaskAttachments.Add(new(){WorkTaskId=taskId,UploadedByEmployeeId=actor,OriginalName=file.OriginalName,StoredName=stored,ContentType=WorkCollaborationPolicy.Mime(file.OriginalName),Size=file.Size});
            }
        }
        var occurrence=existing??new WorkRecurringOccurrence{ScheduleId=schedule.Id,ScheduledAtUtc=slot.ScheduledAtUtc,FromIndex=fromIndex??slot.Index,ThroughIndex=slot.Index};
        occurrence.Status=skip?WorkOccurrenceStatus.Skipped:WorkOccurrenceStatus.Created;occurrence.RootTaskId=skip?null:plan.Root.Id;occurrence.ProcessedAtUtc=actualUtc;occurrence.TemplateVersionId=schedule.TemplateVersionId;occurrence.DocumentIdsJson=JsonSerializer.Serialize(files.Select(f=>f.Id));occurrence.PolicyJson=WorkTaskRepeatAuditPolicy.Schedule(schedule);
        if(existing==null)db.WorkRecurringOccurrences.Add(occurrence);
        db.WorkTaskRepeatAudits.Add(new(){ScheduleId=schedule.Id,ActorUserId=userId,ActorEmployeeId=actor,Action=regenerate?"OccurrenceRegenerated":skip?"OccurrenceSkipped":"OccurrenceCreated",BeforeJson=regenerate?JsonSerializer.Serialize(new{RootTaskId=previousRoot}):null,AfterJson=JsonSerializer.Serialize(new{ExpectedAtUtc=slot.ScheduledAtUtc,ActualAtUtc=actualUtc,RootTaskId=skip?(int?)null:plan.Root.Id}),CreatedAtUtc=actualUtc});
        await db.SaveChangesAsync(ct);return skip?null:plan.Root.Id;
    }
}
