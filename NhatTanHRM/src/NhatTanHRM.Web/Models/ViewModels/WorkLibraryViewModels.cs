using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Services;
namespace NhatTanHRM.Models.ViewModels;

public sealed class WorkLibrarySnapshot
{
    public WorkLibraryScope AccessScope { get; set; }
    public int? AccessWorkspaceId { get; set; }
    public string? OwnerUserId { get; set; }
    public bool CanShareContent { get; set; }=true;
    public WorkTaskBlueprint? Blueprint { get; set; }
    public List<WorkReportField> Fields { get; set; }=[];
    public long[] DocumentIds { get; set; }=[];
    public Dictionary<long,int> DocumentNodeKeys { get; set; }=[];
}
public sealed class WorkLibraryEditModel
{
    public int? Id { get; set; }
    public Guid RequestId { get; set; }=Guid.NewGuid();
    public string? RowVersion { get; set; }
    public WorkLibraryKind Kind { get; set; }=WorkLibraryKind.Task;
    [Required,StringLength(120)] public string Name { get; set; }="";
    [StringLength(4000)] public string? Description { get; set; }
    [StringLength(80)] public string? Category { get; set; }
    public WorkLibraryScope Scope { get; set; }=WorkLibraryScope.Personal;
    public int? WorkspaceId { get; set; }
    [StringLength(1048576)] public string NodesJson { get; set; }="[]";
    public List<WorkReportField> Fields { get; set; }=[];
    public bool ApplyReportToChildren { get; set; }
    public long? ReportVersionId { get; set; }
    public IFormFile[] TemplateFiles { get; set; }=[];
    public long[] DocumentIds { get; set; }=[];
    public long[] RemoveFileIds { get; set; }=[];
    public int? SourceTaskId { get; set; }
    public int? CloneFromId { get; set; }
    public int? CloneFromVersion { get; set; }
    public bool IncludeChildren { get; set; }=true;
}
public sealed class WorkLibraryUseModel
{
    public int Id { get; set; }
    public int Version { get; set; }
    public Guid RequestId { get; set; }=Guid.NewGuid();
    public string? RowVersion { get; set; }
    [StringLength(250)] public string? Title { get; set; }
    public int? DestinationWorkspaceId { get; set; }
    public int? WorkGroupId { get; set; }
    public DateTime StartsAtLocal { get; set; }=DateTime.Today.AddHours(9);
    public bool IncludeChildren { get; set; }=true;
    public int[] SelectedNodeKeys { get; set; }=[];
    public bool CopyChecklist { get; set; }=true;
    public bool CopyDescription { get; set; }=true;
    public bool CopyReport { get; set; }=true;
    public bool CopyDocuments { get; set; }=true;
    public bool CopyParticipants { get; set; }=true;
    public int? AssigneeEmployeeId { get; set; }
    public Dictionary<int,int> Assignees { get; set; }=[];
    public WorkTaskPrivacy Privacy { get; set; }=WorkTaskPrivacy.Private;
    [StringLength(1048576)] public string? NodesJson { get; set; }
    public bool Customize { get; set; }
    public bool AsRecurring { get; set; }
    public WorkRepeatFrequency Frequency { get; set; }=WorkRepeatFrequency.Daily;
    [Range(1,366)] public int Interval { get; set; }=1;
    [Range(1,10000)] public int? MaxOccurrences { get; set; }
    public int? TargetTaskId { get; set; }
    public int? TargetScheduleId { get; set; }
    public bool ConfirmUpdate { get; set; }
}
public sealed class WorkLibraryPage
{
    public int? TargetTaskId { get; set; }
    public WorkLibraryKind Kind { get; set; }
    public string? Keyword { get; set; }
    public WorkLibraryScope? Scope { get; set; }
    public string? Category { get; set; }
    public string State { get; set; }="active";
    public List<WorkLibraryRow> Rows { get; set; }=[];
    public List<string> Categories { get; set; }=[];
    public bool CanCreate { get; set; }
}
public sealed record WorkLibraryRow(WorkLibraryTemplate Template,long VersionId,bool CanUse,bool CanEdit,bool CanShare,bool CanArchive,bool CanRestore,bool CanDelete);
public sealed record WorkLibraryPreview(int Tasks,int Documents,IReadOnlyList<WorkLibraryPreviewTask> Items,IReadOnlyList<string> Changes);
public sealed record WorkLibraryPreviewTask(int Key,string Title,DateTime Start,DateTime? Due,int Assignee);
public sealed record WorkLibraryChoice(long VersionId,string Name,int Version);
public sealed class WorkLibraryShareModel
{
    public int Id { get; set; }
    public string RowVersion { get; set; }="";
    public WorkLibraryScope Scope { get; set; }
    public int? WorkspaceId { get; set; }
}
