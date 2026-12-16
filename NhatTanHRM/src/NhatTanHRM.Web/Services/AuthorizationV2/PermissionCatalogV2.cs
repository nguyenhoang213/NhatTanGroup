using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Services.AuthorizationV2;

public sealed record CatalogPermissionV2(int Id, string Code, PermissionCategoryV2 Category,
    PermissionActionV2 ActionType, IReadOnlyList<string> Dependencies);

// Versioned manifest, not a list of grants. No employee receives permission merely by appearing here.
// IDs are migration contracts: do not reorder existing Module/action entries. Append new entries only.
public static class PermissionCatalogV2
{
    public const string Version = "attendance-closing-1";
    public static IReadOnlyList<CatalogPermissionV2> All { get; } = Build();
    public static CatalogPermissionV2? Find(string code) => All.FirstOrDefault(p => p.Code == code);

    private static IReadOnlyList<CatalogPermissionV2> Build()
    {
        var result = new List<CatalogPermissionV2>();
        void Module(string module, string actions, PermissionCategoryV2 category = PermissionCategoryV2.Management)
        {
            foreach (var action in actions.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var dependencies = new List<string>();
                if (action is "Download" or "Export" or "Report" or "History" or "SharedView")
                    dependencies.Add($"{module}.View");
                if (module == "Overtime" && action == "Export") dependencies.Add("Overtime.Report");
                if (module == "PersonalWorkTasks" && action == "Export") dependencies.Add("PersonalWorkTasks.Report");
                if (module == "Accounts" && action == "ResetPassword") dependencies.Add("Accounts.View");
                if (module == "ExecutiveDashboard" && action != "View") dependencies.Add("ExecutiveDashboard.View");
                if (module == "Biometrics" && action != "View" && action != "History") dependencies.Add("Biometrics.View");
                if (module == "Documents" && action != "View" && !dependencies.Contains("Documents.View")) dependencies.Add("Documents.View");
                var type = action switch
                {
                    "View" => PermissionActionV2.View, "Create" => PermissionActionV2.Create,
                    "Edit" => PermissionActionV2.Update, "Delete" => PermissionActionV2.Delete,
                    _ => PermissionActionV2.Custom
                };
                result.Add(new(result.Count + 1, $"{module}.{action}", category, type, dependencies.AsReadOnly()));
            }
        }
        Module("Dashboard", "Manage");
        Module("Employees", "View Create Edit Delete Export DeleteDocument");
        Module("Candidates", "View Create Edit Delete Download Export");
        Module("Contracts", "View Create Edit Delete Download Export Cancel Renew Terminate");
        Module("ContractTypes", "View Create Edit Delete");
        Module("ProfileChanges", "View Approve Reject");
        foreach (var module in new[] { "Branches", "Departments", "Positions", "Accounts" })
            Module(module, "View Create Edit Delete");
        Module("Shifts", "View Create Edit Delete Status");
        Module("SchedulePatterns", "View Create Edit Delete");
        Module("Schedules", "View Plan Save History");
        Module("ManagedAttendance", "View");
        Module("AttendanceDevices", "View Create Edit Delete");
        Module("AttendanceMappings", "View Create Edit");
        Module("AttendanceEvents", "View Export Resolve Reprocess");
        Module("AttendanceExplanation", "View Approve Reject Download Export");
        Module("Leave", "View Approve Reject Cancel Download");
        Module("Overtime", "View Approve Reject Cancel Confirm Download Report Export");
        Module("LeaveTypes", "View Create Edit Delete");
        Module("LeaveBalances", "View Edit");
        Module("OvertimeTypes", "View Edit");
        Module("OvertimeRates", "View Create");
        Module("Holidays", "View Create Edit");
        Module("WorkTasks", "Assign");
        Module("WorkManagement", "View Delete");
        Module("WorkReports", "View");
        Module("ApprovalWorkflows", "View Edit Reassign");
        void Personal(string module, string actions) => Module(module, actions, PermissionCategoryV2.Personal);
        Personal("PersonalDashboard", "View");
        Personal("PersonalProfile", "View RequestChange");
        Personal("PersonalProfileChanges", "View");
        foreach (var module in new[] { "PersonalSchedule", "PersonalAttendance" }) Personal(module, "View");
        Personal("PersonalContracts", "View Download");
        foreach (var module in new[] { "PersonalLeave", "PersonalOvertime", "PersonalAttendanceExplanation" })
            Personal(module, "View Create Cancel Download");
        Personal("PersonalNotifications", "View Edit Subscribe");
        Personal("PersonalWorkTasks", "View Create Delete Progress Checklist Comment Attach Download SubmitResult SavePreference Review SharedView SharedCreate");
        Personal("PersonalWorkGroups", "View Create Edit Delete");
        // Append only: existing permission IDs are immutable migration contracts.
        Personal("PersonalWorkspaces", "Create Edit ManageMembers ManageRoles TransferOwnership Archive Restore CreateGroup EditGroup");
        Module("Workspaces", "AddMember");
        Personal("PersonalWorkspaces", "Configure MoveTask");
        Personal("PersonalWorkTasks", "Edit MoveSpace");
        Personal("PersonalWorkTasks", "Accept RequestExtension DecideExtension RequestTransfer DecideTransfer RequestReopen DecideReopen");
        Personal("PersonalWorkTasks", "Restore");
        Personal("PersonalWorkspaces", "ManageDocuments");
        Personal("PersonalWorkTasks", "Report Export");
        Module("WorkReports", "Export");
        Personal("PersonalWorkTasks", "ManageReportForms");
        Personal("PersonalWorkTasks", "UseTemplates ManageTemplates ShareTemplates ArchiveTemplates RestoreTemplates DeleteTemplates PublishTemplates");
        Module("AttendanceClosing", "View Submit Approve Reopen History Recalculate Confirm Adjust Export");
        Module("SalarySettings", "View Edit Bulk History Export Import");
        Module("PayrollComponents", "View Manage");
        Module("PayrollTemplates", "View Manage Formula");
        Module("Payroll", "View Create Calculate ManualIncome ManualDeduction Submit Approve Withdraw Reopen Release Export Payments Report");
        Personal("PersonalPayroll","View Download Acknowledge Inquiry");
        Module("Payroll","Inquiries");
        Module("Payroll","Overview");
        Module("Payroll","Import");
        Module("Accounts", "ResetPassword");
        Module("Accounts", "ChangeOwnPassword");
        Module("ExecutiveDashboard", "View Personnel Attendance Work Payroll Requests Reports Alerts");
        Module("Biometrics", "View Register Delete Sync History");
        Module("Schedules", "Submit Approve Publish");
        Module("InternalNews", "Edit Publish");
        Module("Documents", "View Create Edit Archive Download ManageFolders");
        if (result.Select(p => p.Code.ToUpperInvariant()).Distinct().Count() != result.Count ||
            result.Any(p => p.Dependencies.Any(code => result.All(other => other.Code != code))))
            throw new InvalidOperationException("Danh mục quyền V2 không hợp lệ.");
        return result.AsReadOnly();
    }
}
