using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Services.AuthorizationV2;

// Transition policy: relax only collections with server-side query predicates. Shared catalog writes remain All.
public static class AuthorizationRuntimePolicyV2
{
    public static async Task<EndpointResolutionV2> ResolveAsync(ApplicationDbContext db, EndpointEntryV2 entry,
        IDictionary<string, object?> args, AuthorizationStateV2 state, EndpointResolutionV2 rule, CancellationToken ct)
    {
        var template = EndpointRegistryV2.Template(entry);
        object? Arg(string name) => args.FirstOrDefault(a => a.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
        if (rule.Guard == false && rule.Reason == "NotCurrentWorkflowApprover" &&
            int.TryParse(Arg("id")?.ToString(), out var completedId))
        {
            var operation = template.Family == "ProfileReview" ? entry.Action.ToLowerInvariant() : Arg("actionName")?.ToString()?.ToLowerInvariant();
            if (operation is "approve" or "reject")
            {
                var status = operation == "approve" ? ApprovalInstanceStatus.Approved : ApprovalInstanceStatus.Rejected;
                var logAction = operation == "approve" ? "Approve" : "Reject";
                var completed = db.ApprovalInstances.Where(i => template.Family == "ProfileReview" ? i.EmployeeChangeRequestId == completedId : i.WorkRequestId == completedId);
                var module = await completed.Where(i => i.Status == status && i.ActionLogs.Any(l => l.ActorUserId == state.Account.UserId &&
                    l.StepOrder == i.TotalSteps && l.Action == logAction)).Select(i => i.RequestTypeCode).SingleOrDefaultAsync(ct);
                var type = module is null ? null : ApprovalRequestTypes.Find(module);
                if (type is not null) return new(true, "ExactCompletedDecisionReplay", [type.ViewPermission, operation == "approve" ? type.ApprovePermission : type.RejectPermission], []);
            }
        }
        if (rule.Guard != true || rule.System) return rule;
        if (template.Family == "Inbox" && template.Operation == "Reassign") rule = rule with { Permissions = ["ApprovalWorkflows.Reassign"] };
        EndpointResolutionV2 Denied(string reason) => new(false, reason, [], []);
        var relax = template.Family switch
        {
            "Employee" => true,
            "Contract" => true,
            "Candidate" => true,
            "Accounts" => true,
            "Branch" => template.Operation != "Create",
            "Schedule" => true,
            "Department" or "Catalog" or "CatalogForm" or "Shift" => template.Operation == "View",
            "LeaveCatalog" => template.Operation is "View" or "Balances" or "SetBalance",
            "ProfileReview" => entry.Action == "Index",
            _ => false
        };
        if (relax) rule = rule with { CompanyBoundary = false };
        if (template.Operation == "Geo")
        {
            return new(true, "GeographyLookupForAuthorizedForm", [], [])
            { AnyPermissions = ["Employees.Create", "Employees.Edit", "Candidates.Create", "Candidates.Edit", "PersonalProfile.RequestChange"] };
        }
        if (template.Family == "Accounts" && entry.Action != "Index")
        {
            var id = Arg("id")?.ToString() ?? args.Values.OfType<EditAccountViewModel>().SingleOrDefault()?.UserId;
            if (entry.Action == "ResetPassword")
            {
                if (id == state.Account.UserId) return Denied("UseOwnPasswordChange");
                if (!state.Account.VerifiedSuperAdmin && await db.UserRoles.AsNoTracking()
                    .AnyAsync(link => link.UserId == id && db.Roles.Any(role => role.Id == link.RoleId && role.NormalizedName == "SUPERADMIN"), ct))
                    return Denied("ProtectedSuperAdminPassword");
            }
            var target = id is null ? null : await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.Id == id)
                .Select(u => new { u.EmployeeID, Branch = u.Employee == null ? null : u.Employee.BranchID,
                    Department = u.Employee == null ? null : u.Employee.DepartmentID }).SingleOrDefaultAsync(ct);
            var resources = new List<AuthorizationResourceV2>();
            if (entry.Action != "Create")
            {
                if (target is null) return Denied("AccountNotFound");
                if (entry.Action == "ResetPassword" && !state.Account.VerifiedSuperAdmin &&
                    await NhatTanHRM.Services.RequestApprovalAccess.IsProtectedEmployee(db, target.EmployeeID))
                    return Denied("ProtectedEmployeePassword");
                if (target.EmployeeID is null && !state.Account.VerifiedSuperAdmin) return Denied("ServiceAccountRequiresSuperAdmin");
                resources.Add(new(target.EmployeeID, target.Branch, target.Department));
            }
            if (entry.Verb == "POST" && entry.Action is "Create" or "Edit")
            {
                var form = args.Values.OfType<CreateAccountViewModel>().Select(f => f.EmployeeID)
                    .Concat(args.Values.OfType<EditAccountViewModel>().Select(f => f.EmployeeID)).FirstOrDefault();
                if (form is null && !state.Account.VerifiedSuperAdmin) return Denied("EmployeeRequired");
                var employee = await db.Employees.IgnoreQueryFilters().Where(e => e.EmployeeID == form)
                    .Select(e => new AuthorizationResourceV2(e.EmployeeID, e.BranchID, e.DepartmentID)).SingleOrDefaultAsync(ct);
                if (employee is not null) resources.Add(employee);
            }
            rule = rule with { Resources = resources.ToArray() };
        }
        if (template.Family == "LeaveCatalog" && template.Operation == "SetBalance" &&
            int.TryParse(Arg("employeeId")?.ToString(), out var balanceEmployee))
        {
            var resource = await db.Employees.IgnoreQueryFilters().Where(e => e.EmployeeID == balanceEmployee)
                .Select(e => new AuthorizationResourceV2(e.EmployeeID, e.BranchID, e.DepartmentID)).SingleOrDefaultAsync(ct);
            if (resource is null) return Denied("EmployeeNotFound");
            rule = rule with { Resources = [resource] };
        }
        if (template.Family == "Schedule" && entry.Verb == "POST" && entry.Action is "Plan" or "SaveBatch")
        {
            try
            {
                var drafts = await db.ScheduleReviewItems.AsNoTracking().Where(i => i.Review.Status == ScheduleReviewStatus.Draft || i.Review.Status == ScheduleReviewStatus.Submitted || i.Review.Status == ScheduleReviewStatus.Confirmed).ToListAsync(ct);
                var planner = new WorkSchedulePlanner(db, drafts);
                var plan = entry.Action == "SaveBatch" && args.Values.OfType<ScheduleBatchEdit[]>().SingleOrDefault() is { } edits
                    ? await planner.BuildBatchAsync(edits, ct)
                    : args.Values.OfType<ScheduleCommand>().SingleOrDefault() is { } command ? await planner.BuildAsync(command, ct) : null;
                if (plan is null) return Denied("ScheduleFormMissing");
                var rows = plan.Changes.SelectMany(c => new[] { c.Before, c.After }).OfType<WorkSchedule>().ToArray();
                var ids = rows.Select(r => r.EmployeeId).Distinct().ToArray();
                var departments = await db.Employees.IgnoreQueryFilters().Where(e => ids.Contains(e.EmployeeID))
                    .ToDictionaryAsync(e => e.EmployeeID, e => e.DepartmentID, ct);
                rule = rule with { Resources = rows.Select(r => new AuthorizationResourceV2(r.EmployeeId, r.BranchId,
                    departments.GetValueOrDefault(r.EmployeeId))).Distinct().ToArray() };
                if(SchedulePastEditAccess.EntirelyPast(plan.Changes,SchedulePastEditAccess.Today)){
                    var assigned=true;
                    foreach(var branch in rows.Select(r=>r.BranchId).Distinct())
                        if(!await SchedulePastEditAccess.IsConfiguredLevel2(db,state.Account.UserId,branch,ct)){assigned=false;break;}
                    if(assigned){
                        var ordinary=rule;
                        var approver=rule with { Reason="PastScheduleBranchLevel2",Permissions=["Schedules.View","Schedules.Approve"] };
                        rule=new(true,"PastScheduleEditChoices",[],[]){Choices=[ordinary,approver]};
                    }
                }
            }
            catch (ArgumentException) { return Denied("InvalidSchedulePlan"); }
        }
        return rule;
    }
}
