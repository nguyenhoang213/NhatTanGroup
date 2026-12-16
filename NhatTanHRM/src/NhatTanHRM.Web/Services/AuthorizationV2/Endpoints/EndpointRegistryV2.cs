using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace NhatTanHRM.Services.AuthorizationV2.Endpoints;

public sealed record EndpointEntryV2(string Controller, string Action, string Verb, string Source, string Design)
{
    public string Key => $"{Controller}/{Action}:{Verb}";
}
public sealed record EndpointTemplateV2(string Family, string Module, string Operation, bool CompanyBoundary = false,
    bool SuperAdminBoundary = false);

public static class EndpointRegistryV2
{
    public const string Version = "endpoint-attendance-closing-1";
    public static IReadOnlyList<EndpointEntryV2> All { get; } = Load();
    public static EndpointEntryV2? Find(string controller, string action, string verb) =>
        All.SingleOrDefault(e => e.Controller == controller && e.Action == action && e.Verb == verb) ??
        All.SingleOrDefault(e => e.Controller == controller && e.Action == action && e.Verb == "*");

    private static IReadOnlyList<EndpointEntryV2> Load()
    {
        using var stream = typeof(EndpointRegistryV2).Assembly.GetManifestResourceStream(
            "NhatTanHRM.Services.AuthorizationV2.Endpoints.endpoint-manifest.json") ?? throw new InvalidOperationException("Thiếu registry endpoint V2.");
        var entries = JsonSerializer.Deserialize<EndpointEntryV2[]>(stream) ?? [];
        if (entries.Length == 0 || entries.Select(e => e.Key).Distinct().Count() != entries.Length)
            throw new InvalidOperationException("Registry endpoint trống hoặc có declaration trùng lặp.");
        foreach (var entry in entries) _ = Template(entry);
        return Array.AsReadOnly(entries);
    }

    public static string[] DiscoverMvcDeclarations() => typeof(EndpointRegistryV2).Assembly.GetTypes()
        .Where(t => t.Namespace == "NhatTanHRM.Controllers" && !t.IsAbstract && typeof(Controller).IsAssignableFrom(t))
        .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
            .SelectMany(m =>
            {
                var action = m.GetCustomAttribute<ActionNameAttribute>()?.Name ?? m.Name;
                var verbs = m.GetCustomAttributes<HttpMethodAttribute>().SelectMany(a => a.HttpMethods).Distinct().ToArray();
                return (verbs.Length == 0 ? ["*"] : verbs).Select(v => t.Name[..^"Controller".Length] + "/" + action + ":" + v);
            })).Order(StringComparer.Ordinal).ToArray();

    // Explicit action allowlists, not Contains(action) inference. Unknown actions cannot acquire a policy.
    public static EndpointTemplateV2 Template(EndpointEntryV2 e)
    {
        string Op(params (string Action, string Operation)[] pairs) => pairs.SingleOrDefault(p => p.Action == e.Action).Operation
            ?? throw new InvalidOperationException("Action chưa có policy: " + e.Key);
        string Crud() => Op(("Index", "View"), ("Details", "View"), ("Create", "Create"), ("Edit", "Edit"), ("Delete", "Delete"));
        switch (e.Controller)
        {
            case "SystemWork": return new("System", "", Op(("Index","System"),("Export","System"),("Create","System"),("SearchEmployees","System"),("Details","System"),("SaveTabs","System")), SuperAdminBoundary: true);
            case "Documents": return new("Documents", "Documents", Op(("Index","View"),("Details","View"),("Folders","View"),
                ("Create","Create"),("Edit","Edit"),("Archive","Archive"),("Download","Download"),("Folder","ManageFolders"),("ArchiveFolder","ManageFolders")));
            case "EmployeeBiometrics": return new("Biometrics", "Biometrics", Op(("Profile","View"),("Devices","View"),("Status","View"),("History","History"),
                ("InspectReplacement","Delete"),("ReplacementPreview","Delete"),("ReplaceDeviceUser","Delete"),
                ("Probe","View"),("Capture","Register"),("Save","Register"),("UploadFace","Register"),("Cancel","Register"),("Discard","Register"),("ConfirmStopped","Register"),("Sync","Sync"),("SyncUser","Sync"),("Delete","Delete"),
                ("Import","Sync"),("ReadUsers","Sync"),("InventoryPreview","Sync"),("ImportUsers","Sync"),("Pull","Register"),("PullResults","Register"),("Cards","View"),("SaveCard","Register"),("ReadCards","Register"),("SyncCard","Sync"),("DeleteCard","Delete"),("RetryDeleteCard","Delete"),("BulkSync","Sync"),("StartBulkSync","Sync"),("BulkSyncStatus","Sync"),("RetryBulkSync","Sync"),("ConfirmBulkOverwrite","Sync")));
            case "ExecutiveDashboard":return new("Executive","ExecutiveDashboard",Op(("Index","View"),("Block","View"),("Details","View"),("Report","View"),("SavePreference","View")));
            case "PayrollOverview":return new("PayrollRead","Payroll",Op(("Index","Overview")));
            case "PayrollReports":return new("PayrollRead","Payroll",Op(("Index","Report"),("Export","Export")));
            case "Payroll": return new("PayrollBatch","Payroll",Op(("Index","View"),("Detail","View"),("Initialize","Create"),("Calculate","Calculate"),("Manual","View"),("Submit","Submit"),("Approve","Approve"),("Return","Approve"),("Withdraw","Withdraw"),("Reopen","Reopen"),("Release","Release"),("Inquiries","Inquiries"),("Respond","Inquiries"),("Export","Export"),("ImportPreview","Import"),("ImportConfirm","Import")));
            case "MyPayslips": return new("PayrollPersonal","PersonalPayroll",Op(("Index","View"),("Detail","View"),("Pdf","Download"),("Acknowledge","Acknowledge"),("Inquiry","Inquiry")));
            case "PayrollPayments": return new("PayrollPayment","Payroll",Op(("Index","Payments"),("Record","Payments"),("Attach","Payments"),("Receipt","Payments"),("Export","Export")));
            case "PayrollComponents": return new("PayrollCatalog", "PayrollComponents", Op(("Index", "View"), ("Edit", "Manage"), ("Details", "View"), ("Save", "Manage")), true);
            case "PayrollTemplates": return new("PayrollCatalog", "PayrollTemplates", Op(("Index", "View"), ("Details", "View"), ("Edit", "Manage"), ("Save", "Manage"), ("Preview", "Formula")), true);
            case "SalarySettings": return new("PayrollSalary", "SalarySettings", Op(("Index", "View"), ("Detail", "View"), ("Save", "Edit"), ("Bulk", "Bulk"), ("Export", "Export"), ("ImportPreview", "Import"), ("ImportConfirm", "Import")));
            case "AdministrativeAddress": return new("Account", "", Op(("Units", "Geo"), ("Convert", "Geo")));
            case "EmployeeAddress": return new("Employee", "Employees", Op(("Index", "AddressNormalize"), ("Confirm", "AddressNormalize")));
            case "Account": return new("Account", "", Op(("Login", "Public"), ("AccessDenied", "Public"), ("ForgotPassword", "Public"), ("VerifyPasswordOtp", "Public"), ("RecoverPassword", "Public"), ("Logout", "Account"), ("ChangePassword", "ChangeOwnPassword")));
            case "Admin": return new("System", "", Op(("Index", "System")));
            case "Home": return new("Home", "Dashboard", Op(("Index", "Personal"), ("Management", "Manage"), ("Privacy", "Account"), ("Error", "Account")));
            case "Employee": return new("Employee", "Employees", e.Action switch { "GetWards" => "Geo", "DeleteDocument" => "DeleteDocument", "ExportToExcel" => "Export", "Probation" => "View", "ConfirmOfficial" => "ConfirmOfficial", "Resign" => "Resign", "ReturnToWork" => "ReturnToWork", "RecruitmentFile" => "RecruitmentFile", _ => Crud() }, e.Action is "Index" or "Probation" or "ExportToExcel" or "GetWards");
            case "EmployeeEducation": return new("Education", "Employees", Crud());
            case "CandidateApplicants" when e.Action is "Apply" or "ApplicationSubmitted" or "ApplicationUnits" or "ApplicationConvert":
                return new("CandidatePublic", "", "Public");
            case "CandidateApplicants": return new("Candidate", "Candidates", e.Action switch { "Resume" or "Avatar" => "Download", "GetWards" => "Geo", "ExportToExcel" => "Export", "ConvertToProbation" => "ConvertToProbation", _ => Crud() }, e.Action is "Index" or "ExportToExcel" or "GetWards" or "Resume" or "Avatar" or "Edit" or "Delete" or "Details");
            case "AccountManagement": return new("Accounts", "Accounts", e.Action == "ResetPassword" ? "ResetPassword" : Crud(), true);
            case "Branch": return new("Branch", "Branches", e.Action switch
            { "Workflows" or "WorkflowPanel" or "SearchWorkflowApprovers" => "WorkflowView", "SaveWorkflow" or "SaveWorkflowBulk" => "WorkflowEdit", "EmployeesPanel" => "View", _ => Crud() }, e.Action == "Index");
            case "Department": return new("Department", "Departments", Crud(), e.Action == "Index");
            case "Position": return new("Catalog", "Positions", Crud(), true);
            case "ContractType": return new("Catalog", "ContractTypes", Crud(), true);
            case "EmployeeContract": return new("Contract", "Contracts", e.Action switch
            { "Mine" or "MineDetails" => "PersonalView", "MineDownload" => "PersonalDownload", "Download" => "Download", "ExportToExcel" => "Export", "Cancel" => "Cancel", "Renew" or "RenewConfirmed" => "Renew", "Terminate" or "TerminateConfirmed" => "Terminate", _ => Crud() }, e.Action is "Index" or "ExportToExcel");
            case "MyProfile": return new("PersonalProfile", "", Op(("Index", "View"), ("UpdateAvatar", "RequestChange"), ("RemoveAvatar", "RequestChange"), ("RequestChange", "RequestChange"), ("MyRequests", "Requests"), ("RequestDetails", "RequestDetails"), ("RequestFile", "RequestDetails")));
            case "MySchedule": return new("Personal", "PersonalSchedule", Op(("Index", "View")));
            case "PersonalAttendance": return new("Personal", "PersonalAttendance", Op(("Index", "View")));
            case "ManagedAttendance" when e.Action == "EditPunch": return new("System", "", "System");
            case "ManagedAttendance": return new("ManagedAttendance", "ManagedAttendance", Op(("Index", "View"), ("Details", "View")));
            case "AttendanceClosing": return new("AttendanceClosing", "AttendanceClosing", Op(("Index", "View"), ("Branch", "View"),
                ("Day", "View"), ("Changes", "View"), ("History", "History"), ("Version", "History"), ("Refresh", "Recalculate"), ("Submit", "Submit"),
                ("Decide", "Approve"), ("LockEditing", "Approve"), ("UnlockEditing", "Approve"), ("Withdraw", "View"), ("Reopen", "Reopen"), ("Confirm", "Confirm"), ("Export", "Export")));
            case "WorkShift": return new("Shift", "Shifts", Op(("Index", "View"), ("Details", "View"), ("Edit", "Form"), ("SaveFromSchedule", "Create"), ("ChangeStatus", "Status"), ("Delete", "Delete")), true);
            case "WorkSchedulePattern": return new("CatalogForm", "SchedulePatterns", Op(("Index", "View"), ("Details", "View"), ("Edit", "Form"), ("Delete", "Delete")), true);
            case "CompanyHolidays": return new("CatalogForm", "Holidays", Op(("Index", "View"), ("Details", "View"), ("Edit", "Form")), true);
            case "OvertimeSettings": return new("Catalog", "OvertimeRates", Op(("Index", "View"), ("Save", "Create")), true);
            case "LeaveManagement": return new("LeaveCatalog", "LeaveTypes", Op(("Index", "View"), ("Type", "Form"), ("TypeDetails", "View"), ("DeleteType", "Delete"), ("Balances", "Balances"), ("SetBalance", "SetBalance"), ("OvertimeTypes", "OvertimeTypes")), true, e.Action == "OvertimeTypes");
            case "News" when e.Action == "Delete": return new("System", "", "System");
            case "News": return new("News", "InternalNews", Op(("Index", "View"), ("Details", "View"), ("Attachment", "View"), ("Edit", "Edit"), ("Publish", "Publish")));
            case "WorkSchedule": return new("Schedule", "Schedules", Op(("Index", "View"), ("Grid", "View"), ("ExportExcel", "View"), ("CopyPeople", "Plan"), ("Plan", "Plan"), ("SaveBatch", "Save"), ("History", "History"), ("Reviews", "View"), ("ReviewChanges", "View"), ("ReviewAction", "View")), false);
            case "Attendance": return new("Attendance", "", Op(("Index", "Devices"), ("DeviceStatuses", "DeviceStatuses"), ("Device", "Device"), ("DeviceDetails", "Device"), ("SetDeviceActive", "DeviceActivity"), ("DeleteDevice", "DeleteDevice"), ("Mappings", "Mappings"), ("Mapping", "Mapping"), ("MappingDetails", "Mappings"), ("Events", "Events"), ("EventDetails", "Events"), ("Export", "Export"), ("Resolve", "Resolve"), ("Reprocess", "Reprocess")), false, e.Action == "DeviceStatuses");
            case "WorkRequests": return new("Request", "", Op(("Index", "Index"), ("Create", "Create"), ("OvertimePreview", "Preview"), ("Details", "Details"), ("Evidence", "Evidence"), ("Decide", "Decide"), ("ConfirmOvertime", "Confirm"), ("OvertimeReport", "Report"), ("ExportOvertime", "Export")));
            case "AttendanceExplanation": return new("Explanation", "AttendanceExplanation", Op(("Index", "PersonalIndex"), ("Create", "Create"), ("Review", "Review"), ("Export", "Export"), ("Details", "Details"), ("Decide", "Decide"), ("Evidence", "Evidence"), ("Attachment", "Attachment")));
            case "EmployeeChangeRequests": return new("ProfileReview", "ProfileChanges", Op(("Index", "View"), ("Details", "Details"), ("RequestFile", "Details"), ("Approve", "Approve"), ("Reject", "Reject")), e.Action == "Index");
            case "ApprovalInbox": return new("Inbox", "ApprovalWorkflows", Op(("Index", "Queue"), ("SearchReplacement", "Reassign"), ("Reassign", "Reassign")));
            case "Workspaces": return new("Workspace", "PersonalWorkspaces", Op(("Metadata","View"),("SaveMetadata","Configure"),("Create","Create"),("Settings","View"),("Edit","Edit"),("SearchEmployees","Search"),("AddMembers","ManageMembers"),("RemoveMember","ManageMembers"),("ChangeRole","ManageRoles"),("TransferOwnership","TransferOwnership"),("Archive","Archive"),("Restore","Restore"),("SaveTabs","SaveTabs"),("SaveGroup","Group"),("Configure","Configure"),("MoveTask","MoveTask")));
            case "MyWork": return new("MyWork", "PersonalWorkTasks", Op(("Export","Export"),("Library","Library"),("SaveLibrary","SaveLibrary"),("PreviewLibrary","PreviewLibrary"),("UseLibrary","UseLibrary"),("ShareLibrary","ShareLibrary"),("LibraryState","LibraryState"),("DownloadLibraryDocument","DownloadLibraryDocument"),("SaveReportForm","SaveReportForm"),("SubmitStructuredReport","SubmitStructuredReport"),("ExportChildReport","ExportChildReport"),("Collaboration","Collaboration"),("SaveWorkPreferences","SaveWorkPreferences"),("RestoreTask","RestoreTask"),("RestoreTaskDetail","RestoreTaskDetail"),("UploadWorkspaceDocument","UploadWorkspaceDocument"),("DownloadWorkspaceDocument","DownloadWorkspaceDocument"),("SetWorkspaceDocumentState","SetWorkspaceDocumentState"),("Repeating","Repeating"),("CopyTask","CopyTask"),("SaveTemplate","SaveTemplate"),("TemplateVersion","TemplateVersion"),("ArchiveTemplate","ArchiveTemplate"),("Schedule","Schedule"),("PreviewSchedule","PreviewSchedule"),("SaveRecurring","SaveRecurring"),("PreviewRecurring","PreviewRecurring"),("ChangeSchedule","ChangeSchedule"),("SaveTaskMetadata","SaveTaskMetadata"),("DependencyTasks","DependencyTasks"),("SaveDependency","SaveDependency"),("ReassignReviewer","ReassignReviewer"),("AcceptTask","AcceptTask"),("ResendAcceptance","ResendAcceptance"),("RequestOperation","RequestOperation"),("DecideOperation","DecideOperation"),("WithdrawOperation","WithdrawOperation"),("WorkflowPeople","WorkflowPeople"),("SetDeadline","Edit"),("Edit","Edit"),("MoveSpace","MoveSpace"),("Bulk","Bulk"),("EditChecklist","EditChecklist"),("ArchiveChecklist","ArchiveChecklist"),("EditComment","EditComment"),("HideComment","HideComment"),("ArchiveAttachment","ArchiveAttachment"),("MentionPeople","MentionPeople"),("Index", "View"), ("Create", "Create"), ("SearchEmployees", "Search"), ("Details", "Details"), ("UploadAttachment", "Attach"), ("DownloadAttachment", "Download"), ("DeleteTask", "Delete"), ("ChangeStatus", "Status"), ("UpdateProgress", "Progress"), ("ToggleChecklist", "Checklist"), ("SubmitResult", "SubmitResult"), ("AddChecklist", "Checklist"), ("AddComment", "Comment"), ("CreateSharedGroup", "SharedCreate"), ("CreateGroup", "GroupCreate"), ("UpdateGroup", "GroupEdit"), ("MoveToGroup", "GroupMove"), ("DeleteGroup", "GroupDelete"), ("RestoreGroup", "GroupRestore"), ("SavePreference", "SavePreference")));
            case "WorkManagement": return new("WorkManagement", "WorkManagement", Op(("Index", "View"), ("Details", "Details"), ("DeleteTask", "Delete"), ("SaveDashboard","Preferences"), ("Export","Export")));
            case "WorkReports": return new("WorkReports", "WorkReports", Op(("Index", "View"),("Subject","View"),("Details","Details"),("SaveDashboard","Preferences"),("Export","Export")));
            case "Notifications": return new("Notifications", "PersonalNotifications", Op(("Index", "View"), ("Header", "View"), ("UnreadCount", "View"), ("ReadAll", "Edit"), ("Update", "Edit"), ("Open", "Open")));
            case "HeaderNotifications": return new("Notifications", "PersonalNotifications", Op(("PublicKey", "Subscribe"), ("Subscription", "Subscribe")));
            default: throw new InvalidOperationException("Controller chưa có registry: " + e.Controller);
        }
    }
}
