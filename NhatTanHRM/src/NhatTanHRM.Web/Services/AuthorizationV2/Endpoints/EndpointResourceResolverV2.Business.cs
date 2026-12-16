using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed partial class EndpointResourceResolverV2
{
    private async Task<EndpointResolutionV2?> ResolveBusinessAsync(EndpointEntryV2 entry,
        IReadOnlyDictionary<string, object?> args, AccountStateV2 actor, CancellationToken ct)
    {
        var policy = EndpointRegistryV2.Template(entry);
        object? Arg(string name) => args.SingleOrDefault(p => p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string name) => int.TryParse(Arg(name)?.ToString(), out var n) ? n : null;
        int? FormId() => args.Values.Select(v => v?.GetType().GetProperty("Id")?.GetValue(v))
            .Select(v => int.TryParse(v?.ToString(), out var n) ? (int?)n : null).FirstOrDefault(v => v.HasValue);
        EndpointResolutionV2 Result(string code, AuthorizationResourceV2[]? resources = null, bool? company = null) =>
            new(true, "Resolved", [code], resources ?? [], company ?? policy.CompanyBoundary);
        EndpointResolutionV2 Deny(string reason) => new(false, reason, [], []);
        var id = Number("id") ?? FormId();
        switch (policy.Family)
        {
            case "Workspace": return await ResolveWorkspaceAsync(entry,args,actor,ct);
            case "MyWork": return await ResolveMyWorkAsync(entry, args, actor, ct);
            case "Request":
            case "Explanation":
            case "ProfileReview":
            case "Inbox": return await ResolveApprovalAsync(entry, args, actor, ct);
            case "Branch":
            {
                if (policy.Operation == "Create") return Result("Branches.Create", company: true);
                if (entry.Action == "Index") return Result("Branches.View", company: true);
                if (entry.Action == "Workflows" && id is null) return Result("ApprovalWorkflows.View", company: false);
                if (id is not > 0 || !await db.Branches.AsNoTracking().AnyAsync(b => b.BranchId == id, ct))
                    return Deny("BranchNotFound");
                var code = policy.Operation switch
                {
                    "WorkflowView" => "ApprovalWorkflows.View", "WorkflowEdit" => "ApprovalWorkflows.Edit",
                    _ => "Branches." + policy.Operation
                };
                // Workflow eligibility/validation stays with the workflow service; this resolves the branch authorization.
                return Result(code, [new(null, id)], company: false);
            }
            case "Department":
                // Departments have no branch FK. A department-only resource cannot satisfy OwnDepartment's branch pair.
                return Result("Departments." + policy.Operation, company: true);
            case "Shift":
                if (policy.Operation == "Form" && entry.Verb == "GET" && id is > 0 &&
                    bool.TryParse(Arg("copy")?.ToString(), out var copyShift) && copyShift)
                    return new(true, "CopyShiftRequiresReadAndCreate", ["Shifts.View", "Shifts.Create"], [], CompanyBoundary: true);
                return Result("Shifts." + (policy.Operation == "Form" ? id is > 0 ? "Edit" : "Create" : policy.Operation), company: true);
            case "Schedule":
                // Legacy schedule endpoints are company-wide, including history and the complete batch.
                // Until query migration, never claim a narrow scope can access the unfiltered query.
                return Result("Schedules." + policy.Operation, company: true);
            case "ManagedAttendance":
            {
                AuthorizationResourceV2[] resources = [];
                if (entry.Action == "Details")
                {
                    var employeeId = Number("employeeId");
                    var resource = await db.Employees.AsNoTracking().Where(e => e.EmployeeID == employeeId)
                        .Select(e => new AuthorizationResourceV2(e.EmployeeID, e.BranchID, e.DepartmentID)).SingleOrDefaultAsync(ct);
                    if (resource is null) return Deny("EmployeeNotFound");
                    resources = [resource];
                }
                else if (Number("branchId") is int branch) resources = [new(null, branch)];
                return Result("ManagedAttendance.View", resources, false) with
                    { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] };
            }
            case "WorkReports":
            {

                var report=args.Values.OfType<WorkspaceReportFilter>().SingleOrDefault()??new(){Mode=Arg("mode")?.ToString()??"management"};
                if(report.Mode is not ("personal" or "workspace" or "management"))return Deny("InvalidReportMode");
                var personal=report.Mode!="management";
                var codes=entry.Action=="Export"?new[]{personal?"PersonalWorkTasks.Report":"WorkReports.View",personal?"PersonalWorkTasks.Export":"WorkReports.Export"}:new[]{personal?"PersonalWorkTasks.Report":"WorkReports.View"};
                return new(true,"ReportSourceScopeAndPrivacyCheckedInQuery",codes,personal?[new(actor.EmployeeId,actor.BranchId,actor.DepartmentId)]:[]);
            }
            case "WorkManagement":
            {
                if (entry.Action is "Index" or "SaveDashboard") return Result("WorkManagement.View", company: false);
                if (entry.Action == "Export") return new(true,"ManagedTaskExport",["WorkManagement.View","WorkReports.Export"],[]);
                var task = await db.WorkTasks.Where(actor.VerifiedSuperAdmin && actor.EmployeeId==null?WorkTaskAnalyticsQuery.PublicWork(true):WorkWorkspaceAccess.ReadPredicate(actor.EmployeeId ?? -1,true)).AsNoTracking().Where(t => t.Id == id)
                    .Select(t => new { t.CreatedByEmployeeId, t.AssignedToEmployeeId, t.BranchId, t.DepartmentId, t.WorkspaceId, t.RowVersion, t.IsArchived, ArchivedSource = t.Workspace != null && t.Workspace.IsArchived }).SingleOrDefaultAsync(ct);
                if (task is null) return Deny("WorkTaskNotFound");
                var resources = new[] { new AuthorizationResourceV2(task.CreatedByEmployeeId, task.BranchId, task.DepartmentId) };
                if (policy.Operation == "Delete") {
                    if(task.ArchivedSource) return Deny("WorkspaceArchived");
                    if(task.WorkspaceId.HasValue){
                        var source=await db.WorkWorkspaces.Include(w=>w.Members).Include(w=>w.Settings).SingleAsync(w=>w.Id==task.WorkspaceId,ct);
                        if(!WorkWorkspaceConfigurationPolicy.Allows(source,actor.EmployeeId??-1,"Delete"))return Deny("WorkspaceCapabilityDenied");
                    }
                    if(Arg("rowVersion")?.ToString()!=Convert.ToBase64String(task.RowVersion)) return Deny("WorkTaskVersionConflict");
                    return Result("WorkManagement.Delete", resources, false);
                }
                return Result("WorkManagement.View", resources, false) with
                {
                    // View permits creator OR assignee, deletion permits creator only.
                    AlternativeResources = [new(task.AssignedToEmployeeId, task.BranchId, task.DepartmentId)],
                    Requirements = task.IsArchived || task.ArchivedSource?[new(true,"ArchivedWorkAccess",["WorkManagement.Delete"],resources)]:[]
                };
            }
            case "Candidate":
            {
                if (policy.Operation == "ConvertToProbation")
                {
                    if (!await db.CandidateApplicants.AsNoTracking().AnyAsync(c => c.Id == id, ct)) return Deny("CandidateNotFound");
                    var sourceBranches = await db.CandidateApplicantBranches.AsNoTracking().Where(b => b.CandidateApplicantId == id)
                        .Select(b => new AuthorizationResourceV2(null, b.BranchId, null)).ToArrayAsync(ct);
                    var conversion = args.Values.OfType<CandidateProbationForm>().SingleOrDefault();
                    if (entry.Verb == "POST" && (conversion == null || conversion.Id != id)) return Deny("CandidateConversionIdMismatch");
                    return new(true, "CandidateReadEditAndEmployeeCreation", ["Candidates.View", "Candidates.Edit"], sourceBranches, CompanyBoundary: sourceBranches.Length == 0)
                    { Requirements = [new(true, "ProposedEmployeeScope", ["Employees.Create"], conversion == null ? [] : [new(null, conversion.BranchId, conversion.DepartmentId)])
                        { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches, DataScopeV2.OwnDepartment] }] };
                }
                if (policy.Operation is "Geo" or "Export" || entry.Action == "Index")
                    return Result("Candidates." + (policy.Operation == "Geo" ? "View" : policy.Operation), company: true);
                var form = args.Values.OfType<CandidateApplicantForm>().SingleOrDefault();
                if (policy.Operation == "Create")
                {
                    if (entry.Verb == "GET") return Result("Candidates.Create", company: false) with
                        { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] };
                    if (form is null) return new(null, "CandidateFormMissing", [], []);
                    if (form.BranchIds.Count == 0) return Deny("CandidateBranchesRequired");
                    return Result("Candidates.Create", form.BranchIds.Distinct().Select(b => new AuthorizationResourceV2(null, b)).ToArray(), false);
                }
                // Existing candidate actions use the legacy company boundary. Include persisted branches,
                // and every submitted branch on edit; client parent/branch IDs never replace persisted ones.
                if (!await db.CandidateApplicants.AsNoTracking().AnyAsync(c => c.Id == id, ct)) return Deny("CandidateNotFound");
                var branches = await db.CandidateApplicantBranches.AsNoTracking().Where(b => b.CandidateApplicantId == id)
                    .Select(b => b.BranchId).ToListAsync(ct);
                if (entry.Verb == "POST" && policy.Operation == "Edit")
                {
                    if (form is null) return new(null, "CandidateFormMissing", [], []);
                    branches.AddRange(form.BranchIds);
                }
                return Result("Candidates." + policy.Operation,
                    branches.Distinct().Select(b => new AuthorizationResourceV2(null, b)).ToArray(), true);
            }
            default: return null;
        }
    }
}
