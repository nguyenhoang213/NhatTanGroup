using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkWorkspaceQueries
{
    public static IQueryable<WorkWorkspaceGroupItem> Groups(ApplicationDbContext db, int workspaceId, int employee, bool canRead, bool includeArchived = true)
    {
        var visible=WorkWorkspaceAccess.Readable(db,employee).Where(t=>canRead && t.WorkspaceId==workspaceId);
        var visibleIds=visible.Select(t=>t.Id);
        return db.WorkGroups.AsNoTracking().Where(g=>g.WorkspaceId==workspaceId && (includeArchived || !g.IsArchived)).OrderBy(g=>g.SortOrder).ThenBy(g=>g.Id)
            .Select(g=>new WorkWorkspaceGroupItem(g.Id,g.Name,g.Color,g.SortOrder,g.IsCollapsed,g.IsArchived,
                visible.Count(t=>t.WorkGroupId==g.Id),visible.Count(t=>t.WorkGroupId==g.Id && t.Status==WorkTaskStatus.Completed),
                visible.Where(t=>t.WorkGroupId==g.Id && !db.WorkTasks.Any(c=>c.ParentTaskId==t.Id && visibleIds.Contains(c.Id))).Average(t=>(decimal?)t.Progress)??0));
    }
}
