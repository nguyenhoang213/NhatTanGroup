using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Services.AuthorizationV2;

public sealed record SidebarRouteV2(string Controller, string Action, string? Kind = null, bool? Review = null);
public sealed record SidebarItemV2(string Key, string Title, string Icon, SidebarRouteV2 Route, string Endpoint,
    IReadOnlyList<string> Permissions);
public sealed record SidebarGroupV2(string Title, IReadOnlyList<SidebarItemV2> Items);
public sealed record SidebarSectionV2(string Key, string Title, IReadOnlyList<SidebarGroupV2> Groups);
public sealed record SidebarPreviewV2(string UserId, long PolicyVersion, IReadOnlyList<SidebarSectionV2> Sections);
public sealed record SidebarEntryV2(string Area, string Group, string Key, string Title, string Icon,
    SidebarRouteV2 Route, SidebarRouteV2? CreateFallback = null, bool System = false);

// Shared by the executing layout and permission preview.
public sealed class SidebarServiceV2(ApplicationDbContext db, IAuthorizationStoreV2? store = null)
{
    public static IReadOnlyList<SidebarEntryV2> Entries { get; } = Array.AsReadOnly(new SidebarEntryV2[]
    {
        new("personal", "Tổng quan", "home", "Tổng quan cá nhân", "bi-grid", new("Home", "Index")),
        new("personal", "Tổng quan", "executive-dashboard", "Dashboard điều hành", "bi-speedometer2", new("ExecutiveDashboard", "Index")),
        new("personal", "Hồ sơ", "profile", "Hồ sơ của tôi", "bi-person-vcard", new("MyProfile", "Index"), new("MyProfile", "RequestChange")),
        new("personal", "Hồ sơ", "my-contracts", "Hợp đồng của tôi", "bi-file-earmark-person", new("EmployeeContract", "Mine")),
        new("personal","Hồ sơ","my-payslips","Phiếu lương của tôi","bi-receipt",new("MyPayslips","Index")),
        new("personal", "Lịch và chấm công", "my-schedule", "Lịch của tôi", "bi-calendar-week", new("MySchedule", "Index")),
        new("personal", "Lịch và chấm công", "my-attendance", "Chấm công của tôi", "bi-calendar2-check", new("PersonalAttendance", "Index")),
        new("personal", "Đơn từ", "my-leave", "Nghỉ phép của tôi", "bi-calendar-minus", new("WorkRequests", "Index", "Leave", false), new("WorkRequests", "Create", "Leave")),
        new("personal", "Đơn từ", "my-overtime", "Tăng ca của tôi", "bi-clock-history", new("WorkRequests", "Index", "Overtime", false), new("WorkRequests", "Create", "Overtime")),
        new("personal", "Đơn từ", "my-explanation", "Giải trình của tôi", "bi-file-earmark-text", new("AttendanceExplanation", "Index")),
        new("personal", "Công việc", "my-work", "Công việc của tôi", "bi-check2-square", new("MyWork", "Index"), new("MyWork", "Create")),
        new("personal", "Thông báo", "news", "Bản tin nội bộ", "bi-newspaper", new("News", "Index")),
        new("personal", "Thông báo", "notifications", "Thông báo của tôi", "bi-bell", new("Notifications", "Index")),
        new("management", "Tổng quan và phê duyệt", "management-home", "Tổng quan quản lý", "bi-speedometer2", new("Home", "Management")),
        new("management", "Tổng quan và phê duyệt", "approval-inbox", "Chờ tôi duyệt", "bi-inbox", new("ApprovalInbox", "Index")),
        new("management", "Nhân sự", "employees", "Nhân viên", "bi-people", new("Employee", "Index"), new("Employee", "Create")),
        new("management", "Nhân sự", "probation-employees", "Nhân viên thử việc", "bi-person-badge", new("Employee", "Probation")),
        new("management", "Nhân sự", "candidates", "Tuyển dụng", "bi-person-vcard", new("CandidateApplicants", "Index"), new("CandidateApplicants", "Create")),
        new("management", "Nhân sự", "contracts", "Hợp đồng lao động", "bi-file-earmark-text", new("EmployeeContract", "Index"), new("EmployeeContract", "Create")),
        new("management", "Nhân sự", "contract-types", "Loại hợp đồng", "bi-tags", new("ContractType", "Index"), new("ContractType", "Create")),
        new("management", "Nhân sự", "profile-review", "Duyệt thay đổi hồ sơ", "bi-clipboard-check", new("EmployeeChangeRequests", "Index")),
        new("management","Quản lý tiền lương","payroll-overview","Tổng quan","bi-pie-chart",new("PayrollOverview","Index")),
        new("management", "Quản lý tiền lương", "payroll", "Bảng lương", "bi-cash-stack", new("Payroll", "Index")),
        new("management", "Quản lý tiền lương", "salary-settings", "Thiết lập lương nhân viên", "bi-person-gear", new("SalarySettings", "Index")),
        new("management", "Quản lý tiền lương", "payroll-templates", "Mẫu bảng lương", "bi-layout-text-window", new("PayrollTemplates", "Index")),
        new("management", "Quản lý tiền lương", "payroll-components", "Thành phần lương", "bi-list-columns", new("PayrollComponents", "Index")),
        new("management","Quản lý tiền lương","payroll-payments","Thanh toán lương","bi-credit-card",new("PayrollPayments","Index")),
        new("management","Quản lý tiền lương","payroll-reports","Báo cáo tiền lương","bi-bar-chart",new("PayrollReports","Index")),
        new("management", "Lịch làm việc", "schedules", "Sắp xếp lịch", "bi-calendar-week", new("WorkSchedule", "Index")),
        new("management", "Lịch làm việc", "shifts", "Ca làm việc", "bi-clock", new("WorkShift", "Index"), new("WorkShift", "Edit")),
        new("management", "Lịch làm việc", "patterns", "Mẫu lịch", "bi-arrow-repeat", new("WorkSchedulePattern", "Index"), new("WorkSchedulePattern", "Edit")),
        new("management", "Chấm công", "attendance", "Quản lý chấm công", "bi-calendar2-check", new("ManagedAttendance", "Index")),
        new("management", "Chấm công", "attendance-closing", "Chốt công", "bi-calendar2-check-fill", new("AttendanceClosing", "Index")),
        new("management", "Chấm công", "devices", "Thiết bị chấm công", "bi-hdd-network", new("Attendance", "Index")),
        new("management", "Chấm công", "mappings", "Ánh xạ nhân viên", "bi-diagram-2", new("Attendance", "Mappings"), new("Attendance", "Mapping")),
        new("management", "Chấm công", "events", "Dữ liệu chấm công", "bi-database", new("Attendance", "Events")),
        new("management", "Đơn từ", "leave-review", "Duyệt nghỉ phép", "bi-calendar-minus", new("WorkRequests", "Index", "Leave", true)),
        new("management", "Đơn từ", "overtime-review", "Duyệt tăng ca", "bi-clock-history", new("WorkRequests", "Index", "Overtime", true)),
        new("management", "Đơn từ", "explanation-review", "Duyệt giải trình", "bi-clipboard-check", new("AttendanceExplanation", "Review")),
        new("management", "Đơn từ", "leave-balances", "Số dư phép", "bi-pie-chart", new("LeaveManagement", "Balances")),
        new("management", "Đơn từ", "leave-types", "Loại nghỉ phép", "bi-list-check", new("LeaveManagement", "Index"), new("LeaveManagement", "Type")),
        new("management", "Đơn từ", "overtime-types", "Loại tăng ca", "bi-list-check", new("LeaveManagement", "OvertimeTypes")),
        new("management", "Đơn từ", "overtime-rates", "Hệ số tăng ca", "bi-sliders", new("OvertimeSettings", "Index")),
        new("management", "Đơn từ", "holidays", "Ngày lễ", "bi-calendar-event", new("CompanyHolidays", "Index"), new("CompanyHolidays", "Edit")),
        new("management", "Công việc", "system-work", "Phân công công việc", "bi-person-check", new("SystemWork", "Index"), System: true),
        new("management", "Công việc", "work-reports", "Báo cáo công việc", "bi-bar-chart", new("WorkReports", "Index")),
        new("management", "Tài liệu", "documents", "Quản lý tài liệu", "bi-folder2-open", new("Documents", "Index")),
        new("management", "Cơ cấu tổ chức", "branches", "Chi nhánh", "bi-building", new("Branch", "Index"), new("Branch", "Create")),
        new("management", "Cơ cấu tổ chức", "departments", "Phòng ban", "bi-diagram-3", new("Department", "Index"), new("Department", "Create")),
        new("management", "Cơ cấu tổ chức", "positions", "Chức vụ", "bi-person-badge", new("Position", "Index"), new("Position", "Create")),
        new("management", "Tài khoản", "accounts", "Quản lý tài khoản", "bi-people-fill", new("AccountManagement", "Index"), new("AccountManagement", "Create")),
        new("system", "Phân quyền", "defaults", "Quyền mặc định", "bi-shield-check", new("AuthorizationV2", "Defaults"), System: true),
        new("system", "Phân quyền", "roles", "Nhóm vai trò", "bi-person-badge", new("AuthorizationV2", "Roles"), System: true),
        new("system", "Phân quyền", "user-permissions", "Phân quyền tài khoản", "bi-shield-check", new("AuthorizationV2", "Accounts"), System: true),
        new("system", "Phân quyền", "approval-workflows", "Quy trình duyệt đơn", "bi-diagram-3", new("Branch", "Workflows")),
        new("system", "Hệ thống", "admin", "Quản trị hệ thống", "bi-shield-lock", new("Admin", "Index"), System: true)
    });

    public async Task<SidebarPreviewV2?> BuildAsync(string userId, CancellationToken ct = default)
    {
        using var unfilteredMetadata = db.SuspendAuthorizationScopeV2();
        var state = await (store ?? new RequestAuthorizationStoreV2(db)).LoadAsync(userId, ct);
        if (state is null) return null;
        var items = new List<(SidebarEntryV2 Definition, SidebarItemV2 Item)>();
        var engine = new AuthorizationEngineV2(new SnapshotStore(state));
        var evaluator = new EndpointAuthorizationEvaluatorV2(engine);
        var resolver = new EndpointResourceResolverV2(db);
        var enabled = state.PolicyVersion > 0 && state.Account.Active && state.Account.RoleCount == 1 &&
            !(state.Account.LockoutEnd > DateTimeOffset.UtcNow) && (state.Account.VerifiedSuperAdmin || state.Scope?.IsValid == true);
        foreach (var definition in Entries)
        {
            if (!enabled) break;
            if (definition.System)
            {
                if (await engine.IsSuperAdminAsync(userId, ct))
                    items.Add((definition, new(definition.Key, definition.Title, definition.Icon, definition.Route, "SingletonSuperAdmin", [])));
                continue;
            }
            foreach (var route in new[] { definition.Route, definition.CreateFallback }.OfType<SidebarRouteV2>())
            {
                var endpoint = EndpointRegistryV2.Find(route.Controller, route.Action, "GET")
                    ?? throw new InvalidOperationException("Menu chưa có endpoint GET trong registry: " + definition.Key);
                var args = new Dictionary<string, object?>();
                if (route.Kind is not null) args["kind"] = Enum.Parse<WorkRequestKind>(route.Kind);
                if (route.Review.HasValue) args["review"] = route.Review.Value;
                var resolution = await resolver.ResolveAsync(endpoint, args, state.Account, ct);
                    resolution = await AuthorizationRuntimePolicyV2.ResolveAsync(db, endpoint, args, state, resolution, ct);
                if ((await evaluator.EvaluateAsync(userId, resolution, state.PolicyVersion, ct)).Allowed != true) continue;
                if (definition.Key == "approval-inbox" && !await HasAssignedQueueAsync(engine, userId, state.Account.EmployeeId, ct)) continue;
                var title = route == definition.Route ? definition.Title : "Tạo mới · " + definition.Title;
                items.Add((definition, new(definition.Key, title, definition.Icon, route, endpoint.Key,
                    PermissionCodes(resolution).Distinct().ToArray())));
                break;
            }
        }
        return new(userId, state.PolicyVersion, ArrangeSections(items));
    }

    public static SidebarSectionV2[] ArrangeSections(IEnumerable<(SidebarEntryV2 Definition, SidebarItemV2 Item)> authorizedItems)
    {
        var items = authorizedItems.ToArray();
        return new[] { ("personal", "Cá nhân"), ("management", "Quản lý"), ("system", "Quản trị hệ thống") }
            .Select(area => new SidebarSectionV2(area.Item1, area.Item2,
                items.Where(i => i.Definition.Area == area.Item1).GroupBy(i => i.Definition.Group)
                    .Select(g => new SidebarGroupV2(g.Key, g.Key == "Quản lý tiền lương" ? CompactPayroll(g.Select(i => i.Item)) : g.Select(i => i.Item).ToArray())).ToArray()))
            .Where(s => s.Groups.Count > 0).ToArray();
    }

    private static SidebarItemV2[] CompactPayroll(IEnumerable<SidebarItemV2> source)
    {
        var items = source.ToArray();
        var groups = new[] {
            ("Kỳ lương", new[]{"payroll", "payroll-payments"}),
            ("Thiết lập lương", new[]{"salary-settings", "payroll-templates", "payroll-components"}),
            ("Báo cáo lương", new[]{"payroll-reports", "payroll-overview"}) };
        return groups.Select(g => {
            var item = g.Item2.Select(key => items.FirstOrDefault(i => i.Key == key)).FirstOrDefault(i => i != null);
            return item is null ? null : item with { Title = g.Item1 };
        }).OfType<SidebarItemV2>().ToArray();
    }

    private async Task<bool> HasAssignedQueueAsync(AuthorizationEngineV2 engine, string user, int? employeeId, CancellationToken ct)
    {
        if (!true || employeeId is null) return false;
        var types = new List<string>();
        foreach (var type in ApprovalRequestTypes.All)
            if ((await engine.CheckAsync(user, type.ViewPermission, ct)).Allowed &&
                ((await engine.CheckAsync(user, type.ApprovePermission, ct)).Allowed || (await engine.CheckAsync(user, type.RejectPermission, ct)).Allowed))
                types.Add(type.Code);
        return types.Count > 0 && await db.ApprovalInstances.AsNoTracking().AnyAsync(i => types.Contains(i.RequestTypeCode) &&
            i.Status == ApprovalInstanceStatus.Pending && i.RequesterEmployeeId != employeeId &&
            i.Steps.Any(s => s.StepOrder == i.CurrentStep && s.Status == ApprovalStepStatus.Pending &&
                s.Approvers.Any(a => a.UserId == user && a.EmployeeId == employeeId)), ct);
    }

    private static IEnumerable<string> PermissionCodes(EndpointResolutionV2 rule) => rule.Permissions.Concat(rule.AnyPermissions)
        .Concat(rule.Requirements.SelectMany(PermissionCodes)).Concat(rule.Choices.SelectMany(PermissionCodes));

    private sealed class SnapshotStore(AuthorizationStateV2 state) : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string id, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(id == state.Account.UserId ? state : null);
    }
}
