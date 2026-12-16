using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum WorkRepeatFrequency : byte { Daily=1, Weekly, Monthly, Yearly, IntervalDays, Quarterly }
public enum WorkRecurringCreationMode : byte { Scheduled=1, PreGenerate=2 }
public enum WorkRepeatCatchUp : byte { All=1, Latest, Skip }
public enum WorkRepeatMissingDay : byte { Skip=1, LastDay }
public enum WorkOccurrenceStatus : byte { Created=1, Skipped }

public sealed class WorkTaskTemplate
{
    public int Id { get; set; }
    public int? WorkspaceId { get; set; }
    public int SourceTaskId { get; set; }
    public int OwnerEmployeeId { get; set; }
    [MaxLength(450)] public string OwnerUserId { get; set; } = "";
    [MaxLength(120)] public string Name { get; set; } = "";
    public Guid CreationKey { get; set; }
    public int CurrentVersion { get; set; } = 1;
    public bool IsArchived { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public WorkTask SourceTask { get; set; } = null!;
    public ICollection<WorkTaskTemplateVersion> Versions { get; set; } = new List<WorkTaskTemplateVersion>();
}
public sealed class WorkTaskTemplateVersion
{
    public long Id { get; set; }
    public int TemplateId { get; set; }
    public int Version { get; set; }
    [MaxLength(1048576)] public string BlueprintJson { get; set; } = "";
    [MaxLength(64)] public string ContentHash { get; set; } = "";
    public int CreatedByEmployeeId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public WorkTaskTemplate Template { get; set; } = null!;
}
public sealed class WorkRecurringSchedule
{
    [MaxLength(1048576)] public string? BlueprintJson { get; set; }
    public WorkRecurringCreationMode CreationMode { get; set; } = WorkRecurringCreationMode.Scheduled;
    public bool IncludeChildren { get; set; } = true;
    public bool SkipIfPreviousIncomplete { get; set; }
    public bool UseMonthEnd { get; set; }
    public int? MonthDay { get; set; }
    public int? MaxOccurrences { get; set; }
    public int Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(450)] public string OwnerUserId { get; set; } = "";
    public int OwnerEmployeeId { get; set; }
    public Guid CreationKey { get; set; }
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    public long? TemplateVersionId { get; set; }
    public WorkTaskTemplateVersion TemplateVersion { get; set; } = null!;
    public int? DestinationWorkspaceId { get; set; }
    public int? WorkGroupId { get; set; }
    public WorkTaskPrivacy Privacy { get; set; } = WorkTaskPrivacy.Private;
    public int? AssigneeEmployeeId { get; set; }
    public int? ReviewerEmployeeId { get; set; }
    public int? DeadlineOffsetMinutes { get; set; }
    public WorkRepeatFrequency Frequency { get; set; }
    public int Interval { get; set; } = 1;
    public int Weekdays { get; set; }
    public WorkRepeatMissingDay MissingDay { get; set; } = WorkRepeatMissingDay.Skip;
    public WorkRepeatCatchUp CatchUp { get; set; } = WorkRepeatCatchUp.All;
    public int GraceMinutes { get; set; } = 5;
    [MaxLength(120)] public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
    public DateTime StartsAtLocal { get; set; }
    public DateTime? EndsAtLocal { get; set; }
    public int NextIndex { get; set; }
    public DateTime? NextRunAtUtc { get; set; }
    public bool IsPaused { get; set; } = true;
    public bool IsArchived { get; set; }
    [MaxLength(500)] public string? LastError { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}
public sealed class WorkRecurringOccurrence
{
    [MaxLength(4000)] public string? DocumentIdsJson { get; set; }
    public long? TemplateVersionId { get; set; }
    [MaxLength(4000)] public string? PolicyJson { get; set; }
    public int ScheduleId { get; set; }
    public DateTime ScheduledAtUtc { get; set; }
    public int FromIndex { get; set; }
    public int ThroughIndex { get; set; }
    public WorkOccurrenceStatus Status { get; set; }
    public int? RootTaskId { get; set; }
    public DateTime ProcessedAtUtc { get; set; }
    public WorkRecurringSchedule Schedule { get; set; } = null!;
    public WorkTask? RootTask { get; set; }
}
public sealed class WorkRecurringTemplateFile
{
    public long Id { get; set; }
    public int ScheduleId { get; set; }
    public WorkRecurringSchedule Schedule { get; set; } = null!;
    [MaxLength(255)] public string OriginalName { get; set; } = "";
    [MaxLength(80)] public string StoredName { get; set; } = "";
    public long Size { get; set; }
    public bool IsArchived { get; set; }
    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
}
public sealed class WorkTaskSpawn
{
    public Guid RequestId { get; set; }
    [MaxLength(450)] public string CreatedByUserId { get; set; } = "";
    [MaxLength(64)] public string RequestHash { get; set; } = "";
    public int RootTaskId { get; set; }
    public WorkTask RootTask { get; set; } = null!;
    public long? TemplateVersionId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class WorkTaskRepeatAudit
{
    public long Id { get; set; }
    public int? TemplateId { get; set; }
    public int? ScheduleId { get; set; }
    public long? BeforeTemplateVersionId { get; set; }
    public long? AfterTemplateVersionId { get; set; }
    [MaxLength(450)] public string ActorUserId { get; set; } = "";
    public int ActorEmployeeId { get; set; }
    [MaxLength(40)] public string Action { get; set; } = "";
    public bool IsBackground { get; set; }
    [MaxLength(4000)] public string? BeforeJson { get; set; }
    [MaxLength(4000)] public string? AfterJson { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
