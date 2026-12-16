using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveWorkTaskEditingAsync(EndpointEntryV2 entry,IReadOnlyDictionary<string,object?> args,AccountStateV2 actor,CancellationToken ct)
    {
        EndpointResolutionV2 Deny(string reason)=>new(false,reason,[],[]);
        if(actor.EmployeeId is not int employee || !actor.EmployeeActive)return Deny("ActiveEmployeeRequired");
        var own=new AuthorizationResourceV2(employee,actor.BranchId,actor.DepartmentId);
        var operation=entry.Action switch{
            "SetDeadline" or "SaveTaskMetadata" or "DependencyTasks" or "SaveDependency" or "Edit"=>"Edit", "MoveSpace"=>"Edit", "EditChecklist" or "ArchiveChecklist"=>"Checklist",
            "EditComment" or "HideComment" or "MentionPeople"=>"Comment", "ArchiveAttachment"=>"Attach", "Bulk"=>"Bulk",_=>"Unknown"};
        var code=entry.Action=="MoveSpace"?"PersonalWorkTasks.MoveSpace":operation=="Bulk"?"PersonalWorkTasks.View":"PersonalWorkTasks."+operation;
        if(operation=="Bulk")return new(true,"PerItemAuthorizationInWorkTaskEditor",[code],[own]);
        object? Arg(string key)=>args.FirstOrDefault(p=>p.Key.Equals(key,StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string key)=>int.TryParse(Arg(key)?.ToString(),out var n)?n:null;
        var form=args.Values.OfType<WorkTaskEditModel>().SingleOrDefault();var content=args.Values.OfType<WorkTaskContentModel>().SingleOrDefault();
        var metadata=args.Values.OfType<WorkTaskMetadataModel>().SingleOrDefault();
        var deadline=args.Values.OfType<WorkTaskDeadlineModel>().SingleOrDefault();
        var id=deadline?.Id ?? metadata?.TaskId ?? form?.Id ?? content?.TaskId ?? Number("taskId") ?? Number("id");
        if(id==null)return new(null,"WorkTaskIdMissing",[],[]);
        var task=await WorkWorkspaceAccess.Readable(db,employee).AsNoTracking().Include(t=>t.Participants).SingleOrDefaultAsync(t=>t.Id==id,ct);
        if(task==null)return Deny("WorkTaskNotFound");
        var source=task.WorkspaceId.HasValue?await WorkWorkspaceAccess.Memberships(db,employee).AsNoTracking().Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==task.WorkspaceId,ct):null;
        if(task.WorkspaceId.HasValue && (source==null || !WorkWorkspaceConfigurationPolicy.Allows(source,employee,operation)))return Deny("WorkspaceCapabilityDenied");
        if(operation=="Edit" && !WorkTaskEditingPolicy.CanEdit(task,employee,source))return Deny("WorkTaskEditRelationshipMismatch");
        if(entry.Action=="SetDeadline" && task.CreatedByEmployeeId!=employee)return Deny("WorkTaskCreatorRequired");
        if(entry.Action=="MoveSpace" && !WorkTaskEditingPolicy.CanOrganize(task,employee,source))return Deny("WorkTaskOrganizerRequired");
        if(operation is "Checklist" or "Attach" && task.CreatedByEmployeeId!=employee && task.AssignedToEmployeeId!=employee && !task.Participants.Any(p=>p.EmployeeId==employee && p.Role==WorkTaskParticipantRole.Collaborator))return Deny("WorkTaskOperationRelationshipMismatch");
        if(entry.Verb=="POST"){
            var version=deadline?.RowVersion ?? metadata?.RowVersion ?? form?.RowVersion ?? content?.RowVersion ?? Arg("rowVersion")?.ToString();
            if(version!=Convert.ToBase64String(task.RowVersion))return Deny("WorkTaskVersionConflict");
        }
        return new(true,"WorkTaskEditingSourceResolved",[code],[own]){Requirements=[new(true,"TaskSourceView",task.WorkspaceId.HasValue?["PersonalWorkTasks.View","PersonalWorkTasks.SharedView"]:["PersonalWorkTasks.View"],[own])]};
    }
}
