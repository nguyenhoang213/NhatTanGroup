using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkTaskListQuery
{
    public static async Task<Dictionary<string, int>> TabCountsAsync(IQueryable<WorkTask> source, int employee, CancellationToken ct)
    {
        var counts = await source.Select(t => new {
            Assigned = t.AssignedToEmployeeId == employee,
            Created = t.CreatedByEmployeeId == employee,
            Collaborating = t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Collaborator),
            Following = t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Follower),
            Reviewing = t.Status == WorkTaskStatus.PendingReview && (t.ReviewerEmployeeId == employee || t.Participants.Any(p => p.EmployeeId == employee && p.Role == WorkTaskParticipantRole.Reviewer))
        }).GroupBy(_ => 1).Select(g => new {
            Total = g.Count(), Assigned = g.Count(t => t.Assigned), Created = g.Count(t => t.Created),
            Collaborating = g.Count(t => t.Collaborating), Following = g.Count(t => t.Following), Reviewing = g.Count(t => t.Reviewing)
        }).SingleOrDefaultAsync(ct);
        return new() { ["all"] = counts?.Total ?? 0, ["assigned"] = counts?.Assigned ?? 0, ["created"] = counts?.Created ?? 0,
            ["collaborating"] = counts?.Collaborating ?? 0, ["following"] = counts?.Following ?? 0, ["reviewing"] = counts?.Reviewing ?? 0 };
    }

    public static async Task<WorkTaskCounters> CountersAsync(IQueryable<WorkTask> source, DateTime now, CancellationToken ct, WorkTaskStatus? status = null) =>
        await source.GroupBy(_ => 1).Select(g => new WorkTaskCounters {
            Total = g.Count(), Todo = g.Count(t => t.Status == WorkTaskStatus.Todo),
            FilteredTotal = g.Count(t => status == null || t.Status == status),
            InProgress = g.Count(t => t.Status == WorkTaskStatus.InProgress), PendingReview = g.Count(t => t.Status == WorkTaskStatus.PendingReview),
            Completed = g.Count(t => t.Status == WorkTaskStatus.Completed),
            Blocked = g.Count(t => t.Status == WorkTaskStatus.Blocked), OnHold = g.Count(t => t.Status == WorkTaskStatus.OnHold),
            Cancelled = g.Count(t => t.Status == WorkTaskStatus.Cancelled),
            Overdue = g.Count(t => t.DueAt < now && t.Status != WorkTaskStatus.Completed && t.Status != WorkTaskStatus.Cancelled)
        }).SingleOrDefaultAsync(ct) ?? new();
}
