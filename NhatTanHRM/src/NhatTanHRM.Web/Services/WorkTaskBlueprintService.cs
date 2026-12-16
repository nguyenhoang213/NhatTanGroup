using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed record WorkBlueprintPlan(WorkTask Root,IReadOnlyList<WorkTask> Tasks,
    IReadOnlyList<WorkTaskLabel> Labels,IReadOnlyList<WorkTaskFieldValue> Values,IReadOnlyList<WorkTaskDependency> Dependencies,IReadOnlyDictionary<int,WorkTask>? NodeTasks=null);

public sealed class WorkTaskBlueprintService(ApplicationDbContext db,PermissionService permissions,string userId,int actor)
{
    private WorkTaskEditor Editor=>new(db,permissions,actor,Allowed,userId);
    public async Task<bool> Allowed(string code,CancellationToken ct)
    {
        var person=await db.Users.AsNoTracking().Where(u=>u.Id==userId && u.EmployeeID==actor && u.isActive && u.Employee!=null && u.Employee.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow))
            .Select(u=>new{u.Employee!.BranchID,u.Employee.DepartmentID}).SingleOrDefaultAsync(ct);
        return person!=null && await permissions.AllowsAsync(userId,code,new(actor,person.BranchID,person.DepartmentID),ct);
    }
    public async Task Require(string code,CancellationToken ct){if(!await Allowed(code,ct))throw new UnauthorizedAccessException();}
    public async Task<WorkWorkspace?> Source(int? workspaceId,CancellationToken ct)
    {
        if(workspaceId==null)return null;
        await Require("PersonalWorkTasks.SharedView",ct);
        return await WorkWorkspaceAccess.Memberships(db,actor).Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==workspaceId,ct)??throw new UnauthorizedAccessException();
    }
    public async Task CheckRead(WorkTaskBlueprint blueprint,CancellationToken ct)
    {
        await Require("PersonalWorkTasks.View",ct);var workspace=await Source(blueprint.SourceWorkspaceId,ct);
        if(!WorkTaskBlueprintPolicy.CanRead(blueprint,actor,workspace))throw new UnauthorizedAccessException();
        if(blueprint.Standalone)return;
        var ids=blueprint.Nodes.Select(n=>n.SourceTaskId).ToArray();
        if(await WorkWorkspaceAccess.Readable(db,actor).CountAsync(t=>ids.Contains(t.Id) && t.WorkspaceId==blueprint.SourceWorkspaceId,ct)!=ids.Length)throw new UnauthorizedAccessException();
    }
    private IQueryable<WorkTask> CaptureQuery()=>db.WorkTasks.AsNoTracking().AsSplitQuery().Include(t=>t.Participants).Include(t=>t.ReportSchema).Include(t=>t.Checklists.Where(c=>!c.IsArchived));
    public async Task<WorkTaskBlueprint> Capture(int sourceTaskId,CancellationToken ct,bool includeChildren=true)
    {
        await Require("PersonalWorkTasks.View",ct);await Require("PersonalWorkTasks.Create",ct);
        var root=await CaptureQuery().Where(WorkWorkspaceAccess.ReadPredicate(actor)).SingleOrDefaultAsync(t=>t.Id==sourceTaskId,ct)??throw new UnauthorizedAccessException();
        await Source(root.WorkspaceId,ct);
        var source = db.WorkTasks.Where(t => !t.IsArchived);
        var descendantIds = WorkTaskTreeQuery.Descendants(source, root.Id, 8);
        var children = includeChildren ? await CaptureQuery().Where(t => descendantIds.Contains(t.Id)).OrderBy(t => t.Id).Take(100).ToListAsync(ct) : [];
        var childIds = children.Select(t => t.Id).ToArray();
        if (children.Any(t => t.WorkspaceId != root.WorkspaceId) ||
            await WorkWorkspaceAccess.Readable(db, actor).CountAsync(t => childIds.Contains(t.Id), ct) != childIds.Length)
            throw new RequestRuleException("Cây nguồn vượt 8 cấp/100 việc hoặc có công việc con ngoài phạm vi được phép sao chép.");
        var tasks = WorkTaskTreePolicy.BreadthFirst(root, new[] {root}.Concat(children).ToArray(), 100);
        if(tasks.Any(t=>t.WorkProjectId.HasValue))throw new RequestRuleException("Công việc dự án cũ cần phương án chuyển đổi riêng trước khi lập mẫu.");
        var nodeIds=tasks.Select(t=>t.Id).ToArray();
        if(await db.WorkTaskDependencies.AnyAsync(d=>nodeIds.Contains(d.SuccessorId) && !nodeIds.Contains(d.PredecessorId),ct))
            throw new RequestRuleException("Cây nguồn còn phụ thuộc bên ngoài. Cần xử lý phụ thuộc trước; không tự bỏ quan hệ khi sao chép.");
        var values=await db.WorkTaskFieldValues.AsNoTracking().Include(v=>v.Field).Where(v=>nodeIds.Contains(v.WorkTaskId)).ToListAsync(ct);
        var labels=await db.WorkTaskLabels.AsNoTracking().Where(l=>nodeIds.Contains(l.WorkTaskId)).ToListAsync(ct);
        var edges=await db.WorkTaskDependencies.AsNoTracking().Where(d=>nodeIds.Contains(d.PredecessorId) && nodeIds.Contains(d.SuccessorId)).ToListAsync(ct);
        var keys=tasks.Select((t,i)=>(t.Id,Key:i+1)).ToDictionary(p=>p.Id,p=>p.Key);var anchor=root.StartAt??root.DueAt??root.CreatedAtUtc;
        var blueprint=new WorkTaskBlueprint{SourceWorkspaceId=root.WorkspaceId};
        foreach(var task in tasks){blueprint.Nodes.Add(new(){Key=keys[task.Id],ParentKey=task.Id==root.Id?null:keys[task.ParentTaskId!.Value],SourceTaskId=task.Id,SourceVersion=Convert.ToBase64String(task.RowVersion),
            Title=task.Title,Description=task.Description,ReportSchemaJson=task.ReportSchema?.SchemaJson,AssigneeId=task.AssignedToEmployeeId,ReviewerId=task.ReviewerEmployeeId,Priority=task.Priority,
            Privacy=WorkWorkspaceConfigurationPolicy.EffectivePrivacy(task),OriginalAudience=WorkTaskEditingPolicy.Related(task),ProgressMethod=task.ProgressMethod,Weight=task.Weight,
            StartOffsetMinutes=task.StartAt.HasValue?(task.StartAt.Value-anchor).TotalMinutes:null,DueOffsetMinutes=task.DueAt.HasValue?(task.DueAt.Value-anchor).TotalMinutes:null,
            Rules=WorkTaskWorkflowPolicy.Rules(task),RequiredFieldIds=task.RequiredFieldIdsJson==null?[]:JsonSerializer.Deserialize<int[]>(task.RequiredFieldIdsJson)??[],
            Checklists=task.Checklists.OrderBy(c=>c.SortOrder).ThenBy(c=>c.Id).Select(c=>c.Content).ToList(),
            Collaborators=task.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Collaborator).Select(p=>p.EmployeeId).Order().ToArray(),Followers=task.Participants.Where(p=>p.Role==WorkTaskParticipantRole.Follower).Select(p=>p.EmployeeId).Order().ToArray(),
            LabelIds=labels.Where(l=>l.WorkTaskId==task.Id).Select(l=>l.LabelId).Order().ToArray(),Fields=values.Where(v=>v.WorkTaskId==task.Id).OrderBy(v=>v.FieldId).Select(v=>new WorkBlueprintField(v.FieldId,v.Field.Type,WorkTaskMetadataPolicy.Raw(v,v.Field.Type),v.FieldVersion)).ToList()});}
        blueprint.Dependencies=edges.OrderBy(e=>e.PredecessorId).ThenBy(e=>e.SuccessorId).Select(e=>new WorkBlueprintDependency(keys[e.PredecessorId],keys[e.SuccessorId])).ToList();
        WorkTaskBlueprintPolicy.Validate(blueprint);return blueprint;
    }
    public async Task<(WorkTaskTemplateVersion Version,WorkTaskBlueprint Blueprint)> Version(long id,CancellationToken ct,bool allowArchived=false)
    {
        await Require("PersonalWorkTasks.View",ct);
        var version=await db.WorkTaskTemplateVersions.AsNoTracking().Include(v=>v.Template).SingleOrDefaultAsync(v=>v.Id==id && (allowArchived || !v.Template.IsArchived),ct)??throw new UnauthorizedAccessException();
        if(WorkTaskBlueprintPolicy.Hash(version.BlueprintJson)!=version.ContentHash)throw new RequestRuleException("Nội dung phiên bản mẫu không khớp dấu kiểm.");
        var blueprint=WorkTaskBlueprintPolicy.Read(version.BlueprintJson);await CheckRead(blueprint,ct);
        if(version.Template.WorkspaceId!=blueprint.SourceWorkspaceId || version.Template.SourceTaskId!=blueprint.Nodes.Single(n=>n.ParentKey==null).SourceTaskId)throw new UnauthorizedAccessException();
        return(version,blueprint);
    }
    public async Task<WorkBlueprintPlan> Prepare(WorkTaskBlueprint blueprint,WorkTaskSpawnModel form,DateTime scheduledUtc,CancellationToken ct,bool ignoreWorkspacePrivacy=false)
    {
        await Require("PersonalWorkTasks.Create",ct);await CheckRead(blueprint,ct);
        var sourceKeys=blueprint.Nodes.ToDictionary(n=>n.SourceTaskId,n=>n.Key);
        foreach(var node in blueprint.Nodes.Where(n=>n.ReportSchemaJson!=null)){
            var fields=WorkTaskReportService.Read(node.ReportSchemaJson!);
            foreach(var field in fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate && f.SourceTaskIds.Length>0)){
                if(field.SourceTaskIds.Any(id=>!sourceKeys.ContainsKey(id)))throw new RequestRuleException("Nguồn tổng hợp nằm ngoài cây được sao chép.");
                field.SourceNodeKeys=field.SourceTaskIds.Select(id=>sourceKeys[id]).ToArray();field.SourceTaskIds=[];
            }
            node.ReportSchemaJson=JsonSerializer.Serialize(fields);
        }
        WorkReportSourcePolicy.ValidateTree(blueprint);
        if(blueprint.SourceWorkspaceId.HasValue && (await Source(blueprint.SourceWorkspaceId,ct))!.IsArchived)throw new RequestRuleException("Không gian nguồn đã lưu trữ. Khôi phục nguồn trước khi tạo việc từ mẫu.");
        if(!Enum.IsDefined(form.Privacy) || form.DeadlineOffsetMinutes is <0 or >525600)throw new RequestRuleException("Mức riêng tư hoặc deadline không hợp lệ.");
        WorkTaskBlueprintPolicy.Destination(blueprint,form.DestinationWorkspaceId);
        var destination=await Source(form.DestinationWorkspaceId,ct);
        if(destination!=null){await Require("PersonalWorkTasks.SharedCreate",ct);if(!WorkWorkspaceConfigurationPolicy.Allows(destination,actor,"Create"))throw new UnauthorizedAccessException();}
        if(form.WorkGroupId.HasValue && (destination==null || !await db.WorkGroups.AnyAsync(g=>g.Id==form.WorkGroupId && g.WorkspaceId==destination.Id && !g.IsArchived,ct)))throw new RequestRuleException("Nhóm đích không còn hoạt động trong không gian đã chọn.");
        var catalog=destination==null?new WorkMetadataCatalog():await WorkTaskMetadataService.Catalog(db,destination.Id,ct);
        // Existing task forms use Vietnamese wall-clock dates. Scheduling instants remain UTC independently.
        var anchor=TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(scheduledUtc,DateTimeKind.Utc),WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"));
        var byKey=new Dictionary<int,WorkTask>();var labels=new List<WorkTaskLabel>();var values=new List<WorkTaskFieldValue>();
        foreach(var node in blueprint.Nodes){
            var task=WorkTaskBlueprintPolicy.Reset(node,actor,anchor,destination,form.Privacy,form.AssigneeEmployeeId,form.ReviewerEmployeeId,form.DeadlineOffsetMinutes,ignoreWorkspacePrivacy || blueprint.Standalone);
            if(task.ReportSchema!=null){var fields=WorkTaskReportService.Read(task.ReportSchema.SchemaJson);foreach(var field in fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate))field.SourceNodeKeys=WorkReportSourcePolicy.Sources(blueprint,node,field).Select(n=>n.Key).ToArray();task.ReportSchema.SchemaJson=JsonSerializer.Serialize(fields);}
            if(node.ParentKey==null && !string.IsNullOrWhiteSpace(form.Title)) {
                if(form.Title.Trim().Length>250)throw new RequestRuleException("Tên công việc tối đa 250 ký tự.");
                task.Title=form.Title.Trim();
            }
            task.WorkGroupId=form.WorkGroupId;
            var person=await db.Employees.AsNoTracking().Where(e=>e.EmployeeID==task.AssignedToEmployeeId && e.isActive).Select(e=>new{e.BranchID,e.DepartmentID}).SingleOrDefaultAsync(ct)??throw new RequestRuleException("Người phụ trách không còn hoạt động.");
            task.BranchId=person.BranchID;task.DepartmentId=person.DepartmentID;
            await Editor.ValidatePeople(task,destination,null,ct,true);await Editor.ValidateReviewer(task,ct);
            var required=node.RequiredFieldIds.Concat(catalog.Fields.Where(f=>!f.IsArchived && f.IsRequired).Select(f=>f.Id)).Distinct().Order().ToArray();
            task.RequiredFieldIdsJson=destination==null?null:JsonSerializer.Serialize(required);
            foreach(var id in node.LabelIds){if(!catalog.Labels.Any(l=>l.Id==id && !l.IsArchived))throw new RequestRuleException("Có nhãn đã lưu trữ hoặc không còn thuộc nguồn. Cập nhật mẫu trước khi tạo việc.");labels.Add(new(){Task=task,LabelId=id});}
            foreach(var id in required)if(!catalog.Fields.Any(f=>f.Id==id && !f.IsArchived))throw new RequestRuleException("Có trường bắt buộc trong mẫu đã nghỉ dùng. Cập nhật phiên bản mẫu trước khi tạo việc.");
            foreach(var definition in catalog.Fields.Where(f=>!f.IsArchived || node.Fields.Any(v=>v.Id==f.Id))){
                var captured=node.Fields.SingleOrDefault(v=>v.Id==definition.Id);
                if(captured!=null && (definition.IsArchived || definition.Type!=captured.Type))throw new RequestRuleException("Có trường trong mẫu đã đổi hoặc nghỉ dùng. Không tự chuyển giá trị.");
                var raw=captured?.Value??definition.DefaultValue;if(raw==null)continue;
                var value=WorkTaskMetadataPolicy.Parse(definition,raw);value.Task=task;await WorkTaskMetadataService.EmployeeValue(db,task,value,ct);values.Add(value);
            }
            if(node.Fields.Any(f=>!catalog.Fields.Any(d=>d.Id==f.Id)))throw new RequestRuleException("Không còn định nghĩa trường của mẫu trong nguồn đích.");
            byKey.Add(node.Key,task);
        }
        foreach(var node in blueprint.Nodes.Where(n=>n.ParentKey.HasValue)){
            var task=byKey[node.Key];var parent=byKey[node.ParentKey!.Value];task.ParentTask=parent;
            if(parent.ProgressMethod is WorkTaskProgressMethod.ChildrenAverage or WorkTaskProgressMethod.WeightedChildren && !WorkTaskEditingPolicy.SafeAggregate(parent,task))throw new RequestRuleException("Phạm vi riêng tư của việc con không phù hợp với cách tổng hợp tiến độ.");
        }
        var dependencies=blueprint.Dependencies.Select(d=>new WorkTaskDependency{Predecessor=byKey[d.PredecessorKey],Successor=byKey[d.SuccessorKey]}).ToList();
        return new(byKey[blueprint.Nodes.Single(n=>n.ParentKey==null).Key],byKey.Values.ToList(),labels,values,dependencies,byKey);
    }
    public async Task Persist(WorkBlueprintPlan plan,string identity,long? versionId,CancellationToken ct,bool deferNotices=false)
    {
        if(db.Database.CurrentTransaction==null)throw new InvalidOperationException("Tạo cây từ mẫu phải nằm trong transaction của module công việc.");
        foreach(var (task,index) in plan.Tasks.Select((task,index)=>(task,index))){
            task.Code="CV-"+WorkTaskBlueprintPolicy.Hash(identity+":"+index)[..32];
            db.WorkTasks.Add(task);Editor.History(task,"CreatedFromBlueprint",null,new{TemplateVersionId=versionId,task.Title,task.AssignedToEmployeeId,task.DueAt});
        }
        db.WorkTaskLabels.AddRange(plan.Labels);db.WorkTaskFieldValues.AddRange(plan.Values);db.WorkTaskDependencies.AddRange(plan.Dependencies);
        await db.SaveChangesAsync(ct);
        if(plan.NodeTasks!=null)foreach(var task in plan.NodeTasks.Values.Where(t=>t.ReportSchema!=null)){
            var fields=WorkTaskReportService.Read(task.ReportSchema!.SchemaJson);
            foreach(var field in fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate))field.SourceTaskIds=field.SourceNodeKeys.Select(key=>plan.NodeTasks[key].Id).ToArray();
            task.ReportSchema.SchemaJson=JsonSerializer.Serialize(fields);
        }
        foreach(var task in plan.Tasks)if(task.AssignedToEmployeeId!=actor)
            if(deferNotices && task.StartAt.HasValue && WorkRecurrencePolicy.Utc(task.StartAt.Value,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh")) is DateTime start && start>DateTime.UtcNow)task.AssignmentNoticeDueAtUtc=start;
            else await WorkTaskNotices.Emit(db,permissions,task,[task.AssignedToEmployeeId],WorkNoticeKind.Assigned,"WorkTask.Assigned:"+task.Id,"Bạn được giao công việc",ct);
        await db.SaveChangesAsync(ct);
    }
    public static string RequestHash(WorkTaskSpawnModel form)
    {
        var original = WorkTaskBlueprintPolicy.Hash(JsonSerializer.Serialize(string.IsNullOrWhiteSpace(form.Title) && form.IncludeChildren?(object)new{form.SourceTaskId,form.TemplateVersionId,form.SourceHash,form.DestinationWorkspaceId,form.WorkGroupId,form.Privacy,form.AssigneeEmployeeId,form.ReviewerEmployeeId,form.DeadlineOffsetMinutes,form.StartsAtLocal,form.TimeZoneId}:new{form.Title,form.IncludeChildren,form.SourceTaskId,form.TemplateVersionId,form.SourceHash,form.DestinationWorkspaceId,form.WorkGroupId,form.Privacy,form.AssigneeEmployeeId,form.ReviewerEmployeeId,form.DeadlineOffsetMinutes,form.StartsAtLocal,form.TimeZoneId}));
        return string.IsNullOrWhiteSpace(form.DraftTreeJson) && !form.PersonalGroupId.HasValue ? original
            : WorkTaskBlueprintPolicy.Hash(JsonSerializer.Serialize(new { Original = original, form.DraftTreeJson, form.PersonalGroupId }));
    }
    public async Task<WorkTask> Spawn(WorkTaskSpawnModel form,CancellationToken ct)
    {
        await Require("PersonalWorkTasks.Create",ct);if(form.RequestId==Guid.Empty || form.SourceTaskId.HasValue==form.TemplateVersionId.HasValue)throw new RequestRuleException("Chọn đúng một nguồn và mã yêu cầu tạo việc hợp lệ.");
        var hash=RequestHash(form);var previous=await db.WorkTaskSpawns.AsNoTracking().SingleOrDefaultAsync(s=>s.RequestId==form.RequestId,ct);
        if(previous!=null){
            if(previous.CreatedByUserId!=userId)throw new UnauthorizedAccessException();
            if(previous.RequestHash!=hash)throw new DbUpdateConcurrencyException("Mã yêu cầu đã được dùng cho dữ liệu khác.");
            return await WorkWorkspaceAccess.Readable(db,actor).SingleOrDefaultAsync(t=>t.Id==previous.RootTaskId,ct)??throw new UnauthorizedAccessException();
        }
        var blueprint=form.TemplateVersionId.HasValue?(await Version(form.TemplateVersionId.Value,ct)).Blueprint:await Capture(form.SourceTaskId!.Value,ct,form.IncludeChildren);
        if(form.SourceHash!=WorkTaskBlueprintPolicy.Hash(WorkTaskBlueprintPolicy.Serialize(blueprint)))throw new DbUpdateConcurrencyException();
        if(!string.IsNullOrWhiteSpace(form.DraftTreeJson))blueprint=WorkTaskCopyEditorPolicy.Apply(blueprint,form.DraftTreeJson);
        if(form.PersonalGroupId is int personalGroup && (form.DestinationWorkspaceId.HasValue || !await db.WorkPersonalGroups.AnyAsync(g=>g.Id==personalGroup && g.EmployeeId==actor && !g.IsArchived,ct)))
            throw new UnauthorizedAccessException();
        var instant=WorkRecurrencePolicy.Utc(form.StartsAtLocal,WorkRecurrencePolicy.Zone(form.TimeZoneId))??throw new RequestRuleException("Giờ bắt đầu không tồn tại trong múi giờ đã chọn.");
        var plan=await Prepare(blueprint,form,instant,ct);
        await Persist(plan,"request:"+form.RequestId,form.TemplateVersionId,ct);
        if(form.PersonalGroupId is int groupId)db.WorkPersonalGroupTasks.AddRange(plan.Tasks.Select(task=>new WorkPersonalGroupTask{WorkPersonalGroupId=groupId,WorkTaskId=task.Id}));
        db.WorkTaskSpawns.Add(new(){RequestId=form.RequestId,CreatedByUserId=userId,RequestHash=hash,RootTaskId=plan.Root.Id,TemplateVersionId=form.TemplateVersionId});
        await db.SaveChangesAsync(ct);return plan.Root;
    }
}
