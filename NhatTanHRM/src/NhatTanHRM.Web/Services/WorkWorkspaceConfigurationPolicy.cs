using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class WorkWorkspaceConfigurationPolicy
{
    private static readonly System.Reflection.PropertyInfo[] Capabilities = typeof(WorkWorkspaceConfiguration).GetProperties()
        .Where(p => p.PropertyType == typeof(bool)).ToArray();
    public static bool ValidView(string? view) => view is "list" or "kanban" or "calendar";
    public static WorkTaskPrivacy ForNewTask(WorkWorkspaceSettings settings, WorkTaskPrivacy? selected, bool explicitLegacyPrivate)
    {
        var privacy=selected ?? (explicitLegacyPrivate ? WorkTaskPrivacy.Private : settings.DefaultPrivacy);
        if(!Enum.IsDefined(privacy))throw new RequestRuleException("Mức riêng tư không hợp lệ.");
        return privacy;
    }
    public static WorkWorkspaceConfiguration From(WorkWorkspaceSettings settings)
    {
        var form = new WorkWorkspaceConfiguration { DefaultPrivacy = settings.DefaultPrivacy };
        foreach (var property in Capabilities) property.SetValue(form, typeof(WorkWorkspaceSettings).GetProperty(property.Name)!.GetValue(settings));
        return form;
    }
    public static object Snapshot(WorkWorkspaceSettings settings) => From(settings);
    public static void Apply(WorkWorkspaceConfiguration form, WorkWorkspaceSettings settings)
    {
        if (!Enum.IsDefined(form.DefaultPrivacy)) throw new RequestRuleException("Mức riêng tư không hợp lệ.");
        foreach (var property in Capabilities) typeof(WorkWorkspaceSettings).GetProperty(property.Name)!.SetValue(settings, property.GetValue(form));
        settings.DefaultPrivacy = form.DefaultPrivacy;
    }
    // Capabilities narrow existing system/task rights; they never grant a V2 permission.
    public static bool Allows(WorkWorkspace workspace, int employee, string operation)
    {
        if (!WorkWorkspaceAccess.IsMember(workspace, employee)) return false;
        if (operation is "View" or "GroupMove") return true;
        if (workspace.IsArchived && operation is not ("Download" or "Report")) return false;
        if (WorkWorkspaceAccess.CanManage(workspace, employee)) return true;
        var s = workspace.Settings;
        return operation switch {
            "Workflow" => true,
            "Create" => s.MembersCanCreateTasks,
            "Edit" => s.MembersCanEditTasks,
            "ReportForm" => s.MembersCanManageReportForms,
            "Assign" => s.MembersCanAssignTasks,
            "SelfAssign" => s.MembersCanSelfAssign,
            "Comment" => s.MembersCanComment,
            "Attach" => s.MembersCanAttach,
            "Download" => s.MembersCanDownload,
            "CreateGroup" => s.MembersCanCreateGroups,
            "EditGroup" or "MoveTask" => s.MembersCanManageGroups,
            "Delete" => s.MembersCanArchiveTasks,
            "Report" => s.MembersCanViewReports,
            "Export" => s.MembersCanViewReports && s.MembersCanExport,
            "Progress" or "Status" or "SubmitResult" or "Checklist" or "Review" => true,
            _ => false
        };
    }
    public static WorkTaskPrivacy EffectivePrivacy(WorkTask task) => task.Privacy ??
        (task.Visibility == WorkTaskVisibility.Shared ? WorkTaskPrivacy.Public : WorkTaskPrivacy.Private);
}
