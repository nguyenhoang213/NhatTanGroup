using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public class WorkTaskSpawnModel
{
    [MaxLength(1048576)] public string? DraftTreeJson { get; set; }
    public int? PersonalGroupId { get; set; }
    [MaxLength(250)] public string? Title { get; set; }
    public bool IncludeChildren { get; set; } = true;
    public int? SourceTaskId { get; set; }
    public long? TemplateVersionId { get; set; }
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public string SourceHash { get; set; } = "";
    public int? DestinationWorkspaceId { get; set; }
    public int? WorkGroupId { get; set; }
    public WorkTaskPrivacy Privacy { get; set; } = WorkTaskPrivacy.Private;
    public int? AssigneeEmployeeId { get; set; }
    public int? ReviewerEmployeeId { get; set; }
    [Range(0,525600)] public int? DeadlineOffsetMinutes { get; set; }
    public DateTime StartsAtLocal { get; set; } = DateTime.Today.AddHours(9);
    [Required,MaxLength(120)] public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
}
public sealed class WorkTemplateSaveModel
{
    public bool IncludeChildren { get; set; } = true;
    public int SourceTaskId { get; set; }
    public int? TemplateId { get; set; }
    [Required,MaxLength(120)] public string Name { get; set; } = "";
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public string SourceHash { get; set; } = "";
    public string RowVersion { get; set; } = "";
}
public sealed class WorkRecurringScheduleModel : WorkTaskSpawnModel
{
    public DateOnly? StartDate { get; set; }
    public TimeOnly? StartTime { get; set; }
    [Required,MaxLength(120)] public string Name { get; set; } = "";
    public int? Id { get; set; }
    public string RowVersion { get; set; } = "";
    public WorkRepeatFrequency Frequency { get; set; } = WorkRepeatFrequency.Daily;
    [Range(1,366)] public int Interval { get; set; } = 1;
    [Range(0,127)] public int Weekdays { get; set; }
    public int[] SelectedWeekdays { get; set; } = [];
    public WorkRepeatMissingDay MissingDay { get; set; } = WorkRepeatMissingDay.Skip;
    public WorkRepeatCatchUp CatchUp { get; set; } = WorkRepeatCatchUp.All;
    [Range(1,1440)] public int GraceMinutes { get; set; } = 5;
    public DateTime? EndsAtLocal { get; set; }
    public bool IsPaused { get; set; } = true;
}
public sealed class WorkTaskRepeatingPage
{
    public bool PickSource { get; set; }
    public string? Keyword { get; set; }
    public List<WorkTemplateSourceItem> Sources { get; set; } = [];
    public string Section { get; set; } = "all";
    public int? WorkspaceId { get; set; }
    public List<WorkTemplateListItem> Templates { get; set; } = [];
    public List<WorkRecurringSchedule> Schedules { get; set; } = [];
}
public sealed record WorkTemplateVersionItem(long Id,int Version,DateTime CreatedAtUtc);
public sealed record WorkTemplateSourceItem(int Id,string Title);
public sealed record WorkTemplateListItem(int Id,string Name,int Version,bool IsArchived,string RowVersion,long VersionId,bool Owned,int SourceTaskId,IReadOnlyList<WorkTemplateVersionItem> Versions);
public sealed record WorkRepeatGroup(int Id,int WorkspaceId,string Name);
public sealed record WorkOccurrenceItem(DateTime ScheduledAtUtc,WorkOccurrenceStatus Status,int? VisibleTaskId,int? TemplateVersion);
public sealed record WorkRepeatPreviewItem(DateTime Local,DateTime Utc,string TimeZone);
