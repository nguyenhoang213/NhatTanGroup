using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveWorkTaskWorkflowAsync(EndpointEntryV2 entry,IReadOnlyDictionary<string,object?> args,AccountStateV2 actor,CancellationToken ct)
    {
        EndpointResolutionV2 Deny(string why)=>new(false,why,[],[]);
        object? Arg(string name)=>args.FirstOrDefault(p=>p.Key.Equals(name,StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string key)=>int.TryParse(Arg(key)?.ToString(),out var n)?n:null;
        if(actor.EmployeeId is not int employee || !actor.EmployeeActive)return Deny("ActiveEmployeeRequired");
        var accept=args.Values.OfType<WorkTaskAcceptanceModel>().SingleOrDefault();var request=args.Values.OfType<WorkTaskOperationalModel>().SingleOrDefault();var decision=args.Values.OfType<WorkTaskDecisionModel>().SingleOrDefault();var status=args.Values.OfType<WorkTaskStatusModel>().SingleOrDefault();
        var id=accept?.TaskId??request?.TaskId??decision?.TaskId??status?.Id??Number("taskId")??Number("id");
        var task=await WorkWorkspaceAccess.Writable(db,employee).AsNoTracking().SingleOrDefaultAsync(t=>t.Id==id,ct);if(task==null)return Deny("WorkTaskNotFound");
        var source=task.WorkspaceId.HasValue?await WorkWorkspaceAccess.Memberships(db,employee).AsNoTracking().Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==task.WorkspaceId,ct):null;
        if(task.WorkspaceId.HasValue && (source==null || source.IsArchived))return Deny("WorkspaceMembershipRequired");
        var version=accept?.RowVersion??request?.RowVersion??decision?.RowVersion??status?.RowVersion??Arg("rowVersion")?.ToString();
        if(entry.Verb=="POST" && version!=Convert.ToBase64String(task.RowVersion))return Deny("WorkTaskVersionConflict");
        string code;
        string? validationError = null;
        switch(entry.Action){
            case "ReassignReviewer":
                if(!task.RequiresReview || !WorkTaskEditingPolicy.CanEdit(task,employee,source) || !WorkTaskEditingPolicy.CanOrganize(task,employee,source))return Deny("ReviewerOrganizerRequired");code="PersonalWorkTasks.Edit";break;
            case "AcceptTask":
                if(task.AssignedToEmployeeId!=employee || task.AcceptanceState!=WorkAcceptanceState.Pending)return Deny("AcceptanceAssigneeRequired");code="PersonalWorkTasks.Accept";break;
            case "ResendAcceptance":
                if(!WorkTaskEditingPolicy.CanEdit(task,employee,source) || !WorkTaskEditingPolicy.CanOrganize(task,employee,source) || task.AcceptanceState!=WorkAcceptanceState.Declined)return Deny("AcceptanceOrganizerRequired");code="PersonalWorkTasks.Edit";break;
            case "WorkflowPeople":
                if(task.AssignedToEmployeeId!=employee)return Deny("AssigneeRequired");code="PersonalWorkTasks.RequestTransfer";break;
            case "RequestOperation":
                var kind=request?.Kind??(Enum.TryParse<WorkOperationalKind>(Arg("Kind")?.ToString(),out var k)?k:0);
                if(!Enum.IsDefined(kind))return Deny("UnknownWorkflowRequest");code=WorkTaskWorkflowService.RequestCode(kind);break;
            case "DecideOperation":case "WithdrawOperation":
                var requestId=decision?.Id??(long.TryParse(Arg("id")?.ToString(),out var rid)?rid:0);
                var record=await db.WorkTaskOperationalRequests.AsNoTracking().SingleOrDefaultAsync(r=>r.Id==requestId && r.WorkTaskId==task.Id,ct);
                if(record==null || record.Status!=WorkOperationalStatus.Pending)return Deny("OperationalRequestNotPending");
                if((decision?.RequestVersion??Arg("RequestVersion")?.ToString())!=Convert.ToBase64String(record.RowVersion))return Deny("WorkTaskVersionConflict");
                if(entry.Action=="WithdrawOperation"){
                    if(record.RequestedByEmployeeId!=employee)return Deny("RequestOwnerRequired");code=WorkTaskWorkflowService.RequestCode(record.Kind);
                }else{
                    if(!WorkTaskWorkflowPolicy.CanDecide(task,source,employee,record.RequestedByEmployeeId,record.Kind))return Deny("OperationalApproverRequired");code=WorkTaskWorkflowService.DecideCode(record.Kind);
                }break;
            case "ChangeStatus":
                var target=status?.Status??(Enum.TryParse<WorkTaskStatus>(Arg("Status")?.ToString(),out var targetValue)?targetValue:(WorkTaskStatus)(-1));
                if(target==task.Status){
                    if(task.AssignedToEmployeeId!=employee)return Deny("AssigneeRequired");
                    try{WorkTaskWorkflowPolicy.StructureChange(task);WorkTaskWorkflowPolicy.Accepted(task);}catch(RequestRuleException error){validationError=error.Message;}
                    code="PersonalWorkTasks.Progress";break;
                }
                // Form rendering has no bound Note/Rating yet. The command checks these required fields on POST.
                var render=task.Status==WorkTaskStatus.PendingReview && target==WorkTaskStatus.Completed;
                try{WorkTaskWorkflowPolicy.Transition(task,employee,target,status?.Note??"render",status?.Rating??(status==null && render?5:null),
                    await db.WorkTaskChecklists.AnyAsync(c=>c.WorkTaskId==task.Id && !c.IsArchived && !c.IsCompleted,ct),
                    await db.WorkTasks.AnyAsync(c=>c.ParentTaskId==task.Id && !c.IsArchived && c.Status!=WorkTaskStatus.Completed && c.Status!=WorkTaskStatus.Cancelled,ct),
                    await db.WorkTaskOperationalRequests.AnyAsync(r=>r.WorkTaskId==task.Id && r.Status==WorkOperationalStatus.Pending,ct));}
                catch(RequestRuleException error){validationError=error.Message;}catch(UnauthorizedAccessException){return Deny("WorkTaskStatusRelationshipMismatch");}
                code=task.Status==WorkTaskStatus.PendingReview?"PersonalWorkTasks.Review":"PersonalWorkTasks.Progress";break;
            default:return Deny("UnknownWorkflowAction");
        }
        return new(true,"WorkTaskWorkflowResolved",[code], [new(employee,actor.BranchId,actor.DepartmentId)]){
            ValidationError=validationError,
            Requirements=[new(true,"SourceView",task.WorkspaceId.HasValue?["PersonalWorkTasks.View","PersonalWorkTasks.SharedView"]:["PersonalWorkTasks.View"],[new(employee,actor.BranchId,actor.DepartmentId)])]};
    }
}
