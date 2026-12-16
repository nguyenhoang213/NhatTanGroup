using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskRollup
{
    // Calculates stored progress bottom-up. Does not transition status or bypass review.
    public static async Task Apply(ApplicationDbContext db,int[] touched,int? actor,CancellationToken ct,string? actorUserId=null)
    {
        if (touched.Length == 0) return;
        var roots = db.WorkTasks.Where(t => touched.Contains(t.Id));
        var ids = WorkTaskTreeQuery.Ancestors(db.WorkTasks, roots).Union(roots.Select(t => t.Id));
        var tasks=await db.WorkTasks.Include(t=>t.Participants).AsSplitQuery().Where(t=>ids.Contains(t.Id)).ToListAsync(ct);
        var byId = tasks.ToDictionary(t => t.Id);
        var taskIds = byId.Keys.ToArray();
        var children = await db.WorkTasks.Include(t => t.Participants).AsSplitQuery()
            .Where(t => t.ParentTaskId.HasValue && taskIds.Contains(t.ParentTaskId.Value) && !t.IsArchived).ToListAsync(ct);
        var childrenByParent = children.ToLookup(t => t.ParentTaskId);
        var checklistTasks=tasks.Where(t=>t.ProgressMethod==WorkTaskProgressMethod.Checklist).Select(t=>t.Id).ToArray();
        var checklistCounts=checklistTasks.Length==0 ? new Dictionary<int,(int Total,int Completed)>() :
            (await db.WorkTaskChecklists.Where(c=>checklistTasks.Contains(c.WorkTaskId) && !c.IsArchived)
                .GroupBy(c=>c.WorkTaskId).Select(g=>new{Id=g.Key,Total=g.Count(),Completed=g.Count(c=>c.IsCompleted)}).ToListAsync(ct))
                .ToDictionary(c=>c.Id,c=>(c.Total,c.Completed));
        var workspaceIds = tasks.Where(t => t.WorkspaceId.HasValue).Select(t => t.WorkspaceId!.Value).Distinct().ToArray();
        var archivedSpaces = (await db.WorkWorkspaces.Where(w => workspaceIds.Contains(w.Id) && w.IsArchived).Select(w => w.Id).ToArrayAsync(ct)).ToHashSet();
        int Depth(WorkTask task){var seen=new HashSet<int>{task.Id};int depth=0;while(task.ParentTaskId is int id && byId.TryGetValue(id, out var parent)){if(!seen.Add(id) || ++depth>8)throw new RequestRuleException("Quan hệ công việc không hợp lệ.");task=parent;}return depth;}
        foreach(var task in tasks.OrderByDescending(Depth)){
            if(task.IsArchived || task.ProgressMethod==WorkTaskProgressMethod.Manual || task.Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled or WorkTaskStatus.PendingReview)continue;
            if(task.WorkspaceId.HasValue && archivedSpaces.Contains(task.WorkspaceId.Value))continue;
            var taskChildren = childrenByParent[task.Id].ToArray();
            if(task.ProgressMethod!=WorkTaskProgressMethod.Checklist && taskChildren.Any(child=>!WorkTaskEditingPolicy.SafeAggregate(task,child)))continue; // Never expose a legacy private child's progress.
            var checklist=checklistCounts.GetValueOrDefault(task.Id);
            var value=WorkTaskEditingPolicy.DerivedProgress(task,taskChildren,checklist.Completed,checklist.Total);
            if(value==task.Progress)continue;
            var old=task.Progress;task.Progress=value;task.UpdatedAtUtc=DateTime.UtcNow;
            db.WorkTaskHistories.Add(new(){WorkTaskId=task.Id,ActorEmployeeId=actor,ActorUserId=actorUserId,Action="ProgressAggregated",
                BeforeJson=System.Text.Json.JsonSerializer.Serialize(new{Progress=old}),AfterJson=System.Text.Json.JsonSerializer.Serialize(new{task.Progress})});
        }
    }
}
