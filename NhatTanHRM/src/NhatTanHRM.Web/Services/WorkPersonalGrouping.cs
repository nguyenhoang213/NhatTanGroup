using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Data;

namespace NhatTanHRM.Services;

public sealed record WorkPersonalGroupingFact(int Id, int? ParentId, int? PersonalGroupId, int? WorkspaceId,
    WorkTaskStatus Status, WorkTaskPriority Priority, decimal Progress, bool IsLeaf, DateTime? DueAt = null);

public static class WorkPersonalGrouping
{
    public static bool Valid(string? mode) => mode is "source" or "personal" or "status" or "priority" or "deadline" or "none";
    private static readonly string[] DeadlineNames = ["Quá hạn", "Hôm nay", "Ngày mai", "7 ngày tới", "Sau đó", "Không có hạn", "Đã kết thúc"];
    private static string DeadlineKey(WorkPersonalGroupingFact task, DateTime now) => "deadline:" +
        (task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled ? 6 : !task.DueAt.HasValue ? 5 :
            task.DueAt.Value < now ? 0 : task.DueAt.Value.Date == now.Date ? 1 : task.DueAt.Value.Date == now.Date.AddDays(1) ? 2 :
            task.DueAt.Value.Date <= now.Date.AddDays(7) ? 3 : 4);

    public static IQueryable<WorkPersonalGroupingFact> Query(ApplicationDbContext db, IQueryable<WorkTask> tasks,
        IQueryable<WorkTask> readable, int employeeId, bool canViewGroups) => tasks.Select(t => new WorkPersonalGroupingFact(t.Id, t.ParentTaskId,
            canViewGroups ? db.WorkPersonalGroupTasks.Where(l => l.WorkTaskId == t.Id && l.Group.EmployeeId == employeeId && !l.Group.IsArchived)
                .OrderBy(l => l.WorkPersonalGroupId).Select(l => (int?)l.WorkPersonalGroupId).FirstOrDefault() : null,
            t.WorkspaceId, t.Status, t.Priority, t.Progress, !readable.Any(c => c.ParentTaskId == t.Id), t.DueAt));

    public static string Key(WorkPersonalGroupingFact task, string mode, DateTime? localNow = null) => mode switch {
        "deadline" => DeadlineKey(task, localNow ?? DateTime.UtcNow.AddHours(7)),
        "none" => "all",
        "status" => "status:" + task.Status,
        "priority" => "priority:" + task.Priority,
        _ when task.PersonalGroupId.HasValue => "personal:" + task.PersonalGroupId,
        "personal" => "personal:unassigned",
        _ when task.WorkspaceId.HasValue => "source:" + task.WorkspaceId,
        _ => "personal:unassigned"
    };

    public static IReadOnlyList<WorkPersonalDisplayGroup> Build(string mode, IReadOnlyList<WorkPersonalGroupingFact> facts,
        IReadOnlyList<WorkTaskListItem> pageItems, IReadOnlyList<WorkPersonalGroupItem> personalGroups,
        IReadOnlyList<WorkWorkspaceTab> spaces, bool canOpenSource,
        IReadOnlyDictionary<int, IReadOnlyList<string>> ancestorPaths)
    {
        var personal = personalGroups.ToDictionary(g => g.Id);
        var sources = spaces.ToDictionary(w => w.Id);
        var now = DateTime.UtcNow.AddHours(7);
        var keys = facts.ToDictionary(t => t.Id, t => Key(t, mode, now));
        var page = pageItems.ToDictionary(t => t.Id);
        var buckets = facts.GroupBy(t => keys[t.Id]).ToDictionary(g => g.Key, g => g.ToList());
        if (mode is "source" or "personal")
            foreach (var group in personalGroups) buckets.TryAdd("personal:" + group.Id, []);
        var result = new List<WorkPersonalDisplayGroup>();
        foreach (var (key, members) in buckets) {
            var first = members.FirstOrDefault();
            var personalId = key.StartsWith("personal:") && int.TryParse(key[9..], out var gid) ? (int?)gid : null;
            var sourceId = key.StartsWith("source:") ? first?.WorkspaceId : null;
            var group = personalId.HasValue ? personal.GetValueOrDefault(personalId.Value) : null;
            var source = sourceId.HasValue ? sources.GetValueOrDefault(sourceId.Value) : null;
            var name = group?.Name ?? source?.Name ?? (mode switch {
                "deadline" => DeadlineNames[int.Parse(key[9..])],
                "status" when first != null => WorkTaskStatusText.Get(first.Status),
                "priority" when first != null => WorkTaskStatusText.Get(first.Priority),
                "personal" => "Công việc chưa có nhóm cá nhân",
                _ => "Công việc cá nhân"
            });
            var rows = pageItems.Where(t => keys.GetValueOrDefault(t.Id) == key).ToList();
            if (rows.Count == 0 && group == null) continue;
            // Keep each task once. A parent in another display group remains an ancestor breadcrumb.
            var ids = rows.Select(t => t.Id).ToHashSet();
            var children = rows.Where(t => t.ParentTaskId.HasValue && ids.Contains(t.ParentTaskId.Value))
                .GroupBy(t => t.ParentTaskId!.Value).ToDictionary(g => g.Key, g => (IReadOnlyList<WorkTaskListItem>)g.ToList());
            var roots = rows.Where(t => !t.ParentTaskId.HasValue || !ids.Contains(t.ParentTaskId.Value)).ToList();
            var paths = new Dictionary<int, IReadOnlyList<string>>();
            foreach (var root in roots) {
                var names = new List<string>();
                var visited = new HashSet<int> { root.Id };
                var cursor = root;
                while (cursor.ParentTaskId is int parent && visited.Add(parent) && page.TryGetValue(parent, out var ancestor)) {
                    names.Insert(0, ancestor.Title);
                    cursor = ancestor;
                }
                if (ancestorPaths.TryGetValue(cursor.Id, out var prefix)) names.InsertRange(0, prefix);
                if (names.Count > 0) paths[root.Id] = names;
            }
            result.Add(new(key, name, group != null ? "bi-person-workspace" : sourceId.HasValue ? "bi-people" : mode == "deadline" ? "bi-calendar-event" : mode == "status" ? "bi-check2-circle" : mode == "priority" ? "bi-flag" : "bi-person",
                group?.Color ?? source?.Color ?? (key=="deadline:0" ? "#dc2626" : "#64748b"), members.Count,
                members.Where(t => t.IsLeaf).Select(t => (decimal?)t.Progress).Average() ?? members.Select(t => (decimal?)t.Progress).Average() ?? 0m,
                personalId, canOpenSource && source != null ? sourceId : null, group?.IsCollapsed ?? false,
                roots, children, paths));
        }
        return result.OrderBy(g => g.PersonalGroupId.HasValue ? 0 : g.Key.StartsWith("source:") ? 1 : 2)
            .ThenBy(g => g.PersonalGroupId.HasValue ? personal[g.PersonalGroupId.Value].SortOrder : 0)
            .ThenBy(g => mode == "deadline" ? g.Key : g.Name).ToList();
    }
}
