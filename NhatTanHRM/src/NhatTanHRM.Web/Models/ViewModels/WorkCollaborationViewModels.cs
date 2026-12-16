using NhatTanHRM.Models;
namespace NhatTanHRM.Models.ViewModels;
public sealed class WorkPreferenceRow
{
    public WorkNoticeKind Kind { get; set; }
    public WorkNoticeMode Mode { get; set; } = WorkNoticeMode.InboxAndPush;
    public int LeadMinutes { get; set; } = 60;
    public string RowVersion { get; set; } = "";
}
public sealed class WorkPreferenceForm{public WorkPreferenceRow[] Rows { get; set; } = [];}
public sealed class WorkCollaborationPage
{
    public string Section { get; set; } = "all";
    public int? WorkspaceId { get; set; }
    public string WorkspaceVersion { get; set; } = "";
    public bool CanManageDocuments { get; set; }
    public bool CanDownload { get; set; }
    public bool CanSavePreferences { get; set; }
    public List<WorkPreferenceRow> Preferences { get; set; } = [];
    public List<WorkTask> Tasks { get; set; } = [];
    public List<WorkWorkspaceDocument> Documents { get; set; } = [];
    public List<WorkPersonalGroup> PersonalGroups { get; set; } = [];
    public List<WorkGroup> SharedGroups { get; set; } = [];
    public List<WorkWorkspace> Workspaces { get; set; } = [];
}
