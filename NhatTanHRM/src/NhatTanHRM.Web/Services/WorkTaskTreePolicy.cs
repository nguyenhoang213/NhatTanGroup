using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskTreePolicy
{
    public static List<WorkTask> BreadthFirst(WorkTask root, IReadOnlyCollection<WorkTask> nodes, int limit)
    {
        if (nodes.Count > limit || nodes.Select(t => t.Id).Distinct().Count() != nodes.Count)
            throw new RequestRuleException("Cây công việc vượt giới hạn hoặc có vòng lặp.");
        var children = nodes.Where(t => t.Id != root.Id).ToLookup(t => t.ParentTaskId);
        var queue = new Queue<(WorkTask Task, int Depth)>();
        var seen = new HashSet<int>(); var result = new List<WorkTask>();
        queue.Enqueue((root, 1));
        while (queue.TryDequeue(out var current))
        {
            if (current.Depth > 8 || !seen.Add(current.Task.Id))
                throw new RequestRuleException("Cây công việc có vòng lặp hoặc vượt 8 tầng.");
            result.Add(current.Task);
            foreach (var child in children[current.Task.Id].OrderBy(t => t.Id)) queue.Enqueue((child, current.Depth + 1));
        }
        if (result.Count != nodes.Count) throw new RequestRuleException("Thiếu công việc cha trong cây.");
        return result;
    }

    public static void Validate(WorkTask root,IReadOnlyCollection<WorkTask> nodes)
    {
        if(root.ParentTaskId.HasValue || nodes.Count is <1 or >1000 || nodes.Select(t=>t.Id).Distinct().Count()!=nodes.Count ||
           nodes.Any(t=>t.WorkspaceId!=root.WorkspaceId || t.IsArchived))throw new RequestRuleException("Cây công việc phải cùng nguồn, còn hoạt động và không vượt 1.000 công việc.");
        var map=nodes.ToDictionary(t=>t.Id);
        if(!map.ContainsKey(root.Id))throw new RequestRuleException("Thiếu công việc gốc.");
        foreach(var node in nodes){
            var current=node;var seen=new HashSet<int>();var depth=0;
            while(true){
                if(!seen.Add(current.Id) || ++depth>8)throw new RequestRuleException("Cây công việc có vòng lặp hoặc vượt 8 tầng.");
                if(current.Id==root.Id)break;
                if(current.ParentTaskId is not int parent || !map.TryGetValue(parent,out current!))throw new RequestRuleException("Thiếu công việc cha trong cây.");
            }
        }
    }
}
