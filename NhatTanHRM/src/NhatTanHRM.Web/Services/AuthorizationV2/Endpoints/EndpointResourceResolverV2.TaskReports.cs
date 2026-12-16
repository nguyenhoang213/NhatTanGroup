using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;
public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveTaskReportsAsync(EndpointEntryV2 entry,IReadOnlyDictionary<string,object?> args,AccountStateV2 actor,CancellationToken ct)
    {
        EndpointResolutionV2 Deny(string reason)=>new(false,reason,[],[]);
        if(actor.EmployeeId is not int employee || !actor.EmployeeActive)return Deny("ActiveEmployeeRequired");
        var form=args.Values.OfType<WorkReportFormModel>().SingleOrDefault();var submission=args.Values.OfType<WorkReportSubmissionModel>().SingleOrDefault();
        var taskId=form?.TaskId??submission?.TaskId??(int.TryParse(args.FirstOrDefault(a=>a.Key.Equals("taskId",StringComparison.OrdinalIgnoreCase)).Value?.ToString(),out var id)?id:0);
        var task=await (entry.Verb=="POST"?WorkWorkspaceAccess.Writable(db,employee):WorkWorkspaceAccess.Readable(db,employee)).AsNoTracking().SingleOrDefaultAsync(t=>t.Id==taskId,ct);
        if(task==null)return Deny("WorkTaskNotFound");
        var source=task.WorkspaceId.HasValue?await WorkWorkspaceAccess.Memberships(db,employee).Include(w=>w.Members).Include(w=>w.Settings).SingleOrDefaultAsync(w=>w.Id==task.WorkspaceId,ct):null;
        var operation=entry.Action=="SaveReportForm"?"ReportForm":entry.Action=="SubmitStructuredReport"?"SubmitResult":"Report";
        if(task.WorkspaceId.HasValue && (source==null || !WorkWorkspaceConfigurationPolicy.Allows(source,employee,operation)))return Deny("WorkspaceCapabilityDenied");
        var version=form?.RowVersion??submission?.RowVersion??args.FirstOrDefault(a=>a.Key.Equals("rowVersion",StringComparison.OrdinalIgnoreCase)).Value?.ToString();
        if(entry.Verb=="POST" && version!=Convert.ToBase64String(task.RowVersion))return Deny("WorkTaskVersionConflict");
        if(entry.Action=="SaveReportForm" && task.CreatedByEmployeeId!=employee || entry.Action=="SubmitStructuredReport" && task.AssignedToEmployeeId!=employee)return Deny("WorkTaskRelationshipMismatch");
        var codes=new List<string>{"PersonalWorkTasks.View",entry.Action=="SaveReportForm"?"PersonalWorkTasks.ManageReportForms":entry.Action=="SubmitStructuredReport"?"PersonalWorkTasks.SubmitResult":"PersonalWorkTasks.Report"};
        if(task.WorkspaceId.HasValue)codes.Add("PersonalWorkTasks.SharedView");if(entry.Action=="ExportChildReport")codes.Add("PersonalWorkTasks.Export");
        return new(true,"WorkTaskReportResolved",codes.ToArray(),[new(employee,actor.BranchId,actor.DepartmentId)]);
    }
}
