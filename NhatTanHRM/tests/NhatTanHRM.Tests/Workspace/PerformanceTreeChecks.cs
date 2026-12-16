using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.Workspace;

internal static class PerformanceTreeChecks
{
    public static void Run(ApplicationDbContext db, Action<string, bool> check)
    {
        var rows = Enumerable.Range(1, 8).Select(id => new WorkTask { Id = id, ParentTaskId = id == 1 ? null : id - 1 }).ToArray();
        var source = rows.AsQueryable();
        check("Set-based descendant traversal preserves all eight levels", WorkTaskTreeQuery.Descendants(source, 1).Order().SequenceEqual(Enumerable.Range(2, 7)));
        check("Set-based ancestor traversal preserves all eight levels", WorkTaskTreeQuery.Ancestors(source, source.Where(t => t.Id == 8)).Order().SequenceEqual(Enumerable.Range(1, 7)));
        var restricted = source.Where(t => t.Id != 4);
        check("Traversal cannot cross an unauthorized intermediate node", WorkTaskTreeQuery.Descendants(restricted, 1).Order().SequenceEqual(new[] {2, 3}));
        rows[0].ParentTaskId = 8;
        check("Corrupt cycle terminates with unique IDs", WorkTaskTreeQuery.Ancestors(source, source.Where(t => t.Id == 1)).Distinct().Count() == 8);
        var readable = WorkWorkspaceAccess.Readable(db, 3);
        var descendantIds = WorkTaskTreeQuery.Descendants(readable, 1);
        var sql = readable.Where(t => descendantIds.Contains(t.Id)).Select(t => t.Id).ToQueryString();
        check("Tree remains one SQL query with source relationship guards", sql.Contains("WorkWorkspaceMembers") && sql.Contains("UNION"));
        var ancestorIds = WorkTaskTreeQuery.Ancestors(readable, readable.Where(t => t.Id == 8));
        check("Ancestor query keeps relationship guards", readable.Where(t => ancestorIds.Contains(t.Id)).ToQueryString().Contains("WorkTaskParticipants"));
        var overlapSql = WorkScheduleRangeQuery.InRange(db, db.WorkSchedules, new(2026, 12, 1), new(2026, 12, 31)).ToQueryString();
        check("Calendar JSON intersection executes in SQL", overlapSql.Contains("OPENJSON") && overlapSql.Contains("DATEDIFF"));
    }
}
