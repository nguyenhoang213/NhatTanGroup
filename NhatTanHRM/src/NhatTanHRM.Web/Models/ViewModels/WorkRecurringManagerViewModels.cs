using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Models.ViewModels;
public sealed class WorkRecurringDraftModel
{
    public int? Id { get; set; }
    public string? RowVersion { get; set; }
    public Guid RequestId { get; set; } = Guid.NewGuid();
    [Required,StringLength(120)] public string Name { get; set; } = "";
    [Required,RegularExpression("^(None|Day|Week|Month|Quarter|Year)$")] public string TitlePeriodUnit { get; set; } = "None";
    [Range(-120,120)] public int TitlePeriodOffset { get; set; }
    [Required,StringLength(100)] public string TitleDateFormat { get; set; } = "{dd}/{MM}/{yyyy}";
    [StringLength(10000)] public string? Description { get; set; }
    public int? WorkspaceId { get; set; }
    public int? WorkGroupId { get; set; }
    public int AssigneeEmployeeId { get; set; }
    public int? ReviewerEmployeeId { get; set; }
    public int[] Followers { get; set; } = [];
    public WorkTaskPrivacy Privacy { get; set; } = WorkTaskPrivacy.Restricted;
    public WorkTaskPriority Priority { get; set; } = WorkTaskPriority.Normal;
    public WorkTaskProgressMethod ProgressMethod { get; set; } = WorkTaskProgressMethod.Manual;
    public bool RequireAcceptance { get; set; }
    public bool RequiresReview { get; set; }
    public decimal? DeadlineValue { get; set; }
    public string DeadlineUnit { get; set; } = "days";
    public TimeOnly? DeadlineTime { get; set; }
    [StringLength(1048576)] public string NodesJson { get; set; } = "[]";
    [StringLength(100000)] public string? ChecklistText { get; set; }
    public List<WorkReportField> Fields { get; set; } = [];
    public bool EditReportForm { get; set; }
    public bool ApplyReportFormToChildren { get; set; }
    public IFormFile[] TemplateFiles { get; set; } = [];
    public long[] RemoveFileIds { get; set; } = [];
    public WorkRecurringCreationMode CreationMode { get; set; } = WorkRecurringCreationMode.Scheduled;
    public bool IncludeChildren { get; set; } = true;
    public WorkRepeatFrequency Frequency { get; set; } = WorkRepeatFrequency.Daily;
    [Range(1,366)] public int Interval { get; set; } = 1;
    public int[] Weekdays { get; set; } = [];
    public int MonthDay { get; set; } = DateTime.Today.Day;
    public DateOnly StartDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);
    public TimeOnly StartTime { get; set; } = TimeOnly.MinValue;
    public string EndMode { get; set; } = "none";
    public DateOnly? EndDate { get; set; }
    public int? MaxOccurrences { get; set; }
    public bool CreateFirstNow { get; set; }
    public bool SkipIfPreviousIncomplete { get; set; }
    public bool IsPaused { get; set; }
    public WorkRepeatCatchUp CatchUp { get; set; } = WorkRepeatCatchUp.All;
    public WorkRepeatMissingDay MissingDay { get; set; } = WorkRepeatMissingDay.LastDay;
    public bool ConfirmBulk { get; set; }
    public int? ConfirmedPeriods { get; set; }
    public int? ConfirmedTasks { get; set; }
}
public sealed record WorkRecurringListItem(int Id,string Name,string Frequency,WorkRecurringCreationMode CreationMode,bool IncludeChildren,DateTime? NextRunAtUtc,int Generated,string State,string RowVersion,bool CanCreate,bool CanEdit,bool CanRegenerateToday=false);
public sealed class WorkRecurringManagerPage
{
    public int? WorkspaceId { get; set; }
    public string? Keyword { get; set; }
    public string State { get; set; } = "all";
    public IReadOnlyDictionary<string,int> Counts { get; set; } = new Dictionary<string,int>();
    public IReadOnlyList<WorkRecurringListItem> Schedules { get; set; } = [];
    public bool CanCreate { get; set; }
    public int Page { get; set; } = 1;
    public int Total { get; set; }
}
public sealed record WorkRecurringPreview(IReadOnlyList<WorkRepeatSlot> Slots,int NodesPerPeriod,int TotalTasks,bool Finite);
