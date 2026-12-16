using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskTreeQuery
{
    // Task creation/restoration enforces eight levels. Expand this bounded tree as one SQL
    // statement; every level uses the caller's filtered source, including relationship ACL.
    public static IQueryable<int> Ancestors(IQueryable<WorkTask> source, IQueryable<WorkTask> roots)
    {
        var level = roots;
        var result = source.Where(_ => false).Select(t => t.Id);
        for (var depth = 0; depth < 8; depth++)
        {
            var next = from child in level join parent in source on child.ParentTaskId equals (int?)parent.Id select parent;
            result = result.Union(next.Select(t => t.Id));
            level = next;
        }
        return result;
    }

    public static IQueryable<int> Descendants(IQueryable<WorkTask> source, int rootId, int depthLimit = 7)
    {
        if (depthLimit is < 1 or > 8) throw new ArgumentOutOfRangeException(nameof(depthLimit));
        var level = source.Where(t => t.Id == rootId);
        var result = source.Where(_ => false).Select(t => t.Id);
        for (var depth = 0; depth < depthLimit; depth++)
        {
            var next = from parent in level join child in source on (int?)parent.Id equals child.ParentTaskId select child;
            result = result.Union(next.Select(t => t.Id));
            level = next;
        }
        return result;
    }
}
