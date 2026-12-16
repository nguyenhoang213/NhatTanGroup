using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed record PersonalScheduleTask(int Id, string Code, string Title, WorkTaskStatus Status,
    WorkAcceptanceState Acceptance, WorkTaskPriority Priority, decimal Progress, DateTime? StartAt,
    DateTime? DueAt, string? Workspace, DateTime? CompletedAt = null);
public sealed record PersonalScheduleTaskDay(DateOnly Day, IReadOnlyList<PersonalScheduleTask> Items, bool HasMore);
public sealed class PersonalScheduleTaskPreview
{
    public DateOnly Day { get; init; }
    public int Id { get; init; }
    public string Title { get; init; } = "";
    public bool Completed { get; init; }
    public DateTime? DueAt { get; init; }
    public WorkTaskPriority Priority { get; init; }
    public string Code { get; init; } = "";
    public WorkTaskStatus Status { get; init; }
    public WorkAcceptanceState Acceptance { get; init; }
    public decimal Progress { get; init; }
    public DateTime? StartAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public string? WorkspaceName { get; init; }
    public int? CustomStatusId { get; init; }
    public Models.ViewModels.WorkTaskListItem CalendarItem(DateOnly today) => new(Id, Code, Title, Status, Priority, Progress, DueAt, "Bạn", "", null, null, 0,
        !Completed && DueAt.HasValue && DateOnly.FromDateTime(DueAt.Value) < today, WorkspaceName: WorkspaceName,
        AcceptanceState: Acceptance, StartAt: StartAt, CustomStatusId: CustomStatusId, CompletedAt: CompletedAt);
}

public static class PersonalScheduleTasks
{
    public const int PageSize = 50;
    public const int CalendarPageSize = 3;

    public static IQueryable<PersonalScheduleTaskPreview> CalendarQuery(IQueryable<WorkTask> source, DateOnly start, DateOnly end, DateOnly today)
    {
        if (end < start || end.DayNumber - start.DayNumber > 30) throw new ArgumentOutOfRangeException(nameof(end));
        IQueryable<PersonalScheduleTaskPreview>? result = null;
        for (var offset = 0; offset <= end.DayNumber - start.DayNumber; offset++)
        {
            var day = start.AddDays(offset);
            var items = ForDay(source, day, today).OrderBy(task => task.Status == WorkTaskStatus.Completed)
                .ThenBy(task => task.DueAt == null).ThenBy(task => task.DueAt).ThenByDescending(task => task.Priority).ThenBy(task => task.Id)
                .Take(CalendarPageSize + 1).Select(task => new PersonalScheduleTaskPreview { Day = day, Id = task.Id, Title = task.Title,
                    Completed = task.Status == WorkTaskStatus.Completed, DueAt = task.DueAt, Priority = task.Priority,
                    Code=task.Code,Status=task.Status,Acceptance=task.AcceptanceState,Progress=task.Progress,StartAt=task.StartAt,CompletedAt=task.CompletedAt,
                    WorkspaceName=task.Workspace==null?null:task.Workspace.Name, CustomStatusId=task.CustomStatusId });
            result = result is null ? items : result.Concat(items);
        }
        return result!.OrderBy(row => row.Day).ThenBy(row => row.Completed).ThenBy(row => row.DueAt == null)
            .ThenBy(row => row.DueAt).ThenByDescending(row => row.Priority).ThenBy(row => row.Id);
    }

    public static async Task<IReadOnlyDictionary<DateOnly, IReadOnlyList<PersonalScheduleTaskPreview>>> LoadCalendar(ApplicationDbContext db,
        PermissionService permissions, string user, int employee, DateOnly start, DateOnly end, DateOnly today, CancellationToken ct)
    {
        async Task<bool> Allows(string code)
        {
            var scope = await permissions.GetScopeAsync(user, code, ct);
            return scope?.Allows(employee, scope.OwnBranchId, scope.OwnDepartmentId, employee) == true;
        }
        if (!await Allows("PersonalWorkTasks.View")) return new Dictionary<DateOnly, IReadOnlyList<PersonalScheduleTaskPreview>>();
        var shared = await Allows("PersonalWorkTasks.SharedView");
        var rows = await CalendarQuery(Source(db, employee, shared), start, end, today).ToListAsync(ct);
        return rows.GroupBy(row => row.Day).ToDictionary(group => group.Key,
            group => (IReadOnlyList<PersonalScheduleTaskPreview>)group.DistinctBy(row => row.Id).ToArray());
    }

    // Keep task ownership/source privacy before date filters and paging. Schedule access alone grants no task access.
    public static IQueryable<WorkTask> Source(ApplicationDbContext db, int employee, bool shared) =>
        WorkWorkspaceAccess.Readable(db, employee).AsNoTracking().Where(t =>
            t.AssignedToEmployeeId == employee && (t.WorkspaceId == null || shared) &&
            t.Status != WorkTaskStatus.Cancelled);

    public static IQueryable<WorkTask> ForDay(IQueryable<WorkTask> source, DateOnly day, DateOnly? today = null)
    {
        var current = today ?? DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
        var dated = WorkTaskMetadataQuery.DisplayCalendar(source, day.ToDateTime(TimeOnly.MinValue),
            day.AddDays(1).ToDateTime(TimeOnly.MinValue), "span", current);
        return day == current ? dated : dated.Where(t => t.StartAt != null || t.DueAt != null || t.Status == WorkTaskStatus.Completed && t.CompletedAt != null);
    }

    public static async Task<PersonalScheduleTaskDay?> Load(ApplicationDbContext db, PermissionService permissions,
        string user, int employee, DateOnly day, CancellationToken ct)
    {
        async Task<bool> Allows(string code)
        {
            var scope = await permissions.GetScopeAsync(user, code, ct);
            return scope?.Allows(employee, scope.OwnBranchId, scope.OwnDepartmentId, employee) == true;
        }
        if (!await Allows("PersonalWorkTasks.View")) return null;
        await new WorkTaskAutoStartService(db).StartDue(employee, ct);
        var shared = await Allows("PersonalWorkTasks.SharedView");
        var rows = await ForDay(Source(db, employee, shared), day)
            .OrderBy(t => t.Status == WorkTaskStatus.Completed).ThenBy(t => t.DueAt == null)
            .ThenBy(t => t.DueAt).ThenByDescending(t => t.Priority).ThenBy(t => t.Id)
            .Select(t => new PersonalScheduleTask(t.Id, t.Code, t.Title, t.Status, t.AcceptanceState,
                t.Priority, t.Progress, t.StartAt, t.DueAt, t.Workspace == null ? null : t.Workspace.Name,t.CompletedAt))
            .Take(PageSize + 1).ToListAsync(ct);
        return new(day, rows.Take(PageSize).ToArray(), rows.Count > PageSize);
    }
}
