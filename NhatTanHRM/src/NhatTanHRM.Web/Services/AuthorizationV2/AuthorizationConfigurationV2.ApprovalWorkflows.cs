using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Services.AuthorizationV2;

public sealed partial class AuthorizationConfigurationV2
{
    private const string WorkflowGrantReason = "Tự động cấp theo quy trình duyệt đơn.";
    private const string WorkflowRevokeReason = "Tự động thu hồi: không còn cấu hình duyệt đang hoạt động cho loại đơn này.";

    // Called inside the workflow transaction, after its changes have been saved.
    internal async Task<IReadOnlyList<string>> SynchronizeWorkflowReviewersAsync(string actorId, string requestType,
        IReadOnlyCollection<int> employeeIds, CancellationToken ct)
    {
        if (db.Database.IsRelational() && db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Đồng bộ quyền duyệt cần cùng giao dịch với cấu hình quy trình.");
        if (db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Cần lưu cấu hình quy trình trước khi đồng bộ quyền.");
        var definition = ApprovalRequestTypes.Find(requestType) ?? throw new RequestRuleException("Loại đơn không hợp lệ.");
        var reviewCodes = new[] { definition.ApprovePermission, definition.RejectPermission }.Distinct().ToHashSet();
        var codes = reviewCodes.Append(definition.ViewPermission).ToHashSet();
        var download = definition.ViewPermission[..^5] + ".Download";
        if (PermissionCatalogV2.Find(download) is not null) codes.Add(download);
        var catalog = await db.AuthV2Permissions.Where(row => codes.Contains(row.Code)).ToDictionaryAsync(row => row.Code, ct);
        var assigned = await db.ApprovalWorkflows.AsNoTracking()
            .Where(row => row.IsActive && row.RequestTypeCode == requestType)
            .SelectMany(row => row.Steps).SelectMany(step => step.Approvers)
            .Where(person => employeeIds.Contains(person.EmployeeId)).Select(person => person.EmployeeId).Distinct().ToListAsync(ct);
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.EmployeeID.HasValue && employeeIds.Contains(user.EmployeeID.Value))
            .Select(user => new { user.Id, EmployeeId = user.EmployeeID!.Value }).ToListAsync(ct);
        var userIds = users.Select(user => user.Id).ToArray();
        var superUsers = await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
            where userIds.Contains(membership.UserId) && role.NormalizedName == "SUPERADMIN" select membership.UserId).ToListAsync(ct);
        var overrides = await db.AuthV2UserOverrides.Where(row => userIds.Contains(row.UserId)).ToListAsync(ct);
        var plans = new List<(string UserId, Dictionary<string, OverrideEffectV2?> Changes)>();
        foreach (var user in users.Where(user => !superUsers.Contains(user.Id)))
        {
            var changes = new Dictionary<string, OverrideEffectV2?>();
            var hasAssignment = assigned.Contains(user.EmployeeId);
            if (hasAssignment && (catalog.Count != codes.Count || catalog.Values.Any(row => !row.IsActive || row.CodeNormalized != row.Code.ToUpperInvariant())))
                throw new RequestRuleException("Không thể cấp quyền duyệt: có quyền nghiệp vụ chưa được cấu hình hoặc đã bị vô hiệu hóa trong Authorization V2.");
            foreach (var code in codes)
            {
                if (!catalog.TryGetValue(code, out var permission)) continue;
                var current = overrides.SingleOrDefault(row => row.UserId == user.Id && row.PermissionId == permission.Id);
                if (hasAssignment)
                {
                    if (!(await engine.CheckAsync(user.Id, code, ct)).Allowed) changes[code] = OverrideEffectV2.Allow;
                }
                else if (reviewCodes.Contains(code))
                {
                    // A user Deny also masks grants inherited from roles/default permissions.
                    if (current?.Effect != OverrideEffectV2.Deny) changes[code] = OverrideEffectV2.Deny;
                }
                else if (current is { Effect: OverrideEffectV2.Allow, Reason: WorkflowGrantReason }) changes[code] = null;
            }
            if (changes.Count > 0) plans.Add((user.Id, changes));
        }
        if (plans.Count == 0) return [];
        if (!await engine.IsSuperAdminAsync(actorId, ct))
            throw new RequestRuleException("Lần lưu này cần cấp hoặc thu hồi quyền Authorization V2. Chỉ SuperAdmin duy nhất được thực hiện thay đổi phân quyền.");
        var policy = await db.AuthV2PolicyState.SingleOrDefaultAsync(row => row.Slot == 1, ct);
        if (policy is null) { policy = new() { Slot = 1, Version = 0 }; db.AuthV2PolicyState.Add(policy); }
        policy.Version = checked(policy.Version + 1);
        policy.ActorUserId = actorId; policy.UpdatedAt = clock.GetUtcNow();
        foreach (var plan in plans)
        {
            var before = overrides.Where(row => row.UserId == plan.UserId).Select(row => new { row.PermissionId, row.Effect, row.Reason }).ToArray();
            foreach (var (code, effect) in plan.Changes)
            {
                var id = catalog[code].Id;
                var current = overrides.SingleOrDefault(row => row.UserId == plan.UserId && row.PermissionId == id);
                if (effect is null) { if (current is not null) db.AuthV2UserOverrides.Remove(current); continue; }
                if (current is null) { current = new() { UserId = plan.UserId, PermissionId = id }; db.AuthV2UserOverrides.Add(current); }
                current.Effect = effect.Value; current.ActorUserId = actorId; current.UpdatedAt = clock.GetUtcNow();
                current.Reason = effect == OverrideEffectV2.Allow ? WorkflowGrantReason : WorkflowRevokeReason;
            }
            db.AuthV2AuditLogs.Add(new()
            {
                ActorUserId = actorId, EntityKey = "Overrides:" + plan.UserId, PolicyVersion = policy.Version,
                CreatedAt = clock.GetUtcNow(), Reason = $"Đồng bộ quyền theo cấu hình {definition.Name}.",
                BeforeJson = JsonSerializer.Serialize(before),
                AfterJson = JsonSerializer.Serialize(new { RequestType = requestType, Changes = plan.Changes, HasActiveAssignment = assigned.Contains(users.Single(user => user.Id == plan.UserId).EmployeeId) })
            });
        }
        await db.SaveChangesAsync(ct);
        return plans.Select(plan => plan.UserId).ToArray();
    }
}
