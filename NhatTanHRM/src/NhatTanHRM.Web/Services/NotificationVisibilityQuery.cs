using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

// Read-side equivalent of Notifications.Open destination guards. Opening/mutating a notice
// still goes through the endpoint resolver. Keep parity tests when adding a destination.
public static class NotificationVisibilityQuery
{
    public static async Task<IQueryable<Notification>> BuildAsync(ApplicationDbContext db,
        AuthorizationStateV2 state, CancellationToken ct)
    {
        var actor = state.Account;
        var engine = new AuthorizationEngineV2(new Snapshot(state));
        var own = new AuthorizationResourceV2(actor.EmployeeId, actor.BranchId, actor.DepartmentId);
        async Task<bool> Personal(string code) => (await engine.AuthorizeAsync(actor.UserId, code, own, ct)).Allowed;
        async Task<bool> Has(string code) => (await engine.CheckAsync(actor.UserId, code, ct)).Allowed;
        var baseQuery = db.Notifications.AsNoTracking().Where(n => n.UserId == actor.UserId && n.DeletedAtUtc == null);
        if (!await Has("PersonalNotifications.View")) return baseQuery.Where(_ => false);

        var profileView = await engine.CheckAsync(actor.UserId, "ProfileChanges.View", ct);
        var profileAssigned = profileView.Allowed && (await Has("ProfileChanges.Approve") || await Has("ProfileChanges.Reject"));
        var profileParticipants = db.ApprovalInstances.Where(i => i.Steps.Any(s => s.Approvers.Any(a => a.UserId == actor.UserId)));
        var profiles = db.EmployeeChangeRequests.Where(_ => false);
        if (profileView.Allowed && profileView.Scope is { } profileScope)
            profiles = db.EmployeeChangeRequests.Where(r => !profileParticipants.Any(i => i.EmployeeChangeRequestId == r.RequestID)).Where(profileScope.Predicate<EmployeeChangeRequest>(
                r => r.EmployeeID, r => r.Employee.BranchID, r => r.Employee.DepartmentID));
        // A workflow participant uses the exact-assignment path instead of the management scope.
        if (profileAssigned)
            profiles = profiles.Union(db.EmployeeChangeRequests.Where(r => db.ApprovalInstances.Any(i =>
                i.EmployeeChangeRequestId == r.RequestID && i.Steps.Any(s => s.Approvers.Any(a => a.UserId == actor.UserId)))));
        var profileIds = profiles.Select(r => r.RequestID);

        async Task<IQueryable<int>> RequestIds(WorkRequestKind kind, string module, bool managementDecisionRequired)
        {
            var source = db.WorkRequests.Where(r => r.Kind == kind);
            var personal = actor.EmployeeActive && actor.EmployeeId is > 0 && await Personal("Personal" + module + ".View");
            var view = await engine.CheckAsync(actor.UserId, module + ".View", ct);
            var decision = await Has(module + ".Approve") || await Has(module + ".Reject");
            var result = source.Where(r => personal && r.EmployeeId == actor.EmployeeId);
            // The resolver selects the owner and then assigned path before the management path.
            var nonOwners = source.Where(r => !actor.EmployeeActive || r.EmployeeId != actor.EmployeeId);
            var participants = db.ApprovalInstances.Where(i => i.Steps.Any(s => s.Approvers.Any(a => a.UserId == actor.UserId)));
            if (view.Allowed && decision)
                result = result.Union(nonOwners.Where(r => participants.Any(i => i.WorkRequestId == r.Id)));
            if (view.Allowed && (!managementDecisionRequired || decision) && view.Scope is { } scope)
                result = result.Union(nonOwners.Where(r => !participants.Any(i => i.WorkRequestId == r.Id))
                    .Where(scope.Predicate<WorkRequest>(r => r.EmployeeId, r => r.BranchId, r => r.Employee.DepartmentID)));
            return result.Select(r => r.Id);
        }
        var leaveIds = await RequestIds(WorkRequestKind.Leave, "Leave", true);
        var overtimeIds = await RequestIds(WorkRequestKind.Overtime, "Overtime", true);
        var explanationIds = await RequestIds(WorkRequestKind.AttendanceExplanation, "AttendanceExplanation", false);
        var personalChanges = await Personal("PersonalProfileChanges.View");
        var contracts = await Has("Contracts.View");
        var personalContracts = await Personal("PersonalContracts.View");
        var schedule = await Personal("PersonalSchedule.View");
        var personalTasks = actor.EmployeeActive && actor.EmployeeId is > 0 && await Personal("PersonalWorkTasks.View");
        var sharedTasks = await Personal("PersonalWorkTasks.SharedView");
        var tasks = WorkWorkspaceAccess.Readable(db, actor.EmployeeId ?? -1)
            .Where(t => personalTasks && (t.WorkspaceId == null || sharedTasks));
        var taskIds = tasks.Select(t => t.Id);
        var closingPermission = await engine.CheckAsync(actor.UserId, "AttendanceClosing.View", ct);
        var closingPeriods = db.AttendanceClosingPeriods.Where(_ => false);
        if (closingPermission.Allowed && closingPermission.Scope is { } closingScope)
            closingPeriods = db.AttendanceClosingPeriods.Where(closingScope.Predicate<AttendanceClosingPeriod>(p => null, p => p.BranchId, p => null));
        var closingIds = closingPeriods.Select(p => p.Id);
        var payrollPermission = await engine.CheckAsync(actor.UserId,"Payroll.View",ct);
        var payrollBatches = db.PayrollBatches.Where(_ => false);
        if (payrollPermission.Allowed && payrollPermission.Scope is { Kind: Models.AuthorizationV2.DataScopeV2.All or Models.AuthorizationV2.DataScopeV2.OwnBranch or Models.AuthorizationV2.DataScopeV2.CustomBranches } payrollScope)
            payrollBatches = db.PayrollBatches.Where(payrollScope.Predicate<PayrollBatch>(p => null,p => p.BranchId,p => null));
        var payrollIds = payrollBatches.Select(p => p.Id);
        var schedulePermission = await engine.CheckAsync(actor.UserId, "Schedules.View", ct);
        var reviewQuery = db.ScheduleReviews.Where(r => false);
        if (schedulePermission.Allowed && schedulePermission.Scope is { Kind: Models.AuthorizationV2.DataScopeV2.All or Models.AuthorizationV2.DataScopeV2.OwnBranch or Models.AuthorizationV2.DataScopeV2.CustomBranches } reviewScope)
            reviewQuery = db.ScheduleReviews.Where(reviewScope.Predicate<ScheduleReview>(r => null, r => r.BranchId, r => null));
        var reviewIds = reviewQuery.Select(r => r.Id);
        var newsIds = db.NewsArticles.Where(a => actor.EmployeeActive && actor.EmployeeId.HasValue && a.Status == NewsArticleStatus.Published &&
            (a.AllEmployees || a.Recipients.Any(r => r.EmployeeId == actor.EmployeeId))).Select(a => a.Id);
        var personalPayroll=await engine.CheckAsync(actor.UserId,"PersonalPayroll.View",ct);

        // Preferences/reminder validity depend on the event key and task's current due date.
        // Read these in two sets, never one lookup per notice. Only small reminder metadata is materialized.
        var reminders = await (from n in baseQuery
            join t in db.WorkTasks on n.ReferenceId equals (int?)t.Id
            where n.Category == NotificationCategory.Work && n.Target == NotificationTarget.WorkTask &&
                (n.EventKey.StartsWith("WorkTask.DueSoon:") || n.EventKey.StartsWith("WorkTask.Overdue:"))
            select new { n.Id, n.EventKey, Task = new WorkTask { Id = t.Id, DueAt = t.DueAt, Status = t.Status, IsArchived = t.IsArchived } }).ToListAsync(ct);
        var leadMinutes = reminders.Count == 0 ? new Dictionary<WorkNoticeKind, int>() :
            await db.WorkNotificationPreferences.AsNoTracking().Where(p => p.UserId == actor.UserId &&
                (p.Kind == WorkNoticeKind.DueSoon || p.Kind == WorkNoticeKind.Overdue))
                .ToDictionaryAsync(p => p.Kind, p => p.LeadMinutes, ct);
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, WorkRecurrencePolicy.Zone("Asia/Ho_Chi_Minh"));
        var invalidReminders = reminders.Where(n => !WorkTaskNotices.ReminderCurrent(n.Task, n.EventKey, now,
            leadMinutes.GetValueOrDefault(WorkTaskNotices.Kind(n.EventKey), 60))).Select(n => n.Id).ToArray();
        var workNotices = WorkTaskNotices.Filter(db, baseQuery, false).Where(n => !invalidReminders.Contains(n.Id));

        var visible = workNotices.Where(n =>
            n.Target == NotificationTarget.News && n.ReferenceId.HasValue && newsIds.Contains(n.ReferenceId.Value) ||
            n.Target == NotificationTarget.ScheduleReview && n.ReferenceId.HasValue && reviewIds.Contains(n.ReferenceId.Value) ||
            n.Target == NotificationTarget.ProfileReview && n.ReferenceId.HasValue && profileIds.Contains(n.ReferenceId.Value) ||
            n.Target == NotificationTarget.PersonalProfileRequest && personalChanges && db.EmployeeChangeRequests.Any(r => r.RequestID == n.ReferenceId && r.EmployeeID == actor.EmployeeId) ||
            n.Target == NotificationTarget.ExpiringContracts && contracts ||
            n.Target == NotificationTarget.PersonalContract && personalContracts && db.EmployeeContracts.Any(c => c.ContractID == n.ReferenceId && c.EmployeeID == actor.EmployeeId) ||
            n.Target == NotificationTarget.PersonalSchedule && schedule ||
            n.Target == NotificationTarget.WorkRequest && n.ReferenceId.HasValue && (leaveIds.Contains(n.ReferenceId.Value) || overtimeIds.Contains(n.ReferenceId.Value)) ||
            n.Target == NotificationTarget.AttendanceExplanation && n.ReferenceId.HasValue && explanationIds.Contains(n.ReferenceId.Value) ||
            n.Target == NotificationTarget.WorkTask && n.ReferenceId.HasValue && taskIds.Contains(n.ReferenceId.Value) ||
            n.Target == NotificationTarget.AttendanceClosing && n.ReferenceId.HasValue && closingIds.Contains(n.ReferenceId.Value) ||
            n.Target != NotificationTarget.ProfileReview && n.Target != NotificationTarget.PersonalProfileRequest &&
            n.Target != NotificationTarget.ExpiringContracts && n.Target != NotificationTarget.PersonalContract &&
            n.Target != NotificationTarget.PersonalSchedule && n.Target != NotificationTarget.WorkRequest &&
            n.Target != NotificationTarget.AttendanceExplanation && n.Target != NotificationTarget.WorkTask && n.Target != NotificationTarget.AttendanceClosing && n.Target != NotificationTarget.PayrollBatch && n.Target != NotificationTarget.PersonalPayslip && n.Target != NotificationTarget.News && n.Target != NotificationTarget.ScheduleReview);
        if (payrollPermission.Allowed && payrollPermission.Scope is { Kind: Models.AuthorizationV2.DataScopeV2.All or Models.AuthorizationV2.DataScopeV2.OwnBranch or Models.AuthorizationV2.DataScopeV2.CustomBranches })
            visible = visible.Union(workNotices.Where(n => n.Target == NotificationTarget.PayrollBatch && n.ReferenceId.HasValue && payrollIds.Contains(n.ReferenceId.Value)));
        if(personalPayroll.Allowed && actor.EmployeeActive && actor.EmployeeId.HasValue)
            visible=visible.Union(workNotices.Where(n=>n.Target==NotificationTarget.PersonalPayslip && db.PayrollPayslips.Any(p=>p.Id==n.ReferenceId && p.Result.EmployeeId==actor.EmployeeId)));
        return visible;
    }

    private sealed class Snapshot(AuthorizationStateV2 state) : IAuthorizationStoreV2
    {
        public Task<AuthorizationStateV2?> LoadAsync(string userId, CancellationToken ct = default) =>
            Task.FromResult<AuthorizationStateV2?>(userId == state.Account.UserId ? state : null);
    }
}
