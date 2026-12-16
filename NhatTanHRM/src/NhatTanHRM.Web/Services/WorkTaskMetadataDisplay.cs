using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkTaskMetadataDisplay
{
    public static string Status(WorkTaskStatus status,WorkAcceptanceState acceptance,int? custom,IEnumerable<WorkWorkspaceStatus>? definitions)=>
        acceptance is WorkAcceptanceState.Pending or WorkAcceptanceState.Declined?WorkTaskStatusText.Get(status,acceptance):
            definitions?.FirstOrDefault(s=>s.Id==custom && s.Status==status)?.Name??WorkTaskStatusText.Get(status,acceptance);
    public static string Priority(WorkTaskPriority priority,int? workspace,IEnumerable<WorkWorkspacePriority>? definitions)=>
        definitions?.FirstOrDefault(p=>p.WorkspaceId==workspace && p.Priority==priority)?.Name??WorkTaskStatusText.Get(priority);
}
