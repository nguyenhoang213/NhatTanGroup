using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;
public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveCollaborationAsync(EndpointEntryV2 entry,IReadOnlyDictionary<string,object?> args,AccountStateV2 actor,CancellationToken ct)
    {
        EndpointResolutionV2 Deny(string reason)=>new(false,reason,[],[]);
        if(actor.EmployeeId is not int employee || !actor.EmployeeActive)return Deny("ActiveEmployeeRequired");
        object? Arg(string name)=>args.FirstOrDefault(p=>p.Key.Equals(name,StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string name)=>int.TryParse(Arg(name)?.ToString(),out var value)?value:null;
        var codes=new HashSet<string>{"PersonalWorkTasks.View"};var own=new AuthorizationResourceV2(employee,actor.BranchId,actor.DepartmentId);
        var workspaceId=Number("workspaceId");var id=Number("id");
        if(entry.Action=="SaveWorkPreferences")codes.Add("PersonalWorkTasks.SavePreference");
        if(entry.Action is "RestoreTask" or "RestoreTaskDetail"){
            var taskId=entry.Action=="RestoreTask"?id:Number("taskId");var archived=entry.Action=="RestoreTask";
            var task=await db.WorkTasks.Where(WorkWorkspaceAccess.ReadPredicate(employee,archived)).Include(t=>t.Participants).SingleOrDefaultAsync(t=>t.Id==taskId && t.IsArchived==archived,ct);if(task==null)return Deny("WorkTaskNotFound");
            workspaceId=task.WorkspaceId;
            if(Arg("rowVersion")?.ToString()!=Convert.ToBase64String(task.RowVersion))return Deny("WorkTaskVersionConflict");
            if(archived){codes.Add("PersonalWorkTasks.Restore");if(task.CreatedByEmployeeId!=employee && !(task.WorkspaceId.HasValue && await WorkWorkspaceAccess.Memberships(db,employee).AnyAsync(w=>w.Id==task.WorkspaceId && (w.OwnerEmployeeId==employee || w.Members.Any(m=>m.EmployeeId==employee && m.IsActive && m.Role==WorkWorkspaceRole.Manager)),ct)))return Deny("RestoreOrganizerRequired");}
            else{
                var kind=Arg("kind")?.ToString();if(kind is not ("file" or "checklist"))return Deny("RestoreKindInvalid");codes.Add("PersonalWorkTasks."+(kind=="file"?"Attach":"Checklist"));
                if(task.CreatedByEmployeeId!=employee && task.AssignedToEmployeeId!=employee && !task.Participants.Any(p=>p.EmployeeId==employee && p.Role==WorkTaskParticipantRole.Collaborator))return Deny("WorkTaskOperationRelationshipMismatch");
            }
        }
        if(entry.Action is "DownloadWorkspaceDocument" or "SetWorkspaceDocumentState"){
            var document=await db.WorkWorkspaceDocuments.AsNoTracking().SingleOrDefaultAsync(d=>d.Id==id,ct);if(document==null)return Deny("DocumentNotFound");workspaceId=document.WorkspaceId;
            if(entry.Action=="DownloadWorkspaceDocument" && document.IsArchived)return Deny("DocumentNotFound");
            if(entry.Action=="SetWorkspaceDocumentState" && Arg("rowVersion")?.ToString()!=Convert.ToBase64String(document.RowVersion))return Deny("WorkTaskVersionConflict");
        }
        if(workspaceId.HasValue){
            var source=await WorkWorkspaceAccess.Memberships(db,employee).Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==workspaceId,ct);if(source==null)return Deny("WorkspaceMembershipRequired");codes.Add("PersonalWorkTasks.SharedView");
            if(entry.Action is "UploadWorkspaceDocument" or "SetWorkspaceDocumentState"){
                if(source.IsArchived || !WorkWorkspaceAccess.CanManage(source,employee))return Deny("WorkspaceManagerRequired");codes.Add("PersonalWorkspaces.ManageDocuments");
                if(Arg("workspaceVersion")?.ToString()!=Convert.ToBase64String(source.RowVersion))return Deny("WorkTaskVersionConflict");
            }
            if(entry.Action=="DownloadWorkspaceDocument"){codes.Add("PersonalWorkTasks.Download");if(!WorkWorkspaceConfigurationPolicy.Allows(source,employee,"Download"))return Deny("WorkspaceCapabilityDenied");}
            if(entry.Action=="RestoreTaskDetail" && !WorkWorkspaceConfigurationPolicy.Allows(source,employee,Arg("kind")?.ToString()=="file"?"Attach":"Checklist"))return Deny("WorkspaceCapabilityDenied");
        }else if(entry.Action is "UploadWorkspaceDocument" or "SetWorkspaceDocumentState" or "DownloadWorkspaceDocument")return Deny("WorkspaceRequired");
        return new(true,"CollaborationSourceAndOwnerResolved",codes.ToArray(),[own]);
    }
}
