using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed record EndpointResolutionV2(bool? Guard, string Reason, string[] Permissions,
    AuthorizationResourceV2[] Resources, bool CompanyBoundary = false, bool System = false)
{
    public DataScopeV2[] AllowedScopeKinds { get; init; } = [];
    public AuthorizationResourceV2[] AlternativeResources { get; init; } = [];
    public EndpointResolutionV2[] Requirements { get; init; } = [];
    public string[] AnyPermissions { get; init; } = [];
    public EndpointResolutionV2[] Choices { get; init; } = [];
    public string? ValidationError { get; init; }
}

// Resolver reads metadata only. An unresolved business predicate is never reported as Allow or parity.
public sealed partial class EndpointResourceResolverV2(ApplicationDbContext db)
{
    public static readonly IReadOnlySet<string> SupportedFamilies = new HashSet<string>(StringComparer.Ordinal)
    { "Documents", "News", "Account", "System", "Home", "Personal", "PersonalProfile", "Employee", "Education", "Contract", "Catalog", "Accounts",
        "Attendance", "CatalogForm", "LeaveCatalog", "Notifications", "Branch", "Department", "Shift", "Schedule",
        "ManagedAttendance", "AttendanceClosing", "WorkManagement", "WorkReports", "Candidate", "CandidatePublic", "MyWork", "Workspace", "Request", "Explanation", "ProfileReview", "Inbox", "PayrollCatalog", "PayrollSalary", "PayrollBatch", "PayrollPersonal", "PayrollPayment", "PayrollRead", "Executive", "Biometrics" };

    public async Task<EndpointResolutionV2> ResolveAsync(EndpointEntryV2 entry, IReadOnlyDictionary<string, object?> args,
        AccountStateV2 actor, CancellationToken ct = default)
    {
        var policy = EndpointRegistryV2.Template(entry);
        if(policy.Family=="Documents")
            return new(true,"DocumentServiceEnforcesFolderScopeAndVersionOwnership",["Documents.View","Documents."+policy.Operation],[]);
        if(policy.Family=="Biometrics")
            return new(true,"BiometricServiceChecksEmployeeDeviceScopeAndOperationOwner",["Employees.View","Biometrics.View","Biometrics."+policy.Operation],[]);
        if(policy.Family=="Executive")
        {
            var required=new List<string>{"ExecutiveDashboard.View"};
            string? ExecutiveArgument(string name)=>args.FirstOrDefault(p=>p.Key.Equals(name,StringComparison.OrdinalIgnoreCase)).Value?.ToString();
            if(entry.Action=="Block")
            {
                var group=ExecutiveArgument("group");if(group==null||!ExecutiveDashboardService.Groups.ContainsKey(group))return new(false,"InvalidExecutiveGroup",[],[]);
                required.Add(ExecutiveDashboardService.Permission(group));
            }
            if(entry.Action=="Report")required.Add("ExecutiveDashboard.Reports");
            if(entry.Action=="Details")
            {
                var metric=ExecutiveArgument("metric")??"";
                try{required.Add(ExecutiveDashboardService.Permission(ExecutiveDashboardService.DetailGroup(metric)));}
                catch(RequestRuleException){return new(false,"InvalidExecutiveMetric",[],[]);}
            }
            return new(true,"ExecutiveServerScopedQueries",required.ToArray(),[]);
        }
        if (policy.Family == "CandidatePublic") return new(true, "PublicRecruitmentApplication", [], []);
        var managementReport=policy.Family=="WorkReports" &&
            (args.Values.OfType<WorkspaceReportFilter>().SingleOrDefault()?.Mode ?? args.SingleOrDefault(p=>p.Key.Equals("mode",StringComparison.OrdinalIgnoreCase)).Value?.ToString() ?? "management")=="management";
        if (policy.Family is "MyWork" or "WorkManagement" or "WorkReports" or "Workspace" && (actor.EmployeeId is null || !actor.EmployeeActive) && !(managementReport && actor.EmployeeId==null))
        {
            // Verified, unlinked system administrator: public-work observation and own layout only.
            // Private-task relations and every business mutation still require an active employee.
            if(policy.Family=="WorkManagement" && entry.Action=="Index" && actor.VerifiedSuperAdmin)
                return new(true,"WorkManagementObservation",["WorkManagement.View"],[]);
            if(policy.Family=="WorkManagement" && actor.VerifiedSuperAdmin && actor.EmployeeId==null && entry.Action=="SaveDashboard")
                return new(true,"OwnManagementLayout",["WorkManagement.View"],[]);
            if(!(policy.Family=="WorkManagement" && actor.VerifiedSuperAdmin && actor.EmployeeId==null && entry.Action=="Details"))
                return new(false, "ActiveEmployeeRequired", [], []);
        }
        EndpointResolutionV2 Unknown(string reason) => new(null, reason, [], []);
        EndpointResolutionV2 Deny(string reason) => new(false, reason, [], []);
        EndpointResolutionV2 Result(string code, AuthorizationResourceV2? resource = null, bool? company = null) =>
            new(true, "Resolved", [code], resource is null ? [] : [resource], company ?? policy.CompanyBoundary);
        object? Value(object? source, string name) => source?.GetType().GetProperties()
            .SingleOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase) && p.GetIndexParameters().Length == 0)?.GetValue(source);
        object? Arg(string name) => args.SingleOrDefault(p => p.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
        int? Number(string name) => int.TryParse(Arg(name)?.ToString(), out var number) ? number : null;
        int? FormNumber(string name) => args.Values.Select(v => Value(v, name)).Select(v => int.TryParse(v?.ToString(), out var number) ? (int?)number : null).FirstOrDefault(v => v is not null);
        async Task<AuthorizationResourceV2?> Employee(int? id) => id is not > 0 ? null : await db.Employees.AsNoTracking()
            .Where(e => e.EmployeeID == id).Select(e => new AuthorizationResourceV2(e.EmployeeID, e.BranchID, e.DepartmentID)).SingleOrDefaultAsync(ct);
        var id = Number("id");
        var own = new AuthorizationResourceV2(actor.EmployeeId, actor.BranchId, actor.DepartmentId);
        if (policy.SuperAdminBoundary) return new(true, "LegacyUnseededManageCompatibilityBoundary", [], [], System: true);
        switch (policy.Family)
        {
            case "News":
                if (entry.Action is "Edit" or "Publish") return Result("InternalNews." + policy.Operation, null, true);
                return new(true, "NewsRecipientCheckedByController", [], []) { Choices = [Result("PersonalNotifications.View", own, false), Result("InternalNews.Edit", null, true)] };
            case "Schedule":
            {
                var command = args.Values.OfType<ScheduleCommand>().SingleOrDefault();
                var edits = args.Values.OfType<ScheduleBatchEdit[]>().SingleOrDefault();
                var reviewCommand = args.Values.OfType<NhatTanHRM.Controllers.ScheduleReviewCommand>().SingleOrDefault();
                var branches = new HashSet<int>();
                var scopedCopy = command is { Operation: "copy", CopyTarget: "all" or "person", ScheduleId: null, SupportBranchId: null };
                if (command != null)
                {
                    // Zero means no branch filter for these copy modes, not a real branch resource.
                    if (!(scopedCopy && command.BranchId == 0)) branches.Add(command.BranchId);
                    if (command.SupportBranchId is int support) branches.Add(support);
                }
                if (edits != null) foreach (var edit in edits.Where(e => e != null)) branches.Add(edit.BranchId);
                if (Number("branchId") is int branchId) branches.Add(branchId);
                if (entry.Action == "ReviewChanges" && long.TryParse(Arg("id")?.ToString(), out var reviewId))
                {
                    var branch = await db.ScheduleReviews.AsNoTracking().Where(r => r.Id == reviewId).Select(r => (int?)r.BranchId).SingleOrDefaultAsync(ct);
                    if (branch == null) return Deny("ScheduleReviewMissing");
                    branches.Add(branch.Value);
                }
                if (reviewCommand != null)
                {
                    var branch = await db.ScheduleReviews.AsNoTracking().Where(r => r.Id == reviewCommand.Id).Select(r => (int?)r.BranchId).SingleOrDefaultAsync(ct);
                    if (branch == null) return Deny("ScheduleReviewMissing");
                    branches.Add(branch.Value);
                }
                if (branches.Any(b => b <= 0)) return Deny("InvalidScheduleBranch");
                var copyResources = new List<AuthorizationResourceV2>();
                if (command is { Operation: "copy", CopyTarget: not null, ScheduleId: null })
                {
                    if (command.CopyTarget == "person")
                    {
                        var target = await Employee(command.TargetEmployeeId);
                        if (target is null) return Deny("ScheduleCopyTargetMissing");
                        copyResources.Add(target);
                    }
                    if (command.SourceEmployeeId.HasValue)
                    {
                        var source = await Employee(command.SourceEmployeeId);
                        if (source is null) return Deny("ScheduleCopySourceMissing");
                        copyResources.Add(source);
                    }
                }
                return new(true, "ScheduleBranchScope", ["Schedules.View", "Schedules." + policy.Operation],
                    branches.Select(b => new AuthorizationResourceV2(null, b, null)).Concat(copyResources).ToArray())
                { AllowedScopeKinds = command is { Operation: "copy", CopyTarget: "all", ScheduleId: null }
                    ? [DataScopeV2.All] : [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] };
            }
            case "PayrollRead":
            {
                var readRule=Result("Payroll."+policy.Operation,null,false);
                return entry.Controller=="PayrollReports" && entry.Action=="Export"?readRule with{Requirements=[Result("Payroll.Report",null,false)]}:readRule;
            }
            case "PayrollPersonal":
            {
                if(actor.EmployeeId is null || !actor.EmployeeActive)return Deny("ActiveEmployeeRequired");
                var slipId=args.Values.OfType<PayrollPayslipIdentityForm>().SingleOrDefault()?.Id??args.Values.OfType<PayrollPayslipInquiryForm>().SingleOrDefault()?.PayslipId??(long.TryParse(Arg("id")?.ToString(),out var sid)?sid:0);
                if(entry.Action!="Index" && !await db.PayrollPayslips.AsNoTracking().AnyAsync(p=>p.Id==slipId && p.Result.EmployeeId==actor.EmployeeId,ct))return Deny("PayslipOwnerMismatch");
                return Result("PersonalPayroll."+policy.Operation,own,false);
            }
            case "PayrollPayment":
            {
                int? branch=Number("branchId");
                if(args.Values.OfType<PayrollPaymentForm>().SingleOrDefault() is {} payment)
                    branch=await db.PayrollEmployeeResults.AsNoTracking().Where(r=>r.Id==payment.ResultId).Select(r=>(int?)r.BatchVersion.Batch.BranchId).SingleOrDefaultAsync(ct);
                if(entry.Action is "Attach" or "Receipt")
                {
                    var pid=long.TryParse((Arg("paymentId")??Arg("id"))?.ToString(),out var p)?p:0;
                    branch=await db.PayrollPayments.AsNoTracking().Where(r=>r.Id==pid).Select(r=>(int?)r.Result.BatchVersion.Batch.BranchId).SingleOrDefaultAsync(ct);
                }
                if(entry.Action!="Index" && branch is null)return Deny("PayrollPaymentResourceMissing");
                var paymentRule=Result("Payroll."+policy.Operation,branch.HasValue?new(null,branch,null):null,false) with {AllowedScopeKinds=[DataScopeV2.All,DataScopeV2.OwnBranch,DataScopeV2.CustomBranches]};
                return policy.Operation=="Export"?paymentRule with {Requirements=[Result("Payroll.Payments",branch.HasValue?new(null,branch,null):null,false)]}:paymentRule;
            }
            case "PayrollBatch":
            {
                var command = args.Values.OfType<PayrollBatchCommand>().SingleOrDefault();
                int? branch = command?.BranchId ?? Number("branchId");
                if (entry.Action == "Detail" && long.TryParse(Arg("id")?.ToString(),out var resultId))
                    branch = await db.PayrollEmployeeResults.AsNoTracking().Where(r => r.Id == resultId).Select(r => (int?)r.BatchVersion.Batch.BranchId).SingleOrDefaultAsync(ct);
                if (entry.Action == "Detail" && branch is null) return Deny("PayrollResultMissing");
                if(args.Values.OfType<PayrollInquiryResponseForm>().SingleOrDefault() is {} inquiry)
                {
                    branch=await db.PayrollPayslipInquiries.AsNoTracking().Where(i=>i.Id==inquiry.Id).Select(i=>(int?)i.Payslip.Result.BatchVersion.Batch.BranchId).SingleOrDefaultAsync(ct);
                    if(branch is null)return Deny("PayslipInquiryMissing");
                }
                return Result("Payroll." + policy.Operation,branch.HasValue ? new(null,branch,null) : null,false) with
                    { AllowedScopeKinds = [DataScopeV2.All,DataScopeV2.OwnBranch,DataScopeV2.CustomBranches] };
            }
            case "PayrollCatalog": return Result(policy.Module + "." + policy.Operation);
            case "PayrollSalary":
            {
                var target = args.Values.OfType<SalaryVersionForm>().SingleOrDefault()?.EmployeeId ?? Number("employeeId");
                var resource = target.HasValue ? await Employee(target) : null;
                if (target.HasValue && resource is null) return Deny("SalaryEmployeeNotFound");
                return Result("SalarySettings." + policy.Operation, resource, false);
            }
            case "Account":
                if (policy.Operation == "ChangeOwnPassword") return Result("Accounts.ChangeOwnPassword", company: false);
                return new(true, policy.Operation == "Public" ? "PublicEndpoint" : "AuthenticatedAccount", [], []);
            case "System": return new(true, "SingletonSuperAdmin", [], [], System: true);
            case "Home":
                if (policy.Operation == "Account") return new(true, "AuthenticatedAccount", [], []);
                return Result(policy.Operation == "Personal" ? "PersonalDashboard.View" : "Dashboard.Manage");
            case "Personal": return Result(policy.Module + "." + policy.Operation, own);
            case "AttendanceClosing":
            {
                var form = args.Values.OfType<AttendanceClosingCommand>().SingleOrDefault();
                var branch = form?.BranchId ?? Number("branchId");
                var operation = form is AttendanceClosingConfirmCommand { Kind: AttendanceClosingConfirmationKind.Adjustment } ? "Adjust" : policy.Operation;
                if (entry.Action == "Day" && Number("version") is > 0) operation = "History";
                return Result("AttendanceClosing." + operation, branch.HasValue ? new(null, branch, null) : null, false) with
                    { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] };
            }
            case "PersonalProfile":
                if (policy.Operation == "RequestDetails")
                {
                    var owner = await db.EmployeeChangeRequests.AsNoTracking().Where(r => r.RequestID == id)
                        .Select(r => (int?)r.EmployeeID).SingleOrDefaultAsync(ct);
                    if (owner is null || owner != actor.EmployeeId) return Deny("ProfileRequestOwnerMismatch");
                }
                return Result(policy.Operation switch
                {
                    "View" => "PersonalProfile.View", "RequestChange" => "PersonalProfile.RequestChange",
                    _ => "PersonalProfileChanges.View"
                }, own);
            case "Employee":
            {
                if (policy.Operation == "RecruitmentFile")
                {
                    var name = Arg("id")?.ToString();
                    if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name) return Deny("RecruitmentFileMissing");
                    var route = "/Employee/RecruitmentFile/" + name;
                    var owner = Arg("kind")?.ToString() == "avatar" ?
                        await db.EmployeeProfiles.AsNoTracking().Where(p => p.AvatarPath == route + "?kind=avatar").Select(p => (int?)p.EmployeeID).SingleOrDefaultAsync(ct) :
                        await db.EmployeeDocuments.AsNoTracking().Where(d => d.FileName == name && d.FilePath == route).Select(d => (int?)d.EmployeeID).SingleOrDefaultAsync(ct);
                    var fileResource = await Employee(owner);
                    return fileResource == null ? Deny("RecruitmentFileMissing") : new(true, "RecruitmentFileOwner", [], [])
                        { Choices = [Result("Employees.View", fileResource, false), Result("PersonalProfile.View", fileResource, false)] };
                }
                if (policy.Operation == "Resign")
                {
                    var form = args.Values.OfType<EmployeeResignationForm>().SingleOrDefault();
                    if (entry.Verb == "POST" && (form is null || form.Id != id)) return Deny("EmployeeResignationIdMismatch");
                    var target = await Employee(id);
                    if (target is null) return Deny("EmployeeNotFound");
                    if (!actor.VerifiedSuperAdmin && await db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeID == id && e.Position != null && e.Position.CanApproveAllDepartments, ct))
                        return Deny("ProtectedEmployeePosition");
                    var accountId = await db.Users.AsNoTracking().Where(user => user.EmployeeID == id).Select(user => user.Id).SingleOrDefaultAsync(ct);
                    if (accountId == actor.UserId) return Deny("CannotDeactivateOwnAccount");
                    if (accountId is not null && await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
                        where membership.UserId == accountId && role.NormalizedName == "SUPERADMIN" select membership).AnyAsync(ct))
                        return Deny("FixedSuperAdminAccount");
                    return new(true, "EmployeeAndLinkedAccountSeparation", ["Employees.View", "Employees.Edit"], [target])
                    { Requirements = accountId is null ? [] : [new(true, "LinkedAccountDeactivation", ["Accounts.Edit"], [target])] };
                }
                if (policy.Operation == "ReturnToWork")
                {
                    var form = args.Values.OfType<EmployeeReturnToWorkForm>().SingleOrDefault();
                    if (entry.Verb == "POST" && (form is null || form.Id != id)) return Deny("EmployeeReturnToWorkIdMismatch");
                    if (!actor.VerifiedSuperAdmin && await RequestApprovalAccess.IsProtectedEmployee(db, id ?? 0))
                        return Deny("ProtectedEmployeePosition");
                    var target = await Employee(id);
                    return target is null ? Deny("EmployeeNotFound") : new(true, "EmployeeReturnToWork", ["Employees.View", "Employees.Edit"], [target]);
                }
                if (policy.Operation == "ConfirmOfficial")
                {
                    var official = args.Values.OfType<ConfirmOfficialForm>().SingleOrDefault();
                    if (entry.Verb == "POST" && (official == null || official.Id != id)) return Deny("OfficialConfirmationIdMismatch");
                    if (!actor.VerifiedSuperAdmin && await db.Employees.AsNoTracking().AnyAsync(e => e.EmployeeID == id && e.Position != null && e.Position.CanApproveAllDepartments, ct))
                        return Deny("ProtectedEmployeePosition");
                    var target = await Employee(id);
                    return target == null ? Deny("EmployeeNotFound") : new(true, "ConfirmExistingProbationEmployee", ["Employees.View", "Employees.Edit"], [target]);
                }
                if (policy.Operation == "AddressNormalize") return Result("Employees.Edit"); // Controller intersects View/Edit scope for every row.
                if (policy.Operation is "View" or "Export" or "Geo") return Result("Employees." + (policy.Operation == "Geo" ? "View" : policy.Operation));
                if (policy.Operation == "DeleteDocument")
                {
                    var docId = Number("documentId");
                    var owner = await db.EmployeeDocuments.AsNoTracking().Where(d => d.DocumentID == docId)
                        .Select(d => (int?)d.EmployeeID).SingleOrDefaultAsync(ct);
                    if (owner is null || owner != Number("employeeId")) return Deny("DocumentEmployeeMismatch");
                    var resource = await Employee(owner);
                    return resource is null ? Deny("ResourceNotFound") : Result("Employees.DeleteDocument", resource);
                }
                if (policy.Operation == "Create")
                {
                    if (entry.Verb == "GET") return Result("Employees.Create", company: true);
                    var form = args.Values.OfType<EmployeeEditViewModel>().SingleOrDefault();
                    return form?.Employee is null ? Unknown("EmployeeFormMissing") :
                        Result("Employees.Create", new(null, form.Employee.BranchID, form.Employee.DepartmentID));
                }
                var existing = await Employee(id);
                if (existing is null) return Deny("EmployeeNotFound");
                // Before and proposed branch/department must both pass. Do not trust submitted EmployeeID.
                if (entry.Verb == "POST" && policy.Operation == "Edit")
                {
                    var form = args.Values.OfType<EmployeeEditViewModel>().SingleOrDefault();
                    if (form?.Employee is null) return Unknown("EmployeeFormMissing");
                    if (form.Employee.EmployeeID != id) return Deny("EmployeeFormIdMismatch");
                    var branch = form.Employee.BranchID; var department = form.Employee.DepartmentID;
                    return new(true, "EmployeeBeforeAndAfter", ["Employees.Edit"], [existing, new(id, branch, department)]);
                }
                return Result("Employees." + policy.Operation, existing);
            }
            case "Education":
            {
                var employeeId = Number("employeeId") ?? FormNumber("EmployeeID");
                if (policy.Operation is "Edit" or "Delete")
                {
                    var persisted = await db.EmployeeEducations.AsNoTracking().Where(e => e.EducationID == id)
                        .Select(e => (int?)e.EmployeeID).SingleOrDefaultAsync(ct);
                    if (persisted is null) return Deny("EducationNotFound");
                    if (employeeId is not null && employeeId != persisted) return Deny("EducationEmployeeMismatch");
                    employeeId = persisted;
                }
                var resource = await Employee(employeeId);
                return resource is null ? Deny("EducationEmployeeNotFound") : Result("Employees." + policy.Operation, resource);
            }
            case "Contract":
            {
                if (policy.Operation == "PersonalView" && entry.Action == "Mine") return Result("PersonalContracts.View", own);
                if (policy.Operation is "View" or "Export" && entry.Action != "Details") return Result("Contracts." + policy.Operation);
                if (policy.Operation == "Create")
                {
                    if (entry.Verb == "GET") return Result("Contracts.Create", company: true);
                    var form = args.Values.OfType<EmployeeContractViewModel>().SingleOrDefault();
                    if (form?.Contract is null) return Unknown("ContractFormMissing");
                    var target = await Employee(form.Contract.EmployeeID);
                    return target is null ? Deny("ContractEmployeeNotFound") : Result("Contracts.Create", target);
                }
                var owner = await db.EmployeeContracts.AsNoTracking().Where(c => c.ContractID == id)
                    .Select(c => (int?)c.EmployeeID).SingleOrDefaultAsync(ct);
                if (owner is null) return Deny("ContractNotFound");
                if (policy.Operation is "PersonalView" or "PersonalDownload")
                {
                    if (owner != actor.EmployeeId) return Deny("ContractOwnerMismatch");
                    return Result(policy.Operation == "PersonalDownload" ? "PersonalContracts.Download" : "PersonalContracts.View", own);
                }
                // State/date validation remains in legacy action; comparison is limited to authorization predicates.
                // Edit overwrites submitted EmployeeID with the persisted owner in the legacy controller.
                if (entry.Verb == "POST" && policy.Operation == "Edit")
                {
                    var form = args.Values.OfType<EmployeeContractViewModel>().SingleOrDefault();
                    if (form?.Contract is null) return Unknown("ContractFormMissing");
                    if (form.Contract.ContractID != id) return Deny("ContractFormIdMismatch");
                }
                var resource = await Employee(owner);
                return resource is null ? Deny("ContractEmployeeNotFound") : Result("Contracts." + policy.Operation, resource);
            }
            case "Catalog":
            case "Accounts": return Result(policy.Module + "." + policy.Operation);
            case "CatalogForm":
                return Result(policy.Module + "." + (policy.Operation == "Form" ? (id ?? FormNumber("Id")) is > 0 ? "Edit" : "Create" : policy.Operation), company: true);
            case "LeaveCatalog":
                return policy.Operation switch
                {
                    "Form" => Result("LeaveTypes." + ((id ?? FormNumber("Id")) is > 0 ? "Edit" : "Create"), company: true),
                    "Balances" => Result("LeaveBalances.View", company: true),
                    "SetBalance" => Result("LeaveBalances.Edit", company: true),
                    _ => Result("LeaveTypes." + policy.Operation, company: true)
                };
            case "Notifications":
                if (entry.Action is "Open" or "Update")
                {
                    if (!long.TryParse(Arg("id")?.ToString(), out var notificationId)) return Unknown("NotificationIdMissing");
                    var notification = await db.Notifications.AsNoTracking().Where(n => n.Id == notificationId)
                        .Select(n => new { n.UserId, n.DeletedAtUtc, n.Target, n.ReferenceId, n.Category, n.EventKey }).SingleOrDefaultAsync(ct);
                    if (notification is null || notification.UserId != actor.UserId || notification.DeletedAtUtc is not null)
                        return Deny("NotificationOwnerMismatch");
                    if(entry.Action=="Open" && notification.Category==NotificationCategory.Work && notification.Target==NotificationTarget.WorkTask){

                        if(!await WorkTaskNotices.OpenAllowed(db,actor.UserId,notification.ReferenceId,notification.EventKey,ct))return Deny("WorkNotificationSuppressed");
                    }
                    if (entry.Action == "Open")
                    {
                        if (notification.Target == NotificationTarget.News)
                        {
                            var permitted = actor.EmployeeActive && await db.NewsArticles.AnyAsync(a => a.Id == notification.ReferenceId && a.Status == NewsArticleStatus.Published &&
                                (a.AllEmployees || a.Recipients.Any(r => r.EmployeeId == actor.EmployeeId)), ct);
                            return permitted ? new(true, "NewsNoticeRecipient", ["PersonalNotifications.View", "PersonalNotifications.Edit"], []) : Deny("NewsRecipientRequired");
                        }
                        if (notification.Target == NotificationTarget.ScheduleReview)
                        {
                            var branch = await db.ScheduleReviews.AsNoTracking().Where(r => r.Id == notification.ReferenceId).Select(r => (int?)r.BranchId).SingleOrDefaultAsync(ct);
                            return branch == null ? Deny("ScheduleReviewMissing") : new(true, "ScheduleNoticeBranch", ["PersonalNotifications.View", "PersonalNotifications.Edit"], [])
                            { Requirements = [new(true, "ScheduleBranch", ["Schedules.View"], [new(null, branch.Value, null)]) { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] }] };
                        }
                        if (notification.Target == NotificationTarget.PayrollBatch)
                        {
                            var batch = await db.PayrollBatches.AsNoTracking().Where(b => b.Id == notification.ReferenceId).Select(b => new { b.BranchId }).SingleOrDefaultAsync(ct);
                            return batch is null ? Deny("PayrollBatchMissing") : new(true,"PayrollNoticeOwnerAndBranch",["PersonalNotifications.View","PersonalNotifications.Edit"],[])
                            { Requirements = [new(true,"PayrollBranch",["Payroll.View"],[new(null,batch.BranchId,null)]) { AllowedScopeKinds = [DataScopeV2.All,DataScopeV2.OwnBranch,DataScopeV2.CustomBranches] }] };
                        }
                        if (notification.Target == NotificationTarget.AttendanceClosing)
                        {
                            var period = await db.AttendanceClosingPeriods.AsNoTracking().Where(p => p.Id == notification.ReferenceId)
                                .Select(p => new { p.BranchId }).SingleOrDefaultAsync(ct);
                            return period is null ? Deny("ClosingPeriodMissing") :
                                new(true, "ClosingNoticeOwnerAndBranch", ["PersonalNotifications.View", "PersonalNotifications.Edit"], [])
                                { Requirements = [new(true, "ClosingBranch", ["AttendanceClosing.View"], [new(null, period.BranchId, null)])] };
                        }
                        var destination = notification.Target switch
                        {
                            NotificationTarget.ProfileReview => ("EmployeeChangeRequests", "Details"),
                            NotificationTarget.PersonalProfileRequest => ("MyProfile", "RequestDetails"),
                            NotificationTarget.ExpiringContracts => ("EmployeeContract", "Index"),
                            NotificationTarget.PersonalContract => ("EmployeeContract", "MineDetails"),
                            NotificationTarget.PersonalSchedule => ("MySchedule", "Index"),
                            NotificationTarget.WorkRequest => ("WorkRequests", "Details"),
                            NotificationTarget.AttendanceExplanation => ("AttendanceExplanation", "Details"),
                            NotificationTarget.WorkTask => ("MyWork", "Details"),
                            NotificationTarget.PersonalPayslip => ("MyPayslips","Detail"),
                            _ => ("Notifications", "Index")
                        };
                        var targetEntry = EndpointRegistryV2.Find(destination.Item1, destination.Item2, "GET");
                        if (targetEntry is null) return Unknown("NotificationDestinationUnregistered");
                        var target = await ResolveAsync(targetEntry, new Dictionary<string, object?> { ["id"] = notification.ReferenceId }, actor, ct);
                        return new(true, "NotificationOwnerAndDestination", ["PersonalNotifications.View", "PersonalNotifications.Edit"], []) { Requirements = [target] };
                    }
                }
                return policy.Operation == "Edit"
                    ? new(true, "NotificationOwnerMutation", ["PersonalNotifications.View", "PersonalNotifications.Edit"], [])
                    : Result("PersonalNotifications." + policy.Operation);
            case "Attendance":
            {
                if (policy.Operation == "Devices") return Result("AttendanceDevices.View", company: false) with
                    { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] };
                if (policy.Operation is "Events" or "Export") return Result("AttendanceEvents." + (policy.Operation == "Events" ? "View" : "Export"), company: false) with
                    { AllowedScopeKinds = [DataScopeV2.All, DataScopeV2.OwnBranch, DataScopeV2.CustomBranches] };
                if (policy.Operation == "Mappings") return Result("AttendanceMappings.View", company: true);
                if (policy.Operation == "Mapping")
                {
                    var mappingId = id ?? FormNumber("Id");
                    if (mappingId is > 0 && !await db.AttendanceEmployeeMappings.AnyAsync(m => m.Id == mappingId, ct)) return Deny("MappingNotFound");
                    return Result("AttendanceMappings." + (mappingId is > 0 ? "Edit" : "Create"), company: true);
                }
                if (policy.Operation == "Reprocess")
                {
                    if (!await db.AttendanceEmployeeMappings.AnyAsync(m => m.Id == id, ct)) return Deny("MappingNotFound");
                    return Result("AttendanceEvents.Reprocess", company: true);
                }
                if (policy.Operation == "Resolve")
                {
                    if (!long.TryParse(Arg("id")?.ToString(), out var eventId)) return Unknown("AttendanceEventIdMissing");
                    var resource = await db.AttendanceEvents.AsNoTracking().Where(e => e.Id == eventId)
                        .Select(e => new AuthorizationResourceV2(e.EmployeeId, e.BranchId, e.Employee == null ? null : e.Employee.DepartmentID)).SingleOrDefaultAsync(ct);
                    if (resource is null) return Deny("AttendanceEventNotFound");
                    if (entry.Verb == "POST")
                    {
                        var target = await Employee(Number("employeeId"));
                        if (target is null || target.BranchId != resource.BranchId) return Deny("AttendanceResolutionBranchMismatch");
                        return new(true, "EventAndTargetEmployee", ["AttendanceEvents.Resolve"], [resource, target]);
                    }
                    return Result("AttendanceEvents.Resolve", resource);
                }
                if (policy.Operation is "Device" or "DeleteDevice" or "DeviceActivity")
                {
                    var deviceId = id ?? FormNumber("Id");
                    var device = deviceId is > 0 ? await db.AttendanceDevices.AsNoTracking().Where(d => d.Id == deviceId)
                        .Select(d => new { d.BranchId, d.IsRegistered }).SingleOrDefaultAsync(ct) : null;
                    if (deviceId is > 0 && device is null) return Deny("DeviceNotFound");
                    var code = "AttendanceDevices." + (policy.Operation == "DeleteDevice" ? "Delete" : entry.Verb != "POST" ? "View" : deviceId is > 0 ? "Edit" : "Create");
                    if ((policy.Operation is "DeleteDevice" or "DeviceActivity") && device is null) return Deny("DeviceIdRequired");
                    var resources = new List<AuthorizationResourceV2>();
                    if (device is not null) resources.Add(new(null, device.BranchId));
                    if (entry.Verb == "POST" && policy.Operation == "Device")
                    {
                        var proposed = FormNumber("BranchId");
                        if (proposed is not > 0) return Unknown("DeviceTargetBranchMissing");
                        resources.Add(new(null, proposed));
                    }
                    return new(true, "DeviceExistingAndProposedBranch", [code], resources.ToArray(), device is { IsRegistered: false });
                }
                return Unknown("AttendanceOperationUnresolved");
            }
            default: return await ResolveBusinessAsync(entry, args, actor, ct) ?? Unknown("BusinessResolverPending:" + policy.Family);
        }
    }
}

public sealed record EndpointDecisionV2(bool? Allowed, string Reason, long PolicyVersion);
public sealed class EndpointAuthorizationEvaluatorV2(AuthorizationEngineV2 engine)
{
    public async Task<EndpointDecisionV2> EvaluateAsync(string userId, EndpointResolutionV2 resolution, long version, CancellationToken ct = default)
    {
        if (resolution.Guard is null) return new(null, resolution.Reason, version);
        if (resolution.Guard == false) return new(false, resolution.Reason, version);
        foreach (var requirement in resolution.Requirements)
        {
            var required = await EvaluateAsync(userId, requirement, version, ct);
            if (required.Allowed != true) return required;
        }
        if (resolution.System) return new(await engine.IsSuperAdminAsync(userId, ct), "SingletonSuperAdmin", version);
        if (resolution.Choices.Length > 0)
        {
            var anyChoice = false;
            foreach (var choice in resolution.Choices)
                if ((await EvaluateAsync(userId, choice, version, ct)).Allowed == true) { anyChoice = true; break; }
            if (!anyChoice) return new(false, "NoAuthorizedRegisteredPath", version);
        }
        if (resolution.AnyPermissions.Length > 0)
        {
            var any = false;
            foreach (var code in resolution.AnyPermissions)
                if ((await engine.CheckAsync(userId, code, ct)).Allowed) { any = true; break; }
            if (!any) return new(false, "MissingAnyRequiredPermission", version);
        }
        foreach (var code in resolution.Permissions)
        {
            var decision = await engine.CheckAsync(userId, code, ct);
            if (!decision.Allowed) return new(false, decision.Reason, decision.PolicyVersion);
            if (resolution.AllowedScopeKinds.Length > 0 && decision.Source != PermissionSourceV2.SuperAdmin &&
                (decision.Scope is null || !resolution.AllowedScopeKinds.Contains(decision.Scope.Kind)))
                return new(false, "LegacyCollectionScopeBoundary", decision.PolicyVersion);
            if (resolution.CompanyBoundary && decision.Scope?.Kind != DataScopeV2.All && decision.Source != PermissionSourceV2.SuperAdmin)
                return new(false, "UnmigratedCompanyBoundary", decision.PolicyVersion);
            var resourcesAllowed = true;
            foreach (var resource in resolution.Resources)
            {
                var scoped = await engine.AuthorizeAsync(userId, code, resource, ct);
                if (!scoped.Allowed) { resourcesAllowed = false; break; }
            }
            if (!resourcesAllowed)
            {
                var alternativeAllowed = false;
                foreach (var resource in resolution.AlternativeResources)
                    if ((await engine.AuthorizeAsync(userId, code, resource, ct)).Allowed) { alternativeAllowed = true; break; }
                if (!alternativeAllowed) return new(false, "ResourceOutsideScope", decision.PolicyVersion);
            }
        }
        return new(true, "AuthorizationPredicatesPassed", version);
    }
}
