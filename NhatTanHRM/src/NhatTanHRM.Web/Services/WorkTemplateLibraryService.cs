using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
namespace NhatTanHRM.Services;

public sealed class WorkTemplateLibraryService(ApplicationDbContext db,PermissionService permissions,string userId,int actor)
{
    private WorkTaskBlueprintService Trees=>new(db,permissions,userId,actor);
    public Task Require(string action,CancellationToken ct)=>Trees.Require("PersonalWorkTasks."+action+"Templates",ct);
    public Task<bool> Allowed(string action,CancellationToken ct)=>Trees.Allowed("PersonalWorkTasks."+action+"Templates",ct);
    public IQueryable<WorkLibraryTemplate> Visible()=>db.WorkLibraryTemplates.Where(t=>!t.IsDeleted &&
        (t.Scope==WorkLibraryScope.Personal && t.OwnerUserId==userId && t.OwnerEmployeeId==actor || t.Scope==WorkLibraryScope.System ||
        t.Scope==WorkLibraryScope.Workspace && WorkWorkspaceAccess.Memberships(db,actor).Any(w=>w.Id==t.WorkspaceId)));
    public async Task<WorkLibraryTemplate> Load(int id,string action,CancellationToken ct,bool archived=false)
    {
        await Require(action,ct);
        var entry=await Visible().SingleOrDefaultAsync(t=>t.Id==id,ct)??throw new UnauthorizedAccessException();
        if(entry.IsArchived && !archived)throw new RequestRuleException("Mẫu đã lưu trữ. Khôi phục trước khi sử dụng.");
        if(entry.Scope==WorkLibraryScope.Workspace)await Trees.Require("PersonalWorkTasks.SharedView",ct);
        if(action!="Use"){
            if(entry.OwnerUserId!=userId || entry.OwnerEmployeeId!=actor)throw new UnauthorizedAccessException();
            if(entry.Scope==WorkLibraryScope.System)await Publish(ct);
            if(entry.Scope==WorkLibraryScope.Workspace && !WorkWorkspaceAccess.CanManage((await Trees.Source(entry.WorkspaceId,ct))!,actor))throw new UnauthorizedAccessException();
        }
        return entry;
    }
    public async Task<bool> CanPublish(CancellationToken ct)
    {
        if(!await Allowed("Publish",ct))return false;
        var state=await new AuthorizationV2.EfAuthorizationStoreV2(db).LoadAsync(userId,ct);
        return state?.Account.VerifiedSuperAdmin==true || state?.Scope is {IsValid:true,Kind:Models.AuthorizationV2.DataScopeV2.All};
    }
    private async Task Publish(CancellationToken ct){if(!await CanPublish(ct))throw new UnauthorizedAccessException();}
    public async Task RequireDocumentRead(WorkLibraryTemplate entry,CancellationToken ct)
    {
        await Trees.Require("PersonalWorkTasks.Download",ct);
        if(entry.Scope==WorkLibraryScope.Workspace){var source=await Trees.Source(entry.WorkspaceId,ct);if(source==null || !WorkWorkspaceConfigurationPolicy.Allows(source,actor,"Download"))throw new UnauthorizedAccessException();}
    }
    private async Task RequireDocumentDestination(int? workspaceId,CancellationToken ct)
    {
        await Trees.Require("PersonalWorkTasks.Attach",ct);var destination=await Trees.Source(workspaceId,ct);
        if(destination!=null && !WorkWorkspaceConfigurationPolicy.Allows(destination,actor,"Attach"))throw new UnauthorizedAccessException();
    }
    public async Task<(WorkLibraryTemplate Entry,WorkLibraryVersion Version,WorkLibrarySnapshot Snapshot)> Read(int id,int? version,CancellationToken ct,bool archived=false,string action="Use")
    {
        var entry=await Load(id,action,ct,archived);
        var record=await db.WorkLibraryVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.TemplateId==id && v.Version==(version??entry.CurrentVersion),ct)??throw new RequestRuleException("Phiên bản mẫu không tồn tại. Tải lại danh sách để chọn phiên bản hợp lệ.");
        var snapshot=Parse(record.SnapshotJson);
        if(snapshot.AccessScope==WorkLibraryScope.Personal && snapshot.OwnerUserId!=userId)throw new UnauthorizedAccessException();
        if(snapshot.AccessScope==WorkLibraryScope.Workspace && (snapshot.AccessWorkspaceId==null || !await WorkWorkspaceAccess.Memberships(db,actor).AnyAsync(w=>w.Id==snapshot.AccessWorkspaceId,ct)))throw new UnauthorizedAccessException();
        return(entry,record,snapshot);
    }
    public static WorkLibrarySnapshot Parse(string json)
    {
        try{return JsonSerializer.Deserialize<WorkLibrarySnapshot>(json)??throw new JsonException();}catch(JsonException){throw new RequestRuleException("Nội dung mẫu không hợp lệ.");}
    }
    public async Task<WorkLibraryEditModel> Editor(int? id,WorkLibraryKind kind,CancellationToken ct,bool duplicate=false,int? sourceTaskId=null)
    {
        await Require(duplicate?"Use":"Manage",ct);
        var form=new WorkLibraryEditModel{Kind=kind};
        if(id.HasValue){
            var(e,v,s)=await Read(id.Value,null,ct,true,duplicate?"Use":"Manage");
            form=new(){Id=duplicate?null:e.Id,RequestId=duplicate?Guid.NewGuid():e.CreationKey,RowVersion=duplicate?null:Convert.ToBase64String(e.RowVersion),Kind=e.Kind,Name=e.Name+(duplicate?" (bản sao)":""),Description=e.Description,Category=e.Category,Scope=duplicate?WorkLibraryScope.Personal:e.Scope,WorkspaceId=duplicate?null:e.WorkspaceId,NodesJson=JsonSerializer.Serialize(s.Blueprint?.Nodes??[]),Fields=s.Fields,DocumentIds=s.DocumentIds};
            // Document ownership is revalidated on save; duplication copies file bytes, never links mutable metadata.
            if(duplicate){form.CloneFromId=e.Id;form.CloneFromVersion=v.Version;form.DocumentIds=[];}
        }else if(sourceTaskId.HasValue){
            var tree=await Trees.Capture(sourceTaskId.Value,ct,true);
            Normalize(tree,actor);form.Name=tree.Nodes.Single(n=>n.ParentKey==null).Title;form.NodesJson=JsonSerializer.Serialize(tree.Nodes);form.SourceTaskId=sourceTaskId;
            var schema=tree.Nodes.Single(n=>n.ParentKey==null).ReportSchemaJson;if(schema!=null)form.Fields=WorkTaskReportService.Read(schema);
        }
        if(form.Kind==WorkLibraryKind.Task && form.NodesJson=="[]")form.NodesJson=JsonSerializer.Serialize(new[]{new WorkBlueprintNode{Key=1,SourceTaskId=1,Title="Công việc mới",AssigneeId=actor,AssigneeMode=WorkAssigneeMode.User,OriginalAudience=[actor],Weight=1,Privacy=WorkTaskPrivacy.Private}});
        return form;
    }
    public static void Normalize(WorkTaskBlueprint tree,int actor)
    {
        if(tree.Nodes.Count is <1 or >100 || tree.Nodes.Any(n=>n==null))throw new RequestRuleException("Cây công việc cần 1–100 hạng mục hợp lệ.");
        if(tree.Nodes.Any(n=>n.Followers==null || n.Collaborators==null || n.Checklists==null || n.Rules==null || n.Fields==null || n.Fields.Any(f=>f==null) || n.LabelIds==null || n.RequiredFieldIds==null))throw new RequestRuleException("Cấu hình hạng mục không hợp lệ.");
        var keys=tree.Nodes.GroupBy(n=>n.SourceTaskId).ToDictionary(g=>g.Key,g=>g.First().Key);
        tree.Standalone=true;
        foreach(var n in tree.Nodes){
            n.SourceTaskId=n.Key;n.SourceVersion="";n.OriginalAudience=[actor];
            if(n.AssigneeMode==0)n.AssigneeMode=WorkAssigneeMode.Fixed;
            if(n.ReportSchemaJson!=null){var fields=WorkTaskReportService.Read(n.ReportSchemaJson);foreach(var f in fields){if(f.SourceTaskIds.Length>0)f.SourceNodeKeys=f.SourceTaskIds.Where(keys.ContainsKey).Select(k=>keys[k]).ToArray();f.SourceTaskIds=[];}n.ReportSchemaJson=JsonSerializer.Serialize(fields);}
        }
    }
    public async Task<WorkLibraryTemplate> Save(WorkLibraryEditModel form,string storage,ICollection<string> paths,CancellationToken ct)
    {
        await Require("Manage",ct);
        if(form.RequestId==Guid.Empty || !Enum.IsDefined(form.Kind) || !Enum.IsDefined(form.Scope))throw new RequestRuleException("Thông tin mẫu không hợp lệ.");
        var old=form.Id.HasValue?await Load(form.Id.Value,"Manage",ct):null;
        var previousSnapshot=old==null?null:Parse(await db.WorkLibraryVersions.Where(v=>v.TemplateId==old.Id && v.Version==old.CurrentVersion).Select(v=>v.SnapshotJson).SingleAsync(ct));
        if(old!=null && form.RowVersion!=Convert.ToBase64String(old.RowVersion))throw new DbUpdateConcurrencyException();
        if(old!=null && old.Kind!=form.Kind)throw new RequestRuleException("Không đổi loại mẫu đã lưu.");
        if(form.Scope!=WorkLibraryScope.Personal || old!=null && (old.Scope!=form.Scope || old.WorkspaceId!=form.WorkspaceId))await Require("Share",ct);
        if(form.Scope==WorkLibraryScope.System)await Publish(ct);
        if(form.Scope==WorkLibraryScope.Workspace){var source=await Trees.Source(form.WorkspaceId,ct);if(source==null || source.IsArchived || !WorkWorkspaceAccess.CanManage(source,actor))throw new UnauthorizedAccessException();}
        else if(form.WorkspaceId.HasValue)throw new RequestRuleException("Chỉ mẫu của không gian mới chọn không gian sử dụng.");
        WorkTaskBlueprint? tree=null;var canShareContent=previousSnapshot?.CanShareContent??true;
        var fields=form.Fields;
        if(form.ReportVersionId.HasValue){var report=await db.WorkLibraryVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==form.ReportVersionId,ct)??throw new UnauthorizedAccessException();var loaded=await Read(report.TemplateId,report.Version,ct);if(loaded.Entry.Kind!=WorkLibraryKind.Report)throw new RequestRuleException("Chọn biểu mẫu báo cáo.");fields=loaded.Snapshot.Fields;}
        WorkTaskReportService.Validate(fields);
        if(fields.Any(f=>f.Type==WorkReportFieldType.File && !string.IsNullOrEmpty(f.DefaultValue)))throw new RequestRuleException("Không lưu ID tệp công việc làm giá trị mặc định trong thư viện.");
        var defaults=fields.Where(f=>!string.IsNullOrEmpty(f.DefaultValue) && f.InputSource==WorkReportInputSource.Manual).ToArray();
        await WorkTaskReportService.Values(db,0,defaults,defaults.Select(f=>new WorkReportValueInput{Key=f.Key,Value=f.DefaultValue}).ToList(),ct);
        if(fields.Any(f=>f.SourceTaskIds.Length>0))throw new RequestRuleException("Biểu mẫu thư viện không được chứa ID công việc thực tế.");
        if(form.Kind==WorkLibraryKind.Task){
            List<WorkBlueprintNode> nodes;try{nodes=JsonSerializer.Deserialize<List<WorkBlueprintNode>>(form.NodesJson)??[];}catch(JsonException){throw new RequestRuleException("Cây công việc không hợp lệ.");}
            tree=new(){Standalone=true,SourceWorkspaceId=form.Scope==WorkLibraryScope.Workspace?form.WorkspaceId:null,Nodes=nodes};Normalize(tree,actor);
            foreach(var n in tree.Nodes){
                if(!Enum.IsDefined(n.AssigneeMode) || n.StartOffsetMinutes is < -525600 or >525600 || n.DueOffsetMinutes is < -525600 or >525600)throw new RequestRuleException("Người phụ trách hoặc thời hạn tương đối không hợp lệ.");
                if(n.Fields.Count>0 || n.RequiredFieldIds.Length>0 || n.LabelIds.Length>0)throw new RequestRuleException("Mẫu thư viện phải độc lập với trường và nhãn riêng của công việc nguồn.");
                if(n.ParentKey==null || form.ApplyReportToChildren)n.ReportSchemaJson=fields.Count>0?JsonSerializer.Serialize(fields):null;
                if(n.ReportLibraryVersionId.HasValue){var report=await db.WorkLibraryVersions.AsNoTracking().SingleOrDefaultAsync(v=>v.Id==n.ReportLibraryVersionId,ct)??throw new UnauthorizedAccessException();var reportSnapshot=await Read(report.TemplateId,report.Version,ct);if(reportSnapshot.Entry.Kind!=WorkLibraryKind.Report)throw new RequestRuleException("Chọn biểu mẫu báo cáo cho hạng mục.");n.ReportSchemaJson=JsonSerializer.Serialize(reportSnapshot.Snapshot.Fields);n.ReportLibraryVersionId=null;}
                if(n.AssigneeMode!=WorkAssigneeMode.Fixed)n.AssigneeId=actor;
            }
            WorkTaskBlueprintPolicy.Validate(tree);WorkReportSourcePolicy.ValidateTree(tree);
            // A snapshot copied from an existing task may be shared only by the creator of every included record.
            if(form.SourceTaskId.HasValue){var captured=await Trees.Capture(form.SourceTaskId.Value,ct,form.IncludeChildren);var ids=captured.Nodes.Select(n=>n.SourceTaskId).ToArray();if(form.Scope!=WorkLibraryScope.Personal && await db.WorkTasks.AnyAsync(t=>ids.Contains(t.Id) && t.CreatedByEmployeeId!=actor,ct))throw new UnauthorizedAccessException();}
        }
        var entry=old??new WorkLibraryTemplate{Kind=form.Kind,OwnerUserId=userId,OwnerEmployeeId=actor,CreationKey=form.RequestId};
        if(old==null){var retry=await db.WorkLibraryTemplates.SingleOrDefaultAsync(t=>t.OwnerUserId==userId && t.CreationKey==form.RequestId,ct);if(retry!=null)return await Load(retry.Id,"Manage",ct,true);db.WorkLibraryTemplates.Add(entry);}
        entry.Name=form.Name.Trim();entry.Description=form.Description?.Trim();entry.Category=form.Category?.Trim();entry.Scope=form.Scope;entry.WorkspaceId=form.WorkspaceId;entry.UpdatedAtUtc=DateTime.UtcNow;
        if(old!=null)entry.CurrentVersion++;
        await db.SaveChangesAsync(ct);
        var documents=await db.WorkLibraryDocuments.Where(d=>d.TemplateId==entry.Id && form.DocumentIds.Contains(d.Id) && !form.RemoveFileIds.Contains(d.Id)).ToListAsync(ct);
        var rootKey=tree?.Nodes.Single(n=>n.ParentKey==null).Key??1;
        var documentTargets=documents.ToDictionary(d=>d,d=>previousSnapshot?.DocumentNodeKeys.GetValueOrDefault(d.Id,rootKey)??rootKey);
        if(documents.Count!=form.DocumentIds.Except(form.RemoveFileIds).Distinct().Count())throw new UnauthorizedAccessException();
        if(form.TemplateFiles.Length+documents.Count>10 || form.TemplateFiles.Sum(f=>f.Length)+documents.Sum(d=>d.Size)>20971520)throw new RequestRuleException("Tối đa 10 tệp, tổng dung lượng 20 MB.");
        if(form.TemplateFiles.Length>0)await Trees.Require("PersonalWorkTasks.Attach",ct);
        foreach(var file in form.TemplateFiles){var name=Path.GetFileName(file.FileName);WorkCollaborationPolicy.File(name,file.Length);var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(name).ToLowerInvariant();Directory.CreateDirectory(storage);var path=WorkCollaborationPolicy.FilePath(storage,stored);paths.Add(path);await using(var stream=File.Create(path))await file.CopyToAsync(stream,ct);var doc=new WorkLibraryDocument{TemplateId=entry.Id,OriginalName=name,StoredName=stored,Size=file.Length};db.WorkLibraryDocuments.Add(doc);documents.Add(doc);documentTargets[doc]=rootKey;}
        await db.SaveChangesAsync(ct);
        if(form.CloneFromId.HasValue){
            var original=await Read(form.CloneFromId.Value,form.CloneFromVersion,ct,true);canShareContent &= original.Snapshot.CanShareContent;var copies=await db.WorkLibraryDocuments.Where(d=>d.TemplateId==original.Entry.Id && original.Snapshot.DocumentIds.Contains(d.Id)).ToListAsync(ct);
            if(documents.Count+copies.Count>10 || documents.Sum(d=>d.Size)+copies.Sum(d=>d.Size)>20971520)throw new RequestRuleException("Tài liệu nhân bản vượt giới hạn.");
            foreach(var doc in copies){var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(doc.StoredName);var path=WorkCollaborationPolicy.FilePath(storage,stored);paths.Add(path);File.Copy(WorkCollaborationPolicy.FilePath(storage,doc.StoredName),path,false);var copy=new WorkLibraryDocument{TemplateId=entry.Id,OriginalName=doc.OriginalName,StoredName=stored,Size=doc.Size};db.WorkLibraryDocuments.Add(copy);documents.Add(copy);documentTargets[copy]=original.Snapshot.DocumentNodeKeys.GetValueOrDefault(doc.Id,rootKey);}
            await db.SaveChangesAsync(ct);
        }
        if(form.SourceTaskId.HasValue){
            var captured=await Trees.Capture(form.SourceTaskId.Value,ct,form.IncludeChildren);var sourceKeys=captured.Nodes.ToDictionary(n=>n.SourceTaskId,n=>n.Key);var sourceIds=sourceKeys.Keys.ToArray();
            canShareContent &= !await db.WorkTasks.AnyAsync(t=>sourceIds.Contains(t.Id) && t.CreatedByEmployeeId!=actor,ct);
            var sourceFiles=await db.WorkTaskAttachments.Where(a=>sourceIds.Contains(a.WorkTaskId) && !a.IsArchived).ToListAsync(ct);
            if(sourceFiles.Count>0){await Trees.Require("PersonalWorkTasks.Attach",ct);await Trees.Require("PersonalWorkTasks.Download",ct);}
            if(documents.Count+sourceFiles.Count>10 || documents.Sum(d=>d.Size)+sourceFiles.Sum(d=>d.Size)>20971520)throw new RequestRuleException("Tài liệu nguồn vượt giới hạn của mẫu.");
            foreach(var doc in sourceFiles){var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(doc.StoredName);var path=WorkCollaborationPolicy.FilePath(storage,stored);paths.Add(path);File.Copy(WorkCollaborationPolicy.FilePath(storage,doc.StoredName),path,false);var copy=new WorkLibraryDocument{TemplateId=entry.Id,OriginalName=doc.OriginalName,StoredName=stored,Size=doc.Size};db.WorkLibraryDocuments.Add(copy);documents.Add(copy);documentTargets[copy]=sourceKeys[doc.WorkTaskId];}
            await db.SaveChangesAsync(ct);
        }
        if(form.Scope!=WorkLibraryScope.Personal && !canShareContent)throw new UnauthorizedAccessException();
        if(tree!=null){var rootSchema=tree.Nodes.Single(n=>n.ParentKey==null).ReportSchemaJson;fields=rootSchema==null?[]:WorkTaskReportService.Read(rootSchema);}
        var snapshot=new WorkLibrarySnapshot{CanShareContent=canShareContent,AccessScope=entry.Scope,AccessWorkspaceId=entry.WorkspaceId,OwnerUserId=userId,Blueprint=tree,Fields=fields,DocumentIds=documents.Select(d=>d.Id).ToArray(),DocumentNodeKeys=documentTargets.ToDictionary(p=>p.Key.Id,p=>p.Value)};var json=JsonSerializer.Serialize(snapshot);if(json.Length>1048576)throw new RequestRuleException("Mẫu vượt 1 MB.");
        db.WorkLibraryVersions.Add(new(){TemplateId=entry.Id,Version=entry.CurrentVersion,SnapshotJson=json,ActorEmployeeId=actor});
        db.WorkLibraryUsages.Add(new(){TemplateId=entry.Id,Version=entry.CurrentVersion,ActorEmployeeId=actor,RequestId=Guid.NewGuid(),Action=old==null?"Created":"Edited"});await db.SaveChangesAsync(ct);return entry;
    }
    public async Task State(int id,string command,string rowVersion,CancellationToken ct)
    {
        var action=command switch{"archive"=>"Archive","restore"=>"Restore","delete"=>"Delete",_=>throw new RequestRuleException("Thao tác mẫu không hợp lệ.")};
        var entry=await Load(id,action,ct,true);if(rowVersion!=Convert.ToBase64String(entry.RowVersion))throw new DbUpdateConcurrencyException();
        if(command=="delete" && !entry.IsArchived)throw new RequestRuleException("Lưu trữ mẫu trước khi xóa.");
        entry.IsArchived=command!="restore";entry.IsDeleted=command=="delete";entry.UpdatedAtUtc=DateTime.UtcNow;
        db.WorkLibraryUsages.Add(new(){TemplateId=id,Version=entry.CurrentVersion,ActorEmployeeId=actor,RequestId=Guid.NewGuid(),Action=command});await db.SaveChangesAsync(ct);
    }
    public async Task Share(WorkLibraryShareModel form,CancellationToken ct)
    {
        var(entry,record,snapshot)=await Read(form.Id,null,ct,action:"Share");
        if(form.RowVersion!=Convert.ToBase64String(entry.RowVersion))throw new DbUpdateConcurrencyException();
        if(!Enum.IsDefined(form.Scope))throw new RequestRuleException("Phạm vi sử dụng không hợp lệ.");
        if(form.Scope!=WorkLibraryScope.Personal && !snapshot.CanShareContent)throw new UnauthorizedAccessException();
        if(form.Scope==WorkLibraryScope.System)await Publish(ct);
        if(form.Scope==WorkLibraryScope.Workspace){var workspace=await Trees.Source(form.WorkspaceId,ct);if(workspace==null || workspace.IsArchived || !WorkWorkspaceAccess.CanManage(workspace,actor))throw new UnauthorizedAccessException();}
        else if(form.WorkspaceId.HasValue)throw new RequestRuleException("Chỉ chọn không gian khi chia sẻ cho không gian làm việc.");
        entry.Scope=form.Scope;entry.WorkspaceId=form.WorkspaceId;entry.CurrentVersion++;entry.UpdatedAtUtc=DateTime.UtcNow;
        snapshot.AccessScope=form.Scope;snapshot.AccessWorkspaceId=form.WorkspaceId;
        if(snapshot.Blueprint!=null)snapshot.Blueprint.SourceWorkspaceId=form.WorkspaceId;
        db.WorkLibraryVersions.Add(new(){TemplateId=entry.Id,Version=entry.CurrentVersion,ActorEmployeeId=actor,SnapshotJson=JsonSerializer.Serialize(snapshot)});
        db.WorkLibraryUsages.Add(new(){TemplateId=entry.Id,Version=entry.CurrentVersion,ActorEmployeeId=actor,RequestId=Guid.NewGuid(),Action="Shared"});await db.SaveChangesAsync(ct);
    }
    public async Task AttachComposer(int id,int? version,WorkTask root,IReadOnlyDictionary<int,WorkTask> tasks,Guid requestId,string storage,ICollection<string> paths,CancellationToken ct)
    {
        var(entry,record,snapshot)=await Read(id,version,ct,false);
        if(entry.Kind!=WorkLibraryKind.Task || snapshot.Blueprint==null)throw new RequestRuleException("Chọn mẫu công việc.");
        if(snapshot.DocumentIds.Length>0){
            await RequireDocumentDestination(root.WorkspaceId,ct);await RequireDocumentRead(entry,ct);Directory.CreateDirectory(storage);
            var rootKey=snapshot.Blueprint.Nodes.Single(n=>n.ParentKey==null).Key;
            var ids=snapshot.DocumentIds.Where(d=>tasks.ContainsKey(snapshot.DocumentNodeKeys.GetValueOrDefault(d,rootKey))).ToArray();
            var docs=await db.WorkLibraryDocuments.Where(d=>d.TemplateId==id && ids.Contains(d.Id)).ToListAsync(ct);
            if(docs.Count!=ids.Length)throw new RequestRuleException("Tài liệu mẫu không còn đầy đủ.");
            foreach(var doc in docs){var task=tasks[snapshot.DocumentNodeKeys.GetValueOrDefault(doc.Id,rootKey)];var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(doc.StoredName);var path=WorkCollaborationPolicy.FilePath(storage,stored);paths.Add(path);File.Copy(WorkCollaborationPolicy.FilePath(storage,doc.StoredName),path,false);db.WorkTaskAttachments.Add(new(){WorkTaskId=task.Id,UploadedByEmployeeId=actor,OriginalName=doc.OriginalName,StoredName=stored,Size=doc.Size,ContentType=WorkCollaborationPolicy.Mime(doc.OriginalName)});}
        }
        db.WorkLibraryUsages.Add(new(){TemplateId=id,Version=record.Version,ActorEmployeeId=actor,RequestId=requestId,RootTaskId=root.Id,Action="Use"});
    }
    public async Task<(WorkLibraryTemplate Entry,WorkLibrarySnapshot Snapshot,WorkTaskBlueprint Tree)> Build(WorkLibraryUseModel form,CancellationToken ct)
    {
        var(entry,version,snapshot)=await Read(form.Id,form.Version,ct);
        if(entry.Kind!=WorkLibraryKind.Task || snapshot.Blueprint==null)throw new RequestRuleException("Chọn mẫu công việc.");
        var tree=snapshot.Blueprint;
        var originalKeys=tree.Nodes.Select(n=>n.Key).ToHashSet();
        if(form.Customize){if(string.IsNullOrWhiteSpace(form.NodesJson))throw new RequestRuleException("Thiếu cây tùy chỉnh.");try{tree.Nodes=JsonSerializer.Deserialize<List<WorkBlueprintNode>>(form.NodesJson)??[];}catch(JsonException){throw new RequestRuleException("Cây tùy chỉnh không hợp lệ.");}}
        if(!form.IncludeChildren)tree.Nodes=tree.Nodes.Where(n=>n.ParentKey==null).ToList();
        else if(form.SelectedNodeKeys.Length>0)tree.Nodes=tree.Nodes.Where(n=>n.ParentKey==null || form.SelectedNodeKeys.Contains(n.Key) || form.Customize && !originalKeys.Contains(n.Key)).ToList();
        tree.Dependencies=tree.Dependencies.Where(d=>tree.Nodes.Any(n=>n.Key==d.PredecessorKey) && tree.Nodes.Any(n=>n.Key==d.SuccessorKey)).ToList();
        tree.SourceWorkspaceId=form.DestinationWorkspaceId;Normalize(tree,actor);
        if(tree.Nodes.Select(n=>n.Key).Distinct().Count()!=tree.Nodes.Count || tree.Nodes.Count(n=>n.ParentKey==null)!=1)throw new RequestRuleException("Cây cần một gốc và các khóa hạng mục khác nhau.");
        int Depth(WorkBlueprintNode node){var seen=new HashSet<int>();var depth=0;while(node.ParentKey.HasValue){if(!seen.Add(node.Key) || ++depth>8)throw new RequestRuleException("Cây có vòng lặp hoặc quá 8 cấp.");node=tree.Nodes.SingleOrDefault(n=>n.Key==node.ParentKey.Value)??throw new RequestRuleException("Thiếu công việc cha.");}return depth;}
        tree.Nodes=tree.Nodes.OrderBy(Depth).ThenBy(n=>n.Key).ToList();
        foreach(var n in tree.Nodes){
            var parent=n.ParentKey.HasValue?tree.Nodes.SingleOrDefault(x=>x.Key==n.ParentKey):null;
            n.AssigneeId=form.Assignees.TryGetValue(n.Key,out var selectedAssignee)?selectedAssignee:n.AssigneeMode switch{WorkAssigneeMode.User=>actor,WorkAssigneeMode.Parent=>parent?.AssigneeId??actor,WorkAssigneeMode.OnUse=>form.AssigneeEmployeeId??throw new RequestRuleException("Chọn người phụ trách khi sử dụng mẫu."),_=>n.AssigneeId};
            if(form.AssigneeEmployeeId.HasValue && n.ParentKey==null)n.AssigneeId=form.AssigneeEmployeeId.Value;
            n.OriginalAudience=n.Followers.Concat(n.Collaborators).Append(actor).Append(n.AssigneeId).Concat(n.ReviewerId.HasValue?[n.ReviewerId.Value]:[]).Distinct().ToArray();
            if(!form.CopyChecklist)n.Checklists.Clear();if(!form.CopyDescription)n.Description=null;if(!form.CopyReport)n.ReportSchemaJson=null;
            if(!form.CopyParticipants){n.Followers=[];n.Collaborators=[];}
            if(n.ParentKey==null && !string.IsNullOrWhiteSpace(form.Title))n.Title=form.Title.Trim();
            if(form.AsRecurring){if(n.StartOffsetMinutes is <0 || n.DueOffsetMinutes is <0)throw new RequestRuleException("Lịch định kỳ cần thời hạn tương đối không âm.");}
        }
        WorkTaskBlueprintPolicy.Validate(tree);WorkReportSourcePolicy.ValidateTree(tree);
        return(entry,snapshot,tree);
    }
    public async Task<WorkLibraryPreview> Preview(WorkLibraryUseModel form,CancellationToken ct)
    {
        if(form.TargetTaskId.HasValue){var loaded=await Read(form.Id,form.Version,ct);if(loaded.Entry.Kind==WorkLibraryKind.Report)return await PreviewReportUpdate(form,ct);var built=await Build(form,ct);await UpdateTaskTree(form,built.Tree,ct,false);return new(built.Tree.Nodes.Count,form.CopyDocuments?built.Snapshot.DocumentIds.Count(id=>!built.Snapshot.DocumentNodeKeys.TryGetValue(id,out var key) || built.Tree.Nodes.Any(n=>n.Key==key)):0,[],["Cập nhật cấu hình cây chưa bắt đầu từ phiên bản đã chọn. Giữ nguyên mã, liên kết và lịch sử công việc.","Nếu chọn tài liệu, thêm bản sao vào đúng hạng mục; không ghi đè hoặc xóa tài liệu đang dùng."]);}
        var(_,snapshot,tree)=await Build(form,ct);var plan=await Trees.Prepare(tree,Spawn(form),WorkRecurrencePolicy.Utc(form.StartsAtLocal,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"))??throw new RequestRuleException("Ngày bắt đầu không hợp lệ."),ct,true);
        if(form.TargetScheduleId.HasValue)await UpdateSchedule(form,tree,ct,false);
        return new(plan.Tasks.Count,form.CopyDocuments?snapshot.DocumentIds.Count(id=>!snapshot.DocumentNodeKeys.TryGetValue(id,out var key) || tree.Nodes.Any(n=>n.Key==key)):0,tree.Nodes.Select((n,i)=>new WorkLibraryPreviewTask(n.Key,n.Title,plan.Tasks[i].StartAt??form.StartsAtLocal,plan.Tasks[i].DueAt,plan.Tasks[i].AssignedToEmployeeId)).ToList(),form.TargetScheduleId.HasValue?["Chỉ cập nhật định nghĩa cho các kỳ sau. Giữ nguyên chu kỳ, con trỏ, công việc và báo cáo đã sinh."]:[]);
    }
    private static WorkTaskSpawnModel Spawn(WorkLibraryUseModel f)=>new(){Title=f.Title,DestinationWorkspaceId=f.DestinationWorkspaceId,WorkGroupId=f.WorkGroupId,Privacy=f.Privacy,AssigneeEmployeeId=f.AssigneeEmployeeId,StartsAtLocal=f.StartsAtLocal};
    public async Task<(int? TaskId,int? ScheduleId)> Use(WorkLibraryUseModel form,string storage,ICollection<string> paths,CancellationToken ct)
    {
        if(form.RequestId==Guid.Empty)throw new RequestRuleException("Thiếu mã yêu cầu sử dụng mẫu.");
        if(form.TargetTaskId.HasValue){
            var loaded=await Read(form.Id,form.Version,ct);if(!form.ConfirmUpdate)throw new RequestRuleException("Xem trước và xác nhận cập nhật cấu hình.");
            if(loaded.Entry.Kind==WorkLibraryKind.Report){await PreviewReportUpdate(form,ct);var task=await db.WorkTasks.SingleAsync(t=>t.Id==form.TargetTaskId,ct);var fields=await MapReportFields(task,loaded.Snapshot.Fields,ct);await WorkTaskReportService.SaveSchema(db,task,actor,new(){TaskId=task.Id,Fields=fields},ct);}
            else{
                var built=await Build(form,ct);var targets=await UpdateTaskTree(form,built.Tree,ct,true);
                if(form.CopyDocuments && loaded.Snapshot.DocumentIds.Length>0){
                    await RequireDocumentDestination(form.DestinationWorkspaceId,ct);await RequireDocumentRead(loaded.Entry,ct);
                    var rootKey=built.Tree.Nodes.Single(n=>n.ParentKey==null).Key;
                    var selected=loaded.Snapshot.DocumentIds.Where(id=>targets.ContainsKey(loaded.Snapshot.DocumentNodeKeys.GetValueOrDefault(id,rootKey))).ToArray();
                    var docs=await db.WorkLibraryDocuments.Where(d=>d.TemplateId==form.Id && selected.Contains(d.Id)).ToListAsync(ct);
                    if(docs.Count!=selected.Length)throw new RequestRuleException("Tài liệu mẫu không còn đầy đủ.");
                    var taskIds=targets.Values.ToArray();var existing=await db.WorkTaskAttachments.Where(a=>taskIds.Contains(a.WorkTaskId) && !a.IsArchived).ToListAsync(ct);
                    foreach(var group in docs.GroupBy(d=>targets[loaded.Snapshot.DocumentNodeKeys.GetValueOrDefault(d.Id,rootKey)])){
                        if(existing.Count(a=>a.WorkTaskId==group.Key)+group.Count()>10 || existing.Where(a=>a.WorkTaskId==group.Key).Sum(a=>a.Size)+group.Sum(d=>d.Size)>20971520)throw new RequestRuleException("Tài liệu sau cập nhật vượt 10 tệp/20 MB của hạng mục.");
                        foreach(var doc in group){var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(doc.StoredName);var path=WorkCollaborationPolicy.FilePath(storage,stored);paths.Add(path);File.Copy(WorkCollaborationPolicy.FilePath(storage,doc.StoredName),path,false);db.WorkTaskAttachments.Add(new(){WorkTaskId=group.Key,UploadedByEmployeeId=actor,OriginalName=doc.OriginalName,StoredName=stored,Size=doc.Size,ContentType=WorkCollaborationPolicy.Mime(doc.OriginalName)});}
                    }
                }
            }
            db.WorkLibraryUsages.Add(new(){TemplateId=form.Id,Version=form.Version,ActorEmployeeId=actor,RequestId=form.RequestId,RootTaskId=form.TargetTaskId,Action=loaded.Entry.Kind==WorkLibraryKind.Report?"ApplyReport":"UpdateFromSource"});await db.SaveChangesAsync(ct);return(form.TargetTaskId,null);
        }
        await Trees.Require("PersonalWorkTasks.Create",ct);
        await Require("Use",ct);
        var requestHash=WorkTaskBlueprintPolicy.Hash(JsonSerializer.Serialize(form));
        var retry=await db.WorkLibraryUsages.SingleOrDefaultAsync(u=>u.ActorEmployeeId==actor && u.RequestId==form.RequestId && u.Action=="Use",ct);if(retry!=null){if(retry.TemplateId!=form.Id || retry.Version!=form.Version)throw new DbUpdateConcurrencyException();var previousHash=retry.RootTaskId.HasValue?await db.WorkTaskSpawns.Where(s=>s.RequestId==form.RequestId && s.CreatedByUserId==userId).Select(s=>s.RequestHash).SingleAsync(ct):await db.WorkRecurringSchedules.Where(s=>s.Id==retry.ScheduleId && s.OwnerUserId==userId).Select(s=>s.RequestHash).SingleAsync(ct);if(previousHash!=requestHash)throw new DbUpdateConcurrencyException();return(retry.RootTaskId,retry.ScheduleId);}
        var(entry,snapshot,tree)=await Build(form,ct);var instant=WorkRecurrencePolicy.Utc(form.StartsAtLocal,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"))??throw new RequestRuleException("Ngày bắt đầu không hợp lệ.");
        if(form.CopyDocuments && snapshot.DocumentIds.Length>0){await RequireDocumentDestination(form.DestinationWorkspaceId,ct);await RequireDocumentRead(entry,ct);}
        var plan=await Trees.Prepare(tree,Spawn(form),instant,ct,true);int? root=null,scheduleId=null;
        if(form.TargetScheduleId.HasValue){
            if(!form.ConfirmUpdate)throw new RequestRuleException("Xem trước và xác nhận cập nhật lịch từ mẫu gốc.");
            scheduleId=await UpdateSchedule(form,tree,ct,true);
            foreach(var file in await db.WorkRecurringTemplateFiles.Where(f=>f.ScheduleId==scheduleId && !f.IsArchived).ToListAsync(ct))file.IsArchived=true;
        }else if(form.AsRecurring){
            if(await db.WorkRecurringSchedules.CountAsync(s=>s.OwnerUserId==userId,ct)>=100)throw new RequestRuleException("Mỗi tài khoản tối đa 100 cấu hình định kỳ, gồm cấu hình đã lưu trữ.");
            var schedule=new WorkRecurringSchedule{Name=form.Title??entry.Name,OwnerUserId=userId,OwnerEmployeeId=actor,CreationKey=form.RequestId,BlueprintJson=WorkTaskBlueprintPolicy.Serialize(tree),DestinationWorkspaceId=form.DestinationWorkspaceId,WorkGroupId=form.WorkGroupId,Privacy=form.Privacy,AssigneeEmployeeId=plan.Root.AssignedToEmployeeId,ReviewerEmployeeId=plan.Root.ReviewerEmployeeId,Frequency=form.Frequency,Interval=form.Interval,Weekdays=1<<(((int)form.StartsAtLocal.DayOfWeek+6)%7),StartsAtLocal=form.StartsAtLocal,MaxOccurrences=form.MaxOccurrences,IsPaused=false,IncludeChildren=true};
            schedule.RequestHash=requestHash;
            WorkRecurrencePolicy.Validate(schedule);var slot=WorkRecurrencePolicy.Next(schedule,0)??throw new RequestRuleException("Không có kỳ hợp lệ.");schedule.NextRunAtUtc=slot.ScheduledAtUtc;db.WorkRecurringSchedules.Add(schedule);await db.SaveChangesAsync(ct);scheduleId=schedule.Id;
        }else{await Trees.Persist(plan,"library:"+form.RequestId,null,ct);WorkReportSourcePolicy.Map(tree,plan);root=plan.Root.Id;db.WorkTaskSpawns.Add(new(){RequestId=form.RequestId,CreatedByUserId=userId,RequestHash=requestHash,RootTaskId=root.Value});db.WorkTaskHistories.Add(new(){WorkTaskId=root.Value,ActorEmployeeId=actor,Action="LibrarySnapshotUsed",AfterJson=JsonSerializer.Serialize(tree.Nodes.Select((n,i)=>new{n.Key,TaskId=plan.Tasks[i].Id}).ToDictionary(n=>n.Key,n=>n.TaskId))});}
        if(form.CopyDocuments){var selectedDocumentIds=snapshot.DocumentIds.Where(id=>!snapshot.DocumentNodeKeys.TryGetValue(id,out var key) || tree.Nodes.Any(n=>n.Key==key)).ToArray();var docs=await db.WorkLibraryDocuments.Where(d=>selectedDocumentIds.Contains(d.Id) && d.TemplateId==entry.Id).ToListAsync(ct);if(docs.Count!=selectedDocumentIds.Length)throw new RequestRuleException("Tài liệu mẫu không còn đầy đủ.");foreach(var doc in docs){var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(doc.StoredName);var path=WorkCollaborationPolicy.FilePath(storage,stored);paths.Add(path);File.Copy(WorkCollaborationPolicy.FilePath(storage,doc.StoredName),path,false);if(root.HasValue)db.WorkTaskAttachments.Add(new(){WorkTaskId=snapshot.DocumentNodeKeys.TryGetValue(doc.Id,out var nodeKey)?plan.Tasks[tree.Nodes.FindIndex(n=>n.Key==nodeKey)].Id:root.Value,UploadedByEmployeeId=actor,OriginalName=doc.OriginalName,StoredName=stored,Size=doc.Size,ContentType=WorkCollaborationPolicy.Mime(doc.OriginalName)});else{db.WorkRecurringTemplateFiles.Add(new(){ScheduleId=scheduleId!.Value,OriginalName=doc.OriginalName,StoredName=stored,Size=doc.Size});tree.TemplateDocumentNodes??=new();tree.TemplateDocumentNodes[stored]=snapshot.DocumentNodeKeys.GetValueOrDefault(doc.Id,tree.Nodes.Single(n=>n.ParentKey==null).Key);}}if(scheduleId.HasValue)(await db.WorkRecurringSchedules.SingleAsync(s=>s.Id==scheduleId,ct)).BlueprintJson=WorkTaskBlueprintPolicy.Serialize(tree);}
        db.WorkLibraryUsages.Add(new(){TemplateId=entry.Id,Version=form.Version,ActorEmployeeId=actor,RequestId=form.RequestId,RootTaskId=root,ScheduleId=scheduleId,Action="Use"});await db.SaveChangesAsync(ct);return(root,scheduleId);
    }
    private async Task<int> UpdateSchedule(WorkLibraryUseModel form,WorkTaskBlueprint tree,CancellationToken ct,bool save)
    {
        var schedule=await new WorkTaskRepeatingService(db,permissions,userId,actor).LoadSchedule(form.TargetScheduleId!.Value,ct);
        if(schedule.IsArchived || form.RowVersion!=Convert.ToBase64String(schedule.RowVersion))throw new DbUpdateConcurrencyException();
        if(schedule.DestinationWorkspaceId!=form.DestinationWorkspaceId || !await db.WorkLibraryUsages.AnyAsync(u=>u.ScheduleId==schedule.Id && u.TemplateId==form.Id && u.ActorEmployeeId==actor,ct))throw new RequestRuleException("Chọn mẫu gốc và giữ không gian của lịch cần cập nhật.");
        if(save){schedule.BlueprintJson=WorkTaskBlueprintPolicy.Serialize(tree);schedule.AssigneeEmployeeId=tree.Nodes.Single(n=>n.ParentKey==null).AssigneeId;schedule.RequestHash=WorkTaskBlueprintPolicy.Hash(JsonSerializer.Serialize(form));schedule.UpdatedAtUtc=DateTime.UtcNow;db.WorkTaskRepeatAudits.Add(new(){ScheduleId=schedule.Id,ActorUserId=userId,ActorEmployeeId=actor,Action="UpdatedFromLibrary",AfterJson=JsonSerializer.Serialize(new{TemplateId=form.Id,form.Version})});}
        return schedule.Id;
    }
    private async Task<Dictionary<int,int>> UpdateTaskTree(WorkLibraryUseModel form,WorkTaskBlueprint tree,CancellationToken ct,bool save)
    {
        await Trees.Require("PersonalWorkTasks.Edit",ct);
        var root=await WorkWorkspaceAccess.Writable(db,actor).SingleOrDefaultAsync(t=>t.Id==form.TargetTaskId && t.CreatedByEmployeeId==actor,ct)??throw new UnauthorizedAccessException();
        if(form.RowVersion!=Convert.ToBase64String(root.RowVersion))throw new DbUpdateConcurrencyException();
        if(!await db.WorkLibraryUsages.AnyAsync(u=>u.TemplateId==form.Id && u.RootTaskId==root.Id && u.ActorEmployeeId==actor && u.Action=="Use",ct))throw new RequestRuleException("Chọn đúng mẫu gốc của cây cần cập nhật.");
        var json=await db.WorkTaskHistories.Where(h=>h.WorkTaskId==root.Id && h.Action=="LibrarySnapshotUsed").OrderByDescending(h=>h.Id).Select(h=>h.AfterJson).FirstOrDefaultAsync(ct);
        var map=json==null?null:JsonSerializer.Deserialize<Dictionary<int,int>>(json);
        if(map==null || !map.Keys.Order().SequenceEqual(tree.Nodes.Select(n=>n.Key).Order()))throw new RequestRuleException("Cấu trúc mẫu đã thay đổi. Tạo bản sao mới để giữ dữ liệu cây đang dùng.");
        var ids=map.Values.ToArray();var tasks=await WorkWorkspaceAccess.Writable(db,actor).Where(t=>ids.Contains(t.Id) && t.CreatedByEmployeeId==actor).Include(t=>t.Checklists).Include(t=>t.ReportSchema).Include(t=>t.Participants).ToListAsync(ct);
        if(tasks.Count!=map.Count || tasks.Any(t=>t.Progress!=0 || t.Status!=WorkTaskStatus.Todo || t.Checklists.Any(c=>c.IsCompleted)) || await db.WorkTaskReportSubmissions.AnyAsync(s=>ids.Contains(s.WorkTaskId),ct) || await db.WorkTaskOperationalRequests.AnyAsync(r=>ids.Contains(r.WorkTaskId) && r.Status==WorkOperationalStatus.Pending,ct))throw new RequestRuleException("Cây đã bắt đầu thực hiện, có báo cáo hoặc yêu cầu chờ. Không ghi đè cấu hình; tạo bản sao mới.");
        if(tasks.Any(t=>t.WorkspaceId!=form.DestinationWorkspaceId) || tasks.Any(t=>t.ParentTaskId!=(tree.Nodes.Single(n=>map[n.Key]==t.Id).ParentKey is int key?(int?)map[key]:null)))throw new RequestRuleException("Không tương thích không gian hoặc cấu trúc cha–con.");
        var plan=await Trees.Prepare(tree,Spawn(form),WorkRecurrencePolicy.Utc(form.StartsAtLocal,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"))!.Value,ct,true);
        if(!save)return map;
        for(var i=0;i<tree.Nodes.Count;i++)plan.Tasks[i].Id=map[tree.Nodes[i].Key];WorkReportSourcePolicy.Map(tree,plan);
        foreach(var (node,index) in tree.Nodes.Select((n,i)=>(n,i))){
            var current=tasks.Single(t=>t.Id==map[node.Key]);var replacement=plan.Tasks[index];
            foreach(var name in new[]{"Title","Description","AssignedToEmployeeId","ReviewerEmployeeId","BranchId","DepartmentId","Privacy","Visibility","Priority","ProgressMethod","Weight","StartAt","DueAt","WorkflowRulesJson","RequiresReview","AcceptanceState"})db.Entry(current).Property(name).CurrentValue=db.Entry(replacement).Property(name).CurrentValue;
            foreach(var c in current.Checklists)c.IsArchived=true;
            foreach(var c in replacement.Checklists)db.WorkTaskChecklists.Add(new(){WorkTaskId=current.Id,Content=c.Content,SortOrder=c.SortOrder});
            db.WorkTaskParticipants.RemoveRange(current.Participants);
            foreach(var p in replacement.Participants)db.WorkTaskParticipants.Add(new(){WorkTaskId=current.Id,EmployeeId=p.EmployeeId,Role=p.Role});
            if(replacement.ReportSchema!=null){if(current.ReportSchema==null)db.WorkTaskReportSchemas.Add(new(){WorkTaskId=current.Id,SchemaJson=replacement.ReportSchema.SchemaJson,CreatedByEmployeeId=actor});else{current.ReportSchema.SchemaJson=replacement.ReportSchema.SchemaJson;current.ReportSchema.Version++;}}
            else if(current.ReportSchema!=null){current.ReportSchema.SchemaJson="[]";current.ReportSchema.Version++;}
            current.UpdatedAtUtc=DateTime.UtcNow;db.WorkTaskHistories.Add(new(){WorkTaskId=current.Id,ActorEmployeeId=actor,Action="UpdatedFromLibrary",AfterJson=JsonSerializer.Serialize(new{form.Id,form.Version})});
        }
        return map;
    }
    private async Task<WorkLibraryPreview> PreviewReportUpdate(WorkLibraryUseModel form,CancellationToken ct)
    {
        var(entry,version,snapshot)=await Read(form.Id,form.Version,ct);if(entry.Kind!=WorkLibraryKind.Report)throw new RequestRuleException("Chọn biểu mẫu báo cáo.");
        await Trees.Require("PersonalWorkTasks.ManageReportForms",ct);
        var task=await WorkWorkspaceAccess.Writable(db,actor).Include(t=>t.ReportSchema).SingleOrDefaultAsync(t=>t.Id==form.TargetTaskId && t.CreatedByEmployeeId==actor,ct)??throw new UnauthorizedAccessException();
        var source=await Trees.Source(task.WorkspaceId,ct);if(source!=null && !WorkWorkspaceConfigurationPolicy.Allows(source,actor,"ReportForm"))throw new UnauthorizedAccessException();
        if(form.RowVersion!=Convert.ToBase64String(task.RowVersion))throw new DbUpdateConcurrencyException();
        await MapReportFields(task,snapshot.Fields,ct);
        var old=task.ReportSchema==null?[]:WorkTaskReportService.Read(task.ReportSchema.SchemaJson);
        if(await db.WorkTaskReportSubmissions.AnyAsync(s=>s.WorkTaskId==task.Id,ct) && old.Any(f=>!snapshot.Fields.Any(n=>n.Key==f.Key && n.Type==f.Type && n.Unit==f.Unit)))throw new RequestRuleException("Không tương thích với báo cáo đã nộp: mất trường hoặc đổi kiểu/đơn vị.");
        return new(1,0,[],snapshot.Fields.Select(f=>(old.Any(o=>o.Key==f.Key)?"Cập nhật: ":"Thêm: ")+f.Name).Concat(old.Where(f=>snapshot.Fields.All(n=>n.Key!=f.Key)).Select(f=>"Bỏ: "+f.Name)).ToList());
    }
    private async Task<List<WorkReportField>> MapReportFields(WorkTask root,List<WorkReportField> fields,CancellationToken ct)
    {
        if(fields.All(f=>f.InputSource!=WorkReportInputSource.Aggregate))return fields;
        var descendantIds=WorkTaskTreeQuery.Descendants(db.WorkTasks.Where(t=>!t.IsArchived),root.Id);
        var children=await WorkWorkspaceAccess.Readable(db,actor).AsNoTracking().Include(t=>t.ReportSchema).Where(t=>descendantIds.Contains(t.Id)).OrderBy(t=>t.Id).Take(100).ToListAsync(ct);
        if(await db.WorkTasks.CountAsync(t=>descendantIds.Contains(t.Id),ct)!=children.Count)throw new RequestRuleException("Không đủ quyền ánh xạ toàn bộ nguồn tổng hợp.");
        var ordered=WorkTaskTreePolicy.BreadthFirst(root,new[]{root}.Concat(children).ToArray(),100);var keys=ordered.Select((t,i)=>(t.Id,Key:i+1)).ToDictionary(t=>t.Id,t=>t.Key);
        var tree=new WorkTaskBlueprint{Nodes=ordered.Select(t=>new WorkBlueprintNode{Key=keys[t.Id],ParentKey=t.Id==root.Id?null:keys[t.ParentTaskId!.Value],ReportSchemaJson=t.Id==root.Id?JsonSerializer.Serialize(fields):t.ReportSchema?.SchemaJson}).ToList()};
        // Child definitions may already be mapped; only the root library fields need fresh mapping.
        foreach(var node in tree.Nodes.Where(n=>n.ParentKey!=null && n.ReportSchemaJson!=null)){var childFields=WorkTaskReportService.Read(node.ReportSchemaJson!);foreach(var f in childFields){f.SourceNodeKeys=f.SourceTaskIds.Where(keys.ContainsKey).Select(id=>keys[id]).ToArray();f.SourceTaskIds=[];}node.ReportSchemaJson=JsonSerializer.Serialize(childFields);}
        WorkReportSourcePolicy.ValidateTree(tree);
        foreach(var f in fields.Where(f=>f.InputSource==WorkReportInputSource.Aggregate))f.SourceTaskIds=WorkReportSourcePolicy.Sources(tree,tree.Nodes[0],f).Select(n=>ordered[n.Key-1].Id).ToArray();
        return fields;
    }
}
