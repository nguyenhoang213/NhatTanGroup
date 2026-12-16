using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveRepeatingAsync(EndpointEntryV2 entry,IReadOnlyDictionary<string,object?> args,AccountStateV2 actor,CancellationToken ct)
    {
        EndpointResolutionV2 Deny(string reason)=>new(false,reason,[],[]);
        if(actor.EmployeeId is not int employee || !actor.EmployeeActive)return Deny("ActiveEmployeeRequired");
        object? Arg(string name)=>args.FirstOrDefault(p=>p.Key.Equals(name,StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string name)=>int.TryParse(Arg(name)?.ToString(),out var id)?id:null;
        long? Long(string name)=>long.TryParse(Arg(name)?.ToString(),out var id)?id:null;
        var own=new AuthorizationResourceV2(employee,actor.BranchId,actor.DepartmentId);var codes=new HashSet<string>{"PersonalWorkTasks.View"};
        var form=args.Values.OfType<WorkTaskSpawnModel>().SingleOrDefault();var templateForm=args.Values.OfType<WorkTemplateSaveModel>().SingleOrDefault();
        if(entry.Action is "SaveRecurring" or "PreviewRecurring"){
            var draft=args.Values.OfType<WorkRecurringDraftModel>().SingleOrDefault();if(draft==null)return Deny("RecurringDraftRequired");
            codes.Add("PersonalWorkTasks.Create");
            if(draft.Id.HasValue && !await db.WorkRecurringSchedules.AnyAsync(s=>s.Id==draft.Id && s.OwnerUserId==actor.UserId && s.OwnerEmployeeId==employee && !s.IsArchived,ct))return Deny("ScheduleOwnerRequired");
            if(draft.WorkspaceId.HasValue){
                if(!await WorkWorkspaceAccess.Memberships(db,employee).AnyAsync(w=>w.Id==draft.WorkspaceId,ct))return Deny("WorkspaceMembershipRequired");
                codes.Add("PersonalWorkTasks.SharedView");codes.Add("PersonalWorkTasks.SharedCreate");
            }
            return new(true,"RecurringDefinitionRevalidatedInsideTransaction",codes.ToArray(),[own]);
        }
        if(entry.Action=="Repeating"){
            var workspaceId=Number("workspaceId");
            if(workspaceId.HasValue){if(!await WorkWorkspaceAccess.Memberships(db,employee).AnyAsync(w=>w.Id==workspaceId,ct))return Deny("WorkspaceMembershipRequired");codes.Add("PersonalWorkTasks.SharedView");}
            return new(true,"RepeatingCollectionsFilteredBeforeDisclosure",codes.ToArray(),[own]);
        }
        if(entry.Action is "CopyTask" or "SaveTemplate" or "TemplateVersion" or "PreviewSchedule" || entry.Action=="Schedule" && (entry.Verb=="POST" || Number("id")==null))codes.Add("PersonalWorkTasks.Create");
        WorkTaskTemplateVersion? version=null;int? sourceId=templateForm?.SourceTaskId??form?.SourceTaskId??Number("sourceTaskId");
        var versionId=form?.TemplateVersionId??Long("templateVersionId")??Long("versionId");
        var id=Number("id");
        if(entry.Action is "ChangeSchedule" or "Schedule"){
            var scheduleId=(form as WorkRecurringScheduleModel)?.Id??id;
            if(scheduleId.HasValue){
                var schedule=await db.WorkRecurringSchedules.AsNoTracking().SingleOrDefaultAsync(s=>s.Id==scheduleId && s.OwnerUserId==actor.UserId && s.OwnerEmployeeId==employee,ct);
                if(schedule==null)return Deny("ScheduleOwnerRequired");
                if(entry.Verb=="POST" && (form as WorkRecurringScheduleModel)?.RowVersion!=Convert.ToBase64String(schedule.RowVersion) && Arg("rowVersion")?.ToString()!=Convert.ToBase64String(schedule.RowVersion))return Deny("WorkTaskVersionConflict");
                if(schedule.DestinationWorkspaceId.HasValue){
                    codes.Add("PersonalWorkTasks.SharedView");if(!await WorkWorkspaceAccess.Memberships(db,employee).AnyAsync(w=>w.Id==schedule.DestinationWorkspaceId,ct))return Deny("WorkspaceMembershipRequired");
                }
                versionId=schedule.TemplateVersionId;
                if(entry.Action=="ChangeSchedule" && Arg("command")?.ToString() is "resume" or "now" or "regenerate")codes.Add("PersonalWorkTasks.Create");
                if(schedule.BlueprintJson!=null)return new(true,"IndependentScheduleOwnerWithCommandRevalidation",codes.ToArray(),[own]);
            }
        }
        if(entry.Action=="ArchiveTemplate"){
            var template=await db.WorkTaskTemplates.AsNoTracking().SingleOrDefaultAsync(t=>t.Id==id && t.OwnerUserId==actor.UserId && t.OwnerEmployeeId==employee,ct);if(template==null)return Deny("TemplateOwnerRequired");
            if(Arg("rowVersion")?.ToString()!=Convert.ToBase64String(template.RowVersion))return Deny("WorkTaskVersionConflict");
            versionId=await db.WorkTaskTemplateVersions.Where(v=>v.TemplateId==template.Id && v.Version==template.CurrentVersion).Select(v=>(long?)v.Id).SingleAsync(ct);
        }
        if(versionId.HasValue){
            version=await db.WorkTaskTemplateVersions.AsNoTracking().Include(v=>v.Template).SingleOrDefaultAsync(v=>v.Id==versionId,ct);if(version==null)return Deny("TemplateVersionNotFound");
            if(version.Template.IsArchived && entry.Action is not ("ArchiveTemplate" or "ChangeSchedule") && !(entry.Action=="Schedule" && entry.Verb=="GET"))return Deny("TemplateArchived");
            sourceId=version.Template.SourceTaskId;
        }
        if(entry.Action=="CopyTask" && sourceId==null)sourceId=id;
        if(sourceId==null)return Deny("BlueprintSourceRequired");
        var source=await WorkWorkspaceAccess.Readable(db,employee).AsNoTracking().SingleOrDefaultAsync(t=>t.Id==sourceId,ct);if(source==null)return Deny("WorkTaskNotFound");
        WorkWorkspace? workspace=null;
        if(source.WorkspaceId.HasValue){
            codes.Add("PersonalWorkTasks.SharedView");workspace=await WorkWorkspaceAccess.Memberships(db,employee).AsNoTracking().Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==source.WorkspaceId,ct);if(workspace==null)return Deny("WorkspaceMembershipRequired");
        }
        if(version!=null){
            WorkTaskBlueprint blueprint;
            try{blueprint=WorkTaskBlueprintPolicy.Read(version.BlueprintJson);}catch(RequestRuleException){return Deny("BlueprintInvalid");}
            if(WorkTaskBlueprintPolicy.Hash(version.BlueprintJson)!=version.ContentHash || blueprint.SourceWorkspaceId!=source.WorkspaceId || !WorkTaskBlueprintPolicy.CanRead(blueprint,employee,workspace))return Deny("BlueprintAudienceDenied");
            var sourceIds=blueprint.Nodes.Select(n=>n.SourceTaskId).ToArray();
            if(await WorkWorkspaceAccess.Readable(db,employee).CountAsync(t=>sourceIds.Contains(t.Id) && t.WorkspaceId==source.WorkspaceId,ct)!=sourceIds.Length)return Deny("BlueprintSourceRevoked");
        }
        if(entry.Action=="SaveTemplate" && (templateForm?.TemplateId??Number("templateId")) is int templateId &&
           !await db.WorkTaskTemplates.AnyAsync(t=>t.Id==templateId && t.OwnerUserId==actor.UserId && t.OwnerEmployeeId==employee && t.SourceTaskId==source.Id && !t.IsArchived,ct))return Deny("TemplateOwnerRequired");
        if(entry.Verb=="POST" && form?.DestinationWorkspaceId is int destinationId){
            var destination=await WorkWorkspaceAccess.Memberships(db,employee).Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==destinationId,ct);
            if(destination==null || !WorkWorkspaceConfigurationPolicy.Allows(destination,employee,"Create"))return Deny("WorkspaceCapabilityDenied");
            codes.Add("PersonalWorkTasks.SharedView");codes.Add("PersonalWorkTasks.SharedCreate");
        }
        return new(true,"BlueprintSourceResolvedAndCommandRevalidatesTreeAndTargets",codes.ToArray(),[own]);
    }
}
