using NhatTanHRM.Models;
namespace NhatTanHRM.Services;

public sealed class WorkTaskTimeFact
{
    public WorkTask Task { get; set; } = null!;
    public bool Overdue { get; set; }
    public bool DueSoon { get; set; }
    public bool OnTime { get; set; }
    public bool Late { get; set; }
}
// One SQL-translatable definition for both pages. Report-specific unknown-deadline,
// leaf workload and review denominators are deliberately kept in the report query.
public static class WorkTaskTimeStatistics
{
    public static IQueryable<WorkTaskTimeFact> Project(IQueryable<WorkTask> tasks,DateTime utc)
    {
        var now=utc.AddHours(7);var soon=now.AddDays(7);
        return tasks.Select(t=>new WorkTaskTimeFact{Task=t,
            Overdue=t.DueAt<now && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled,
            DueSoon=t.DueAt>=now && t.DueAt<=soon && t.Status!=WorkTaskStatus.Completed && t.Status!=WorkTaskStatus.Cancelled,
            OnTime=t.Status==WorkTaskStatus.Completed && t.CompletedAt!=null && t.CompletedDueAt!=null && t.CompletedAt.Value.AddHours(7)<=t.CompletedDueAt,
            Late=t.Status==WorkTaskStatus.Completed && t.CompletedAt!=null && t.CompletedDueAt!=null && t.CompletedAt.Value.AddHours(7)>t.CompletedDueAt});
    }
}
