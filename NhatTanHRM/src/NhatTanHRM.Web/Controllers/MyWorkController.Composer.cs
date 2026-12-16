using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
public sealed partial class MyWorkController
{
    // The MVC mutation filter owns the transaction, including the root saved by Create.
    private async Task SaveDraftTree(WorkTaskCreateModel form, WorkTask root, int actor, CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(form.DraftTreeJson))return;
        WorkTaskBlueprint tree;
        try{tree=JsonSerializer.Deserialize<WorkTaskBlueprint>(form.DraftTreeJson)??throw new JsonException();}
        catch(JsonException){throw new RequestRuleException("Cấu hình cây công việc không hợp lệ.");}
        if(tree.Nodes!=null)foreach(var node in tree.Nodes.Where(n=>n?.ReportSchemaJson!=null)){
            try{WorkTaskReportService.Read(node.ReportSchemaJson!);}
            catch(RequestRuleException error){error.Data["ComposerTab"]="reports";error.Data["ComposerNode"]=node.Key;throw;}
        }
        tree=WorkTaskBlueprintPolicy.Read(form.DraftTreeJson);
        if(form.ComposerLibraryId.HasValue)await LibraryService(actor).Read(form.ComposerLibraryId.Value,form.ComposerLibraryVersion,ct,false);
        tree.Standalone=true;tree.SourceWorkspaceId=root.WorkspaceId;tree.Dependencies=[];tree.TemplateDocumentNodes=null;
        foreach(var node in tree.Nodes!){
            node.SourceTaskId=node.Key;node.OriginalAudience=[actor];node.SourceVersion="";
            node.ReportLibraryVersionId=null;
        }
        var draftRoot=tree.Nodes.Single(n=>n.ParentKey==null);
        draftRoot.Title=root.Title;draftRoot.Description=root.Description;
        draftRoot.AssigneeId=root.AssignedToEmployeeId;draftRoot.ReviewerId=root.ReviewerEmployeeId;
        draftRoot.Priority=root.Priority;draftRoot.Privacy=root.Privacy??WorkTaskPrivacy.Private;
        draftRoot.ProgressMethod=root.ProgressMethod;draftRoot.Weight=root.Weight;
        draftRoot.Rules=draftRoot.Rules with{Review=root.RequiresReview};
        draftRoot.Collaborators=form.Collaborators;draftRoot.Followers=form.Followers;
        var service=new WorkTaskBlueprintService(db,permissions,UserId??throw new UnauthorizedAccessException(),actor);
        var anchor=form.StartAt??DateTime.Now;
        var instant=WorkRecurrencePolicy.Utc(anchor,WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"))??throw new RequestRuleException("Giờ bắt đầu không hợp lệ.");
        var plan=await service.Prepare(tree,new(){DestinationWorkspaceId=root.WorkspaceId,WorkGroupId=root.WorkGroupId,Privacy=root.Privacy??WorkTaskPrivacy.Private,StartsAtLocal=anchor},instant,ct,true);
        // Keep policies required by the workspace even if a draft opts out.
        root.WorkflowRulesJson=plan.Root.WorkflowRulesJson;
        root.WorkflowRulesJson=JsonSerializer.Serialize(WorkTaskWorkflowPolicy.Rules(root) with {ReportRequired=draftRoot.Rules.ReportRequired});
        root.AcceptanceState=plan.Root.AcceptanceState;
        root.ReportSchema=plan.Root.ReportSchema;
        foreach(var item in plan.Root.Checklists.ToList()){item.Task=root;root.Checklists.Add(item);}
        var mapping=plan.NodeTasks!.ToDictionary(p=>p.Key,p=>p.Value);
        mapping[draftRoot.Key]=root;
        foreach(var node in tree.Nodes.Where(n=>n.ParentKey==draftRoot.Key))mapping[node.Key].ParentTask=root;
        var children=plan.Tasks.Where(t=>t!=plan.Root).ToList();
        if(root.ParentTaskId.HasValue){
            var ancestors=WorkTaskTreeQuery.Ancestors(db.WorkTasks,db.WorkTasks.Where(t=>t.Id==root.ParentTaskId));
            var existingDepth=await ancestors.CountAsync(ct)+1;
            foreach(var node in tree.Nodes){var depth=1;var cursor=node;while(cursor.ParentKey.HasValue){depth++;cursor=tree.Nodes.Single(n=>n.Key==cursor.ParentKey);}if(existingDepth+depth>8)throw new RequestRuleException("Cây công việc vượt quá 8 cấp.");}
        }
        await service.Persist(new(root,children,plan.Labels,plan.Values,plan.Dependencies,mapping),"composer:"+form.RequestId,null,ct);
        if(form.ComposerLibraryId.HasValue)await LibraryService(actor).AttachComposer(form.ComposerLibraryId.Value,form.ComposerLibraryVersion,root,mapping,form.RequestId,LibraryStorage,LibraryRollback(),ct);
        if(form.InstructionFiles.Count>0){
            await service.Require("PersonalWorkTasks.Attach",ct);
            if(form.InstructionFiles.Count>50 || form.InstructionFiles.Count!=form.InstructionFileNodeKeys.Count)throw new RequestRuleException("Danh sách tài liệu hướng dẫn không hợp lệ.");
            var rollback=LibraryRollback();Directory.CreateDirectory(LibraryStorage);
            for(var i=0;i<form.InstructionFiles.Count;i++){
                if(!mapping.TryGetValue(form.InstructionFileNodeKeys[i],out var target))throw new RequestRuleException("Thiếu công việc nhận tài liệu.");
                var file=form.InstructionFiles[i];var name=Path.GetFileName(file.FileName);WorkCollaborationPolicy.File(name,file.Length);
                var stored=Guid.NewGuid().ToString("N")+Path.GetExtension(name).ToLowerInvariant();var path=WorkCollaborationPolicy.FilePath(LibraryStorage,stored);rollback.Add(path);
                await using(var stream=System.IO.File.Create(path))await file.CopyToAsync(stream,ct);
                db.WorkTaskAttachments.Add(new(){WorkTaskId=target.Id,UploadedByEmployeeId=actor,OriginalName=name,StoredName=stored,Size=file.Length,ContentType=WorkCollaborationPolicy.Mime(name)});
            }
        }
        if(form.PersonalGroupId is int group)foreach(var child in children)db.WorkPersonalGroupTasks.Add(new(){WorkPersonalGroupId=group,WorkTaskId=child.Id});
        foreach(var target in mapping.Values){var files=db.WorkTaskAttachments.Local.Where(a=>a.WorkTaskId==target.Id).ToArray();if(files.Length>10 || files.Sum(a=>a.Size)>20971520)throw new RequestRuleException("Mỗi công việc chỉ được có tối đa 10 tài liệu / 20 MB.");}
        await db.SaveChangesAsync(ct);
    }
}
