using NhatTanHRM.Tests.Shared;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Tests.WorkRequestNotification;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


static PermissionScopeSnapshot Scope(bool company = false, bool self = false,
    int[]? branches = null, int[]? departments = null, int employeeId = 20, bool userAllow = false) =>
    AuthorizationV2ScopeFixture.Grant(company ? DataScopeV2.All : self ? DataScopeV2.Self :
        departments != null ? DataScopeV2.OwnDepartment : DataScopeV2.CustomBranches,
        employee: employeeId, department: departments?.Single() ?? 3, branches: branches, userAllow: userAllow);

static void Check(string name, bool condition)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine($"PASS {name}");
}

var target = new PermissionResource(10, 7, 3);
var company = Scope(company: true);
var branch = Scope(branches: [7]);
var otherBranch = Scope(branches: [8]);
var department = Scope(departments: [3], userAllow: true);
var otherDepartment = Scope(departments: [4]);
var self = Scope(self: true);
var deniedBranch = AuthorizationV2ScopeFixture.Deny(branch);

foreach (var kind in new[] { WorkRequestKind.Leave, WorkRequestKind.Overtime,
    WorkRequestKind.AttendanceExplanation })
{
    var module = WorkRequestNotificationAccess.Module(kind);
    Check($"Mã quyền {kind}", module == kind.ToString());
    Check($"Duyệt theo quyền vai trò hoặc quyền riêng {kind}",
        WorkRequestNotificationAccess.CanReview(company, branch, null, 20, target) &&
        WorkRequestNotificationAccess.CanReview(company, null, department, 20, target));
    Check($"Từ chối khác phạm vi {kind}",
        !WorkRequestNotificationAccess.CanReview(company, otherBranch, otherDepartment, 20, target) &&
        !WorkRequestNotificationAccess.CanReview(otherBranch, company, null, 20, target) &&
        !WorkRequestNotificationAccess.CanReview(company, deniedBranch, null, 20, target));
    Check($"Scope phòng ban V2 không vượt sang chi nhánh khác {kind}",
        !WorkRequestNotificationAccess.CanReview(company, null, department, 20, new PermissionResource(10, 8, 3)));
    Check($"Không tự duyệt {kind}",
        !WorkRequestNotificationAccess.CanReview(company, company, company, 10, target));
    Check($"Không nhận push khi thiếu Subscribe {kind}",
        !WorkRequestNotificationAccess.CanPushReview(company, company, null, null, 20, target) &&
        !WorkRequestNotificationAccess.CanPushReview(company, company, null, otherBranch, 20, target));
    Check($"Nhận push khi đủ quyền và phạm vi {kind}",
        WorkRequestNotificationAccess.CanPushReview(company, branch, null, department, 20, target));
    var personalSubscribe = AuthorizationV2ScopeFixture.Grant(DataScopeV2.All, permission: "PersonalNotifications.Subscribe");
    Check($"Subscribe bản thân V2 cho phép người duyệt nhận đơn người khác, vẫn chặn sai scope và tự duyệt {kind}",
        personalSubscribe.V2Scope?.Kind == DataScopeV2.Self &&
        WorkRequestNotificationAccess.CanPushReview(company, branch, null, personalSubscribe, 20, target) &&
        !WorkRequestNotificationAccess.CanPushReview(company, otherBranch, null, personalSubscribe, 20, target) &&
        !WorkRequestNotificationAccess.CanPushReview(company, branch, null, personalSubscribe, 10, target));
    Check($"Mặc định từ chối tài khoản không hoạt động hoặc quyền bị thu hồi {kind}",
        !WorkRequestNotificationAccess.CanReview(null, company, null, 20, target) &&
        !WorkRequestNotificationAccess.CanPushReview(company, company, null, null, 20, target));
    Check($"Quyền bản thân không duyệt người khác {kind}",
        !WorkRequestNotificationAccess.CanReview(self, self, null, 20, target));
    var decided = WorkRequestRules.Decision(WorkRequestStatus.Pending, "approve", reviewer: true);
    var secondDecisionRejected = false;
    try { WorkRequestRules.Decision(decided, "reject", reviewer: true); }
    catch (RequestRuleException) { secondDecisionRejected = true; }
    Check($"Đơn đã duyệt không thể được người khác duyệt lại {kind}", secondDecisionRejected);
}

var sentAt = DateTime.UtcNow.Date.AddHours(12);
var notifications = new[]
{
    new Notification { Id = 1, Category = NotificationCategory.Leave, Target = NotificationTarget.WorkRequest,
        Title = "Có đơn chờ duyệt", SentAtUtc = sentAt },
    new Notification { Id = 2, Category = NotificationCategory.Leave, Target = NotificationTarget.WorkRequest,
        Title = "Có đơn chờ duyệt", SentAtUtc = sentAt, ReadAtUtc = sentAt },
    new Notification { Id = 3, Category = NotificationCategory.Overtime, Target = NotificationTarget.WorkRequest,
        Title = "Có đơn chờ duyệt", SentAtUtc = sentAt },
    new Notification { Id = 4, Category = NotificationCategory.Leave, Target = NotificationTarget.WorkRequest,
        Title = "Có đơn chờ duyệt", SentAtUtc = sentAt.AddDays(-2) }
};
var groups = NotificationDisplay.GroupSimilar(notifications);
Check("Thông báo cùng loại trong ngày được gom mà không mất mục", groups.Count == 3 &&
    groups[0].Items.Select(item => item.Id).SequenceEqual([1L, 2L]) &&
    groups.Sum(group => group.Items.Count) == notifications.Length && groups[0].UnreadCount == 1);
Console.WriteLine("Kiểm thử thông báo hoàn tất.");

    }
}

