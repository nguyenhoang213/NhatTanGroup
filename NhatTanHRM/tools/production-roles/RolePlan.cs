using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.ProductionRoleDeployment;

internal sealed record RolePlan(string Name, string Code, DataScopeV2 Scope, string Description, string[] Permissions)
{
    private static string[] Codes(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    private static readonly string[] Personal = Codes("""
        PersonalDashboard.View PersonalProfile.View PersonalProfile.RequestChange PersonalProfileChanges.View
        PersonalSchedule.View PersonalAttendance.View PersonalContracts.View PersonalContracts.Download
        PersonalLeave.View PersonalLeave.Create PersonalLeave.Cancel PersonalLeave.Download
        PersonalOvertime.View PersonalOvertime.Create PersonalOvertime.Cancel PersonalOvertime.Download
        PersonalAttendanceExplanation.View PersonalAttendanceExplanation.Create PersonalAttendanceExplanation.Cancel PersonalAttendanceExplanation.Download
        PersonalNotifications.View PersonalNotifications.Edit PersonalNotifications.Subscribe
        PersonalWorkTasks.View PersonalWorkTasks.Create PersonalWorkTasks.Edit PersonalWorkTasks.Progress
        PersonalWorkTasks.Checklist PersonalWorkTasks.Comment PersonalWorkTasks.Attach PersonalWorkTasks.Download
        PersonalWorkTasks.SubmitResult PersonalWorkTasks.SavePreference PersonalWorkTasks.Accept
        PersonalWorkTasks.Review
        PersonalWorkTasks.RequestExtension PersonalWorkTasks.RequestTransfer PersonalWorkTasks.RequestReopen
        PersonalWorkTasks.SharedView PersonalWorkTasks.SharedCreate PersonalWorkGroups.View
        PersonalPayroll.View PersonalPayroll.Download PersonalPayroll.Acknowledge PersonalPayroll.Inquiry
        Accounts.ChangeOwnPassword
        """);
    private static RolePlan Make(string name, string code, DataScopeV2 scope, string description, string permissions, bool personal = true)
        => new(name, code, scope, description, (personal ? Personal : []).Concat(Codes(permissions)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray());

    public static readonly RolePlan[] All =
    [
        Make("Ban giám đốc", "NTG-EXECUTIVE", DataScopeV2.All,
            "Tổng quan, báo cáo, nhân sự, lương và công việc toàn công ty; không quản trị phân quyền.", """
            Dashboard.Manage ExecutiveDashboard.View ExecutiveDashboard.Personnel ExecutiveDashboard.Attendance
            ExecutiveDashboard.Work ExecutiveDashboard.Payroll ExecutiveDashboard.Requests ExecutiveDashboard.Reports ExecutiveDashboard.Alerts
            Employees.View Branches.View Departments.View Positions.View Contracts.View
            ManagedAttendance.View Leave.View Overtime.View AttendanceExplanation.View ProfileChanges.View
            Payroll.View Payroll.Overview Payroll.Report SalarySettings.View
            WorkManagement.View WorkReports.View WorkTasks.Assign
            """),
        Make("Hành chính nhân sự", "NTG-HR", DataScopeV2.All,
            "Nhân sự, hợp đồng, lịch, công, đơn từ và tính lương. Duyệt đơn theo workflow; không xóa hồ sơ.", """
            Dashboard.Manage Employees.View Employees.Create Employees.Edit
            Candidates.View Candidates.Create Candidates.Edit Candidates.Download
            Contracts.View Contracts.Create Contracts.Edit Contracts.Download Contracts.Renew Contracts.Terminate Contracts.Cancel
            ContractTypes.View ContractTypes.Create ContractTypes.Edit Branches.View Departments.View Positions.View
            Shifts.View Shifts.Create Shifts.Edit Shifts.Status SchedulePatterns.View SchedulePatterns.Create SchedulePatterns.Edit
            Schedules.View Schedules.Plan Schedules.Save Schedules.History Schedules.Submit Schedules.Publish
            ManagedAttendance.View AttendanceEvents.View
            ProfileChanges.View ProfileChanges.Approve ProfileChanges.Reject
            AttendanceExplanation.View AttendanceExplanation.Approve AttendanceExplanation.Reject AttendanceExplanation.Download
            Leave.View Leave.Approve Leave.Reject Leave.Download LeaveTypes.View LeaveBalances.View LeaveBalances.Edit
            Overtime.View Overtime.Approve Overtime.Reject Overtime.Confirm Overtime.Download Overtime.Report
            OvertimeRates.View Holidays.View
            AttendanceClosing.View AttendanceClosing.History AttendanceClosing.Recalculate AttendanceClosing.Submit AttendanceClosing.Confirm
            SalarySettings.View SalarySettings.Edit SalarySettings.History
            PayrollComponents.View PayrollTemplates.View Payroll.View Payroll.Create Payroll.Calculate
            Payroll.ManualIncome Payroll.ManualDeduction Payroll.Submit Payroll.Overview Payroll.Report
            WorkManagement.View WorkReports.View WorkTasks.Assign
            """),
        Make("Kế toán", "NTG-ACCOUNTING", DataScopeV2.All,
            "Đọc nhân sự, chốt công, tính lương và xuất báo cáo công/lương; không xuất hồ sơ nhân viên.", """
            Dashboard.Manage Employees.View Branches.View Departments.View Positions.View
            ManagedAttendance.View AttendanceClosing.View AttendanceClosing.History AttendanceClosing.Recalculate
            AttendanceClosing.Submit AttendanceClosing.Confirm AttendanceClosing.Export
            SalarySettings.View SalarySettings.History SalarySettings.Export
            PayrollComponents.View PayrollTemplates.View Payroll.View Payroll.Create Payroll.Calculate
            Payroll.ManualIncome Payroll.ManualDeduction Payroll.Submit Payroll.Overview Payroll.Report Payroll.Export
            """),
        Make("Quản lý cơ sở", "NTG-BRANCH-MANAGER", DataScopeV2.OwnBranch,
            "Phạm vi tài khoản OwnBranch: nhân sự, lịch, chấm công và công việc tại cơ sở; không lương/sinh trắc/xóa hồ sơ.", """
            Dashboard.Manage Employees.View Employees.Create Employees.Edit Branches.View Departments.View Positions.View
            Shifts.View SchedulePatterns.View Schedules.View Schedules.Plan Schedules.Save Schedules.History Schedules.Submit Schedules.Publish
            ManagedAttendance.View WorkManagement.View WorkReports.View WorkTasks.Assign
            """),
        Make("Trưởng bộ phận", "NTG-DEPARTMENT-HEAD", DataScopeV2.OwnDepartment,
            "Phạm vi tài khoản OwnDepartment: nhân sự và công việc. Lịch quản lý phòng ban chưa được endpoint hỗ trợ.", """
            Dashboard.Manage Employees.View Employees.Create Employees.Edit Departments.View Positions.View
            WorkManagement.View WorkReports.View WorkTasks.Assign
            """),
        Make("Nhân viên", "NTG-EMPLOYEE", DataScopeV2.Self,
            "Chức năng cá nhân, dữ liệu của chính nhân viên; không quyền quản lý.", ""),
        Make("Kỹ thuật IT", "NTG-IT", DataScopeV2.All,
            "Máy chấm công, ánh xạ, sự kiện và đăng ký/đồng bộ sinh trắc. Không xóa sinh trắc hay quản trị phân quyền.", """
            Employees.View Branches.View Departments.View Positions.View
            AttendanceDevices.View AttendanceDevices.Create AttendanceDevices.Edit
            AttendanceMappings.View AttendanceMappings.Create AttendanceMappings.Edit
            AttendanceEvents.View AttendanceEvents.Resolve AttendanceEvents.Reprocess
            Biometrics.View Biometrics.Register Biometrics.Sync Biometrics.History
            """),
        Make("Kiểm soát nội bộ", "NTG-INTERNAL-CONTROL", DataScopeV2.All,
            "Chỉ đọc chấm công và lịch sử lịch. Báo cáo công việc/chốt công và audit hệ thống chưa có quyền chỉ đọc phù hợp.", """
            PersonalDashboard.View ManagedAttendance.View Schedules.View Schedules.History
            """, true)
    ];

    // Existing English Employee is the same business group. Never rename or overwrite it.
    public string[] Names => Name == "Nhân viên" ? [Name.ToUpperInvariant(), "EMPLOYEE"] : [Name.ToUpperInvariant()];

    public static void Validate()
    {
        foreach (var plan in All)
        foreach (var code in plan.Permissions)
        {
            var permission = PermissionCatalogV2.Find(code) ?? throw new InvalidOperationException("Unknown permission: " + code);
            if (permission.Dependencies.Except(plan.Permissions).Any()) throw new InvalidOperationException("Missing dependency: " + code);
            _ = EndpointEvidence(code);
            if (code is "Employees.Export" or "Employees.Delete" or "Employees.DeleteDocument" or "Biometrics.Delete" || code.StartsWith("ApprovalWorkflows.") || code.StartsWith("Accounts.") && code != "Accounts.ChangeOwnPassword")
                throw new InvalidOperationException("Unrequested sensitive permission: " + code);
        }
    }

    public static string EndpointEvidence(string code)
    {
        var parts = code.Split('.');
        var direct = EndpointRegistryV2.All.FirstOrDefault(e => {
            var t = EndpointRegistryV2.Template(e);
            return !t.SuperAdminBoundary && t.Module == parts[0] && t.Operation == parts[1];
        });
        if (direct is not null) return direct.Key;
        var mapped = parts[0] switch
        {
            "PersonalDashboard" => ("Home", "Index"),
            "PersonalProfile" => ("MyProfile", parts[1] == "View" ? "Index" : "RequestChange"),
            "PersonalProfileChanges" => ("MyProfile", "MyRequests"),
            "PersonalContracts" => ("EmployeeContract", parts[1] == "View" ? "Mine" : "MineDownload"),
            "PersonalLeave" or "PersonalOvertime" => ("WorkRequests", parts[1] switch { "Create" => "Create", "Cancel" => "Decide", "Download" => "Evidence", _ => "Index" }),
            "PersonalAttendanceExplanation" => ("AttendanceExplanation", parts[1] switch { "Create" => "Create", "Cancel" => "Decide", "Download" => "Evidence", _ => "Index" }),
            "PersonalWorkTasks" => ("MyWork", parts[1] switch { "Review" => "ChangeStatus", "Accept" => "AcceptTask", "RequestExtension" or "RequestTransfer" or "RequestReopen" => "RequestOperation", "SharedView" => "Details", _ => "" }),
            "PersonalWorkGroups" => ("MyWork", "Index"),
            "WorkTasks" => ("MyWork", "Create"),
            "Accounts" when parts[1] == "ChangeOwnPassword" => ("Account", "ChangePassword"),
            "AttendanceDevices" => ("Attendance", parts[1] == "View" ? "Index" : "Device"),
            "AttendanceMappings" => ("Attendance", parts[1] == "View" ? "Mappings" : "Mapping"),
            "AttendanceEvents" => ("Attendance", parts[1] == "View" ? "Events" : parts[1]),
            "Leave" or "Overtime" => ("WorkRequests", parts[1] switch { "View" => "Index", "Download" => "Evidence", "Report" => "OvertimeReport", "Confirm" => "ConfirmOvertime", _ => "Decide" }),
            "AttendanceExplanation" => ("AttendanceExplanation", parts[1] switch { "View" => "Review", "Download" => "Evidence", _ => "Decide" }),
            "LeaveBalances" => ("LeaveManagement", parts[1] == "View" ? "Balances" : "SetBalance"),
            "Shifts" when parts[1] == "Edit" => ("WorkShift", "Edit"),
            "SchedulePatterns" => ("WorkSchedulePattern", "Edit"),
            "Schedules" when parts[1] is "Submit" or "Publish" => ("WorkSchedule", "ReviewAction"),
            "SalarySettings" when parts[1] == "History" => ("SalarySettings", "Detail"),
            "Payroll" when parts[1] is "ManualIncome" or "ManualDeduction" => ("Payroll", "Manual"),
            "ExecutiveDashboard" => ("ExecutiveDashboard", "Block"),
            _ => ("", "")
        };
        return EndpointRegistryV2.All.FirstOrDefault(e => e.Controller == mapped.Item1 && e.Action == mapped.Item2)?.Key
            ?? throw new InvalidOperationException("Planned permission has no reviewed endpoint: " + code);
    }
}
