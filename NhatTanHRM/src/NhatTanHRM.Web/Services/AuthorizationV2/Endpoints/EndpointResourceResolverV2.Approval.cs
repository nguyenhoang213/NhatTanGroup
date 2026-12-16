using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2> ResolveApprovalAsync(EndpointEntryV2 entry,
        IReadOnlyDictionary<string, object?> args, AccountStateV2 actor, CancellationToken ct)
    {
        var policy = EndpointRegistryV2.Template(entry);
        object? Arg(string name) => args.SingleOrDefault(p => p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string name) => int.TryParse(Arg(name)?.ToString(), out var n) ? n : null;
        long? Long(string name) => long.TryParse(Arg(name)?.ToString(), out var n) ? n : null;
        var own = new AuthorizationResourceV2(actor.EmployeeId, actor.BranchId, actor.DepartmentId);
        EndpointResolutionV2 Deny(string reason) => new(false, reason, [], []);
        EndpointResolutionV2 Personal(string code) => actor.EmployeeId is > 0 && actor.EmployeeActive
            ? new(true, "PersonalOwnerPath", [code], [own]) : Deny("ActiveEmployeeRequired");
        EndpointResolutionV2 Management(string code, AuthorizationResourceV2? resource = null) =>
            new(true, "ManagementPath", [code], resource is null ? [] : [resource]);
        EndpointResolutionV2 Assigned(string module, string operation = "View") =>
            new(true, "ExactAssignedResourcePath", operation == "View" ? [module + ".View"] : [module + ".View", module + "." + operation], [])
                { AnyPermissions = operation == "View" ? module is "AttendanceClosing" or "Payroll" or "Schedules" ? [module + ".Approve"] : [module + ".Approve", module + ".Reject"] : [] };
        var operation = policy.Operation;
        var explanationForm = args.Values.OfType<AttendanceExplanationForm>().SingleOrDefault();
        var explanationDecision = args.Values.OfType<AttendanceExplanationDecisionForm>().SingleOrDefault();
        var id = Number("id") ?? explanationDecision?.Id;
        var explanation = policy.Family == "Explanation";
        var profile = policy.Family == "ProfileReview";
        if (policy.Family == "Inbox")
        {
            if (operation == "Queue")
                return new(true, "AssignedQueuePermissionPaths", [], [])
                {
                    Choices = ApprovalRequestTypes.All.Select(type => Assigned(type.ViewPermission[..^5])).ToArray()
                };
            var instanceId = Long("instanceId");
            var inboxInstance = await db.ApprovalInstances.AsNoTracking().Where(i => i.Id == instanceId)
                .Select(i => new { i.BranchId, i.DepartmentId }).SingleOrDefaultAsync(ct);
            return inboxInstance is null ? Deny("ApprovalInstanceNotFound") : Management("ApprovalWorkflows.Reassign", new(null, inboxInstance.BranchId, inboxInstance.DepartmentId));
        }
        if (profile && entry.Action == "Index") return Management("ProfileChanges.View") with { CompanyBoundary = true };
        var requestForm = args.Values.OfType<WorkRequestForm>().SingleOrDefault();
        var kind = explanation ? WorkRequestKind.AttendanceExplanation : Arg("kind") is WorkRequestKind k ? k : requestForm?.Kind ?? WorkRequestKind.Leave;
        if (operation == "Preview") kind = WorkRequestKind.Overtime;
        if (!profile && operation is "Create" or "Preview" || !profile && operation == "Index" && Arg("review") is not true || explanation && operation == "PersonalIndex")
        {
            if (kind is not (WorkRequestKind.Leave or WorkRequestKind.Overtime or WorkRequestKind.AttendanceExplanation)) return Deny("UnknownRequestKind");
            if (explanation && operation == "Create")
            {
                var scheduleId = Long("scheduleId") ?? explanationForm?.WorkScheduleId;
                if (!await db.WorkSchedules.AsNoTracking().AnyAsync(s => s.Id == scheduleId && s.EmployeeId == actor.EmployeeId &&
                    !s.IsDayOff && s.Status == WorkScheduleStatus.Published, ct)) return Deny("ExplanationScheduleOwnerMismatch");
            }
            var module = kind == WorkRequestKind.Leave ? "PersonalLeave" : kind == WorkRequestKind.Overtime ? "PersonalOvertime" : "PersonalAttendanceExplanation";
            return Personal(module + (operation is "Create" or "Preview" ? ".Create" : ".View"));
        }
        if (operation is "Report" or "Export" && !explanation)
            return new EndpointResolutionV2(true, "OvertimeReportPath", operation == "Export" ? ["Overtime.View", "Overtime.Report", "Overtime.Export"] : ["Overtime.View", "Overtime.Report"], []);
        if (operation is "Index" or "Review" or "Export")
        {
            var module = explanation ? "AttendanceExplanation" : kind == WorkRequestKind.Leave ? "Leave" : kind == WorkRequestKind.Overtime ? "Overtime" : null;
            if (module is null) return Deny("UnknownRequestKind");
            if (operation == "Export") return Management(module + ".Export");
            return Management(module + ".View") with { AnyPermissions = [module + ".Approve", module + ".Reject"] };
        }
        if (explanation && operation == "Attachment")
        {
            var fileId = Long("id");
            id = await db.WorkRequestAttachments.AsNoTracking().Where(f => f.Id == fileId && f.WorkRequest.Kind == WorkRequestKind.AttendanceExplanation)
                .Select(f => (int?)f.WorkRequestId).SingleOrDefaultAsync(ct);
            if (id is null) return Deny("ExplanationAttachmentNotFound");
        }
        var target = profile
            ? await db.EmployeeChangeRequests.AsNoTracking().Where(r => r.RequestID == id)
                .Select(r => new ApprovalTarget(r.EmployeeID, r.Employee.BranchID, r.Employee.DepartmentID, WorkRequestKind.Leave,
                    r.Status == "Pending", false)).SingleOrDefaultAsync(ct)
            : await db.WorkRequests.AsNoTracking().Where(r => r.Id == id)
                .Select(r => new ApprovalTarget(r.EmployeeId, r.BranchId, r.Employee.DepartmentID, r.Kind,
                    r.Status == WorkRequestStatus.Pending, r.Status == WorkRequestStatus.Approved && r.PayrollMinutes == null)).SingleOrDefaultAsync(ct);
        if (target is null) return Deny("RequestNotFound");
        if (explanation && target.Kind != WorkRequestKind.AttendanceExplanation || !profile && !explanation && target.Kind is not (WorkRequestKind.Leave or WorkRequestKind.Overtime))
            return Deny("RequestKindMismatch");
        var moduleName = profile ? "ProfileChanges" : target.Kind == WorkRequestKind.Leave ? "Leave" : target.Kind == WorkRequestKind.Overtime ? "Overtime" : "AttendanceExplanation";
        var resource = new AuthorizationResourceV2(target.EmployeeId, target.BranchId, target.DepartmentId);
        var owner = target.EmployeeId == actor.EmployeeId && actor.EmployeeActive;
        var instanceQuery = db.ApprovalInstances.AsNoTracking().Where(i => profile ? i.EmployeeChangeRequestId == id : i.WorkRequestId == id);
        var instance = await instanceQuery.Select(i => new
        {
            i.Status, i.RequesterEmployeeId,
            Participant = i.Steps.Any(s => s.Approvers.Any(a => a.UserId == actor.UserId)),
            Current = i.Steps.Any(s => s.StepOrder == i.CurrentStep && s.Status == ApprovalStepStatus.Pending &&
                s.Approvers.Any(a => a.UserId == actor.UserId && a.EmployeeId == actor.EmployeeId))
        }).SingleOrDefaultAsync(ct);
        if (operation is "Details" or "Evidence" or "Attachment")
        {
            var file = operation is "Evidence" or "Attachment";
            if (!profile && owner) return Personal("Personal" + moduleName + (file ? ".Download" : ".View"));
            if (instance?.Participant == true) return Assigned(moduleName, file ? "Download" : "View");
            return Management(moduleName + (file ? ".Download" : ".View"), resource) with
                { AnyPermissions = !profile && !explanation ? [moduleName + ".Approve", moduleName + ".Reject"] : [] };
        }
        var action = profile ? operation.ToLowerInvariant() : operation == "Confirm" ? "confirm" :
            explanationDecision?.ActionName?.Trim().ToLowerInvariant() ?? Arg("actionName")?.ToString();
        if (action is not ("approve" or "reject" or "cancel" or "adjust" or "confirm")) return Deny("UnknownDecisionAction");
        if (action == "cancel" && owner)
            return target.Pending ? Personal("Personal" + moduleName + ".Cancel") : Deny("RequestNotPending");
        if (owner) return Deny("SelfApprovalForbidden");
        if (instance is not null && action is "approve" or "reject")
        {
            if (!target.Pending || instance.Status != ApprovalInstanceStatus.Pending || !instance.Current || actor.EmployeeId is null)
                return Deny("NotCurrentWorkflowApprover");
            return Assigned(moduleName, action == "approve" ? "Approve" : "Reject");
        }
        if (instance is not null && action == "cancel") return Deny("OnlyRequesterCanCancelWorkflow");
        if (explanation && action == "cancel") return Deny("OnlyOwnerCanCancelExplanation");
        if (action is "approve" or "reject" && !target.Pending) return Deny("RequestNotPending");
        if (action is "adjust" or "confirm" && (target.Kind != WorkRequestKind.Overtime || !target.ApprovedUnconfirmed))
            return Deny("OvertimeNotApprovedOrAlreadyConfirmed");
        var code = action switch { "reject" => "Reject", "cancel" => "Cancel", "confirm" => "Confirm", _ => "Approve" };
        return Management(moduleName + "." + code, resource) with
        {
            Requirements = !profile ? [Management(moduleName + ".View", resource)] : [],
            AnyPermissions = !profile && !explanation ? [moduleName + ".Approve", moduleName + ".Reject"] : []
        };
    }

    private sealed record ApprovalTarget(int EmployeeId, int? BranchId, int? DepartmentId, WorkRequestKind Kind, bool Pending, bool ApprovedUnconfirmed);

}
