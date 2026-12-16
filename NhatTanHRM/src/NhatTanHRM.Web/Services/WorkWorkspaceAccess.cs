using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkWorkspaceAccess
{
    public static bool IsMember(WorkWorkspace w, int employee) => w.OwnerEmployeeId == employee || w.Members.Any(m => m.EmployeeId == employee && m.IsActive);
    public static WorkWorkspaceRole? Role(WorkWorkspace w, int employee) => w.OwnerEmployeeId == employee ? WorkWorkspaceRole.Owner :
        w.Members.SingleOrDefault(m => m.EmployeeId == employee && m.IsActive)?.Role;
    public static bool CanManage(WorkWorkspace w, int employee) => Role(w, employee) is WorkWorkspaceRole.Owner or WorkWorkspaceRole.Manager;
    public static bool CanRemove(WorkWorkspace w, int actor, int target) => target != w.OwnerEmployeeId &&
        (Role(w, actor) == WorkWorkspaceRole.Owner || Role(w, actor) == WorkWorkspaceRole.Manager && Role(w, target) == WorkWorkspaceRole.Member);
    public static void TransferOwner(WorkWorkspace w, int actor, int target)
    {
        if (w.IsArchived || Role(w, actor) != WorkWorkspaceRole.Owner || target == w.OwnerEmployeeId || !IsMember(w, target))
            throw new RequestRuleException("Chỉ chủ sở hữu được chuyển quyền cho thành viên hợp lệ trong không gian đang hoạt động.");
        var oldOwner = w.OwnerEmployeeId;
        var newOwner = w.Members.Single(m => m.EmployeeId == target && m.IsActive);
        newOwner.IsActive = false; newOwner.RemovedAtUtc = DateTime.UtcNow;
        var old = w.Members.SingleOrDefault(m => m.EmployeeId == oldOwner);
        if (old == null) w.Members.Add(new() { EmployeeId = oldOwner, Role = WorkWorkspaceRole.Manager });
        else { old.IsActive = true; old.Role = WorkWorkspaceRole.Manager; old.RemovedAtUtc = null; }
        w.OwnerEmployeeId = target;
    }
    public static bool HasResponsibility(WorkTask t, int employee) =>
        t.Status is not (WorkTaskStatus.Completed or WorkTaskStatus.Cancelled) &&
        (t.AssignedToEmployeeId == employee || t.ReviewerEmployeeId == employee || t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Reviewer));
    public static bool CanSee(bool member, bool related, WorkTaskVisibility visibility) => member && (related || visibility == WorkTaskVisibility.Shared);
    public static IQueryable<WorkWorkspace> Memberships(ApplicationDbContext db, int employee) => db.WorkWorkspaces.Where(w =>
        w.OwnerEmployeeId == employee || w.Members.Any(m => m.EmployeeId == employee && m.IsActive));

    // Source ACL is applied before paging, counts and projections; a personal group never grants access.
    public static Expression<Func<WorkTask, bool>> ReadPredicate(int employee,bool includeArchived=false) => t =>
        (!t.IsArchived || includeArchived) && (t.WorkspaceId == null ? t.Visibility == WorkTaskVisibility.Private &&
            (t.CreatedByEmployeeId == employee || t.AssignedToEmployeeId == employee || t.ReviewerEmployeeId == employee || t.Participants.Any(p => p.EmployeeId == employee)) :
            t.Workspace != null && (t.Workspace.OwnerEmployeeId == employee || t.Workspace.Members.Any(m => m.EmployeeId == employee && m.IsActive)) &&
            ((t.Privacy ?? (t.Visibility == WorkTaskVisibility.Shared ? WorkTaskPrivacy.Public : WorkTaskPrivacy.Private)) == WorkTaskPrivacy.Public && (t.Workspace.Settings.MembersCanViewAllTasks || t.Workspace.OwnerEmployeeId == employee || t.Workspace.Members.Any(m => m.EmployeeId == employee && m.IsActive && m.Role == WorkWorkspaceRole.Manager)) ||
             (t.Privacy == WorkTaskPrivacy.Restricted && (t.Workspace.OwnerEmployeeId == employee || t.Workspace.Members.Any(m => m.EmployeeId == employee && m.IsActive && m.Role == WorkWorkspaceRole.Manager))) ||
             t.CreatedByEmployeeId == employee || t.AssignedToEmployeeId == employee ||
                t.ReviewerEmployeeId == employee || t.Participants.Any(p => p.EmployeeId == employee)));
    public static IQueryable<WorkTask> Readable(ApplicationDbContext db, int employee) => db.WorkTasks.Where(ReadPredicate(employee));

    public static Expression<Func<WorkTask, bool>> RelationPredicate(int employee, string tab) => tab switch {
        "assigned" => t => t.AssignedToEmployeeId == employee,
        "created" => t => t.CreatedByEmployeeId == employee,
        "collaborating" => t => t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Collaborator),
        "following" => t => t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Follower),
        "reviewing" => t => t.Status == WorkTaskStatus.PendingReview && (t.ReviewerEmployeeId == employee || t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Reviewer)),
        _ => t => t.CreatedByEmployeeId == employee || t.AssignedToEmployeeId == employee || t.ReviewerEmployeeId == employee || t.Participants.Any(p => p.EmployeeId == employee)
    };

    public static IQueryable<WorkTask> Personal(ApplicationDbContext db, int employee, string tab = "all")
    {
        return Readable(db, employee).Where(RelationPredicate(employee, tab));
    }
    public static IQueryable<WorkTask> Writable(ApplicationDbContext db, int employee) => Readable(db, employee)
        .Where(t => t.WorkspaceId == null || !t.Workspace!.IsArchived);
    public static IQueryable<WorkTask> Reportable(ApplicationDbContext db, int employee) => Readable(db, employee).Where(t => t.WorkspaceId == null ||
        t.Workspace!.OwnerEmployeeId == employee || t.Workspace.Members.Any(m => m.EmployeeId == employee && m.IsActive && m.Role == WorkWorkspaceRole.Manager) || t.Workspace.Settings.MembersCanViewReports);

    public static Task<bool> HasResponsibilityAsync(ApplicationDbContext db, int workspaceId, int employee, CancellationToken ct) =>
        db.WorkTasks.AnyAsync(t => t.WorkspaceId == workspaceId && t.Status != WorkTaskStatus.Completed && t.Status != WorkTaskStatus.Cancelled &&
            (t.AssignedToEmployeeId == employee || t.ReviewerEmployeeId == employee || t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Reviewer)), ct);
}
