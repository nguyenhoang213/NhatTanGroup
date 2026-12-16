using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum WorkScheduleStatus { Draft, Published, Locked }

public sealed class WorkSchedule
{
    public long Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public DateOnly WorkDate { get; set; }
    public int? WorkShiftId { get; set; }
    public Guid? SeriesId { get; set; }
    public WorkScheduleStatus Status { get; set; }
    public bool IsDayOff { get; set; }
    public bool IsCustomized { get; set; }
    public string? Configuration { get; set; }
    public int WorkMinutes { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
}

public sealed class WorkSchedulePattern
{
    public int Id { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
    public int CycleDays { get; set; }
    public string Configuration { get; set; } = "";
}

public sealed class WorkScheduleSeries
{
    public Guid Id { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string Rule { get; set; } = "";
}

public sealed record SchedulePatternItem(int Day, int? ShiftId, bool DayOff, ShiftConfiguration? Configuration);
