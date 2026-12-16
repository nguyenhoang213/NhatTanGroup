using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Services.AuthorizationV2;

public static class AuthorizationAdministrationDisplayV2
{
    public static string Module(string module) => Modules.GetValueOrDefault(module, module);
    public static string Action(string action) => Actions.GetValueOrDefault(action, action);
    public static string Group(string module, PermissionCategoryV2 category) => category == PermissionCategoryV2.Personal ? "Không gian cá nhân" : module switch
    {
        "Dashboard" or "ExecutiveDashboard" => "Tổng quan", "Employees" or "Biometrics" or "Candidates" or "Contracts" or "ContractTypes" or "ProfileChanges" => "Nhân sự",
        "Branches" or "Departments" or "Positions" => "Tổ chức", "WorkTasks" or "WorkManagement" or "WorkReports" or "Workspaces" => "Công việc",
        "Leave" or "Overtime" or "AttendanceExplanation" or "LeaveTypes" or "LeaveBalances" or "OvertimeTypes" or "OvertimeRates" or "Holidays" => "Đơn từ",
        "Documents" => "Tài liệu", "InternalNews" => "Thông báo nội bộ", "Accounts" or "ApprovalWorkflows" => "Quản trị", "SalarySettings" or "PayrollComponents" or "PayrollTemplates" or "Payroll" => "Quản lý tiền lương", _ => "Lịch và chấm công"
    };
    public static string Scope(DataScopeV2? scope) => scope switch
    {
        DataScopeV2.All => "Toàn công ty", DataScopeV2.OwnBranch => "Chi nhánh của mình",
        DataScopeV2.OwnDepartment => "Phòng ban trong chi nhánh của mình", DataScopeV2.Self => "Bản thân",
        DataScopeV2.CustomBranches => "Các chi nhánh được chọn", _ => "Chưa có phạm vi hợp lệ"
    };
    public static string Source(PermissionSourceV2 source) => source switch
    {
        PermissionSourceV2.SuperAdmin => "SuperAdmin", PermissionSourceV2.UserDeny => "Từ chối riêng",
        PermissionSourceV2.UserAllow => "Cấp riêng", PermissionSourceV2.Role => "Vai trò",
        PermissionSourceV2.Default => "Quyền mặc định", _ => "Chưa được cấp"
    };
    private static readonly Dictionary<string, string> Modules = new()
    {
        ["InternalNews"] = "Bản tin nội bộ",
        ["Documents"] = "Quản lý tài liệu",
        ["Biometrics"] = "Sinh trắc học nhân viên",
        ["ExecutiveDashboard"] = "Dashboard điều hành",
        ["SalarySettings"] = "Thiết lập lương nhân viên", ["PayrollComponents"] = "Thành phần lương", ["PayrollTemplates"] = "Mẫu bảng lương",
        ["Payroll"] = "Bảng lương",
        ["PersonalPayroll"]="Phiếu lương của tôi",
        ["Dashboard"] = "Tổng quan quản lý", ["Employees"] = "Nhân viên", ["Candidates"] = "Ứng viên", ["Contracts"] = "Hợp đồng",
        ["ContractTypes"] = "Loại hợp đồng", ["ProfileChanges"] = "Duyệt thay đổi hồ sơ", ["Branches"] = "Chi nhánh", ["Departments"] = "Phòng ban", ["Positions"] = "Chức vụ",
        ["Shifts"] = "Ca làm việc", ["SchedulePatterns"] = "Mẫu lịch", ["Schedules"] = "Lịch làm việc", ["ManagedAttendance"] = "Quản lý chấm công",
        ["AttendanceDevices"] = "Thiết bị chấm công", ["AttendanceMappings"] = "Ánh xạ chấm công", ["AttendanceEvents"] = "Sự kiện chấm công", ["AttendanceClosing"] = "Chốt công",
        ["AttendanceExplanation"] = "Giải trình chấm công", ["Leave"] = "Nghỉ phép", ["Overtime"] = "Tăng ca", ["LeaveTypes"] = "Loại nghỉ",
        ["LeaveBalances"] = "Số dư phép", ["OvertimeTypes"] = "Loại tăng ca", ["OvertimeRates"] = "Hệ số tăng ca", ["Holidays"] = "Ngày lễ",
        ["WorkTasks"] = "Giao công việc", ["WorkManagement"] = "Quản lý công việc", ["WorkReports"] = "Báo cáo công việc", ["Accounts"] = "Tài khoản", ["ApprovalWorkflows"] = "Quy trình duyệt",
        ["PersonalDashboard"] = "Tổng quan cá nhân", ["PersonalProfile"] = "Hồ sơ của tôi", ["PersonalProfileChanges"] = "Đề nghị thay đổi hồ sơ của tôi",
        ["PersonalContracts"] = "Hợp đồng của tôi", ["PersonalSchedule"] = "Lịch của tôi", ["PersonalAttendance"] = "Chấm công của tôi",
        ["PersonalLeave"] = "Đơn nghỉ của tôi", ["PersonalOvertime"] = "Đơn tăng ca của tôi", ["PersonalAttendanceExplanation"] = "Giải trình của tôi",
        ["PersonalNotifications"] = "Thông báo của tôi", ["PersonalWorkTasks"] = "Công việc của tôi", ["PersonalWorkGroups"] = "Nhóm công việc cá nhân",
        ["PersonalWorkspaces"] = "Không gian công việc chung", ["Workspaces"] = "Thành viên không gian theo phạm vi"
    };
    private static readonly Dictionary<string, string> Actions = new()
    {
        ["Publish"] = "Công khai và gửi thông báo",
        ["Register"] = "Đăng ký sinh trắc học", ["Sync"] = "Đồng bộ sinh trắc học",
        ["Personnel"] = "Xem nhân sự", ["Attendance"] = "Xem chấm công", ["Work"] = "Xem công việc", ["Payroll"] = "Xem tiền lương",
        ["Requests"] = "Xem đơn từ", ["Reports"] = "Xem báo cáo cơ sở", ["Alerts"] = "Xem cảnh báo điều hành",
        ["ResetPassword"] = "Cấp lại mật khẩu tài khoản",
        ["ChangeOwnPassword"] = "Đổi mật khẩu của mình",
        ["Bulk"] = "Thiết lập hàng loạt", ["Import"] = "Nhập Excel", ["Formula"] = "Quản lý và chạy thử công thức",
        ["Calculate"] = "Tính lương", ["ManualIncome"] = "Nhập thưởng và thu nhập", ["ManualDeduction"] = "Nhập khấu trừ", ["Withdraw"] = "Thu hồi", ["Release"] = "Phát hành phiếu lương", ["Payments"] = "Quản lý thanh toán",
        ["Acknowledge"]="Xác nhận nhận phiếu",["Inquiry"]="Yêu cầu giải trình lương",["Inquiries"]="Xử lý giải trình lương",
        ["Overview"]="Xem tổng quan tiền lương",
        ["View"] = "Xem", ["Create"] = "Thêm", ["Edit"] = "Sửa", ["Delete"] = "Xóa", ["Export"] = "Xuất Excel", ["Download"] = "Tải tệp",
        ["Manage"] = "Quản lý", ["DeleteDocument"] = "Xóa tài liệu", ["Cancel"] = "Hủy", ["Renew"] = "Gia hạn", ["Terminate"] = "Chấm dứt",
        ["Status"] = "Đổi trạng thái", ["Plan"] = "Lập lịch", ["Save"] = "Lưu lịch", ["History"] = "Lịch sử", ["Resolve"] = "Xử lý ánh xạ", ["Reprocess"] = "Xử lý lại",
        ["Approve"] = "Duyệt", ["Reject"] = "Từ chối", ["Confirm"] = "Xác nhận", ["Report"] = "Báo cáo", ["Assign"] = "Giao việc", ["Reassign"] = "Chuyển người duyệt",
        ["Submit"] = "Gửi duyệt", ["Reopen"] = "Mở lại", ["Recalculate"] = "Tính lại công", ["Adjust"] = "Điều chỉnh công",
        ["RequestChange"] = "Đề nghị thay đổi", ["Subscribe"] = "Đăng ký thông báo", ["Progress"] = "Cập nhật tiến độ", ["Checklist"] = "Danh sách kiểm tra",
        ["Comment"] = "Bình luận", ["Attach"] = "Đính kèm", ["SubmitResult"] = "Nộp kết quả", ["SavePreference"] = "Lưu tùy chọn", ["Review"] = "Nghiệm thu", ["ManageReportForms"]="Quản lý mẫu báo cáo công việc",
        ["UseTemplates"]="Sử dụng mẫu", ["ManageTemplates"]="Tạo và chỉnh sửa mẫu gốc", ["ShareTemplates"]="Chia sẻ mẫu", ["ArchiveTemplates"]="Lưu trữ mẫu", ["RestoreTemplates"]="Khôi phục mẫu", ["DeleteTemplates"]="Xóa mẫu", ["PublishTemplates"]="Xuất bản mẫu toàn hệ thống",
        ["SharedView"] = "Xem việc chung", ["SharedCreate"] = "Tạo việc chung", ["MoveSpace"] = "Chuyển không gian công việc",
        ["Accept"]="Tiếp nhận công việc", ["RequestExtension"]="Xin gia hạn", ["DecideExtension"]="Quyết định gia hạn", ["RequestTransfer"]="Yêu cầu chuyển giao", ["DecideTransfer"]="Quyết định chuyển giao", ["RequestReopen"]="Yêu cầu mở lại", ["DecideReopen"]="Quyết định mở lại",
        ["ManageMembers"] = "Quản lý thành viên", ["ManageRoles"] = "Thay đổi vai trò không gian", ["TransferOwnership"] = "Chuyển quyền sở hữu",
        ["ManageDocuments"]="Quản lý tài liệu chung", ["Archive"] = "Lưu trữ", ["Restore"] = "Khôi phục", ["CreateGroup"] = "Tạo nhóm chung", ["EditGroup"] = "Sửa nhóm chung", ["Configure"] = "Cấu hình quyền và riêng tư", ["MoveTask"] = "Chuyển nhóm công việc chung", ["AddMember"] = "Thêm nhân viên theo phạm vi"
        , ["ManageFolders"] = "Quản lý thư mục tài liệu"
    };
}
