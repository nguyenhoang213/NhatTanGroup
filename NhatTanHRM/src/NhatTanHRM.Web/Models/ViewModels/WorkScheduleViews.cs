using NhatTanHRM.Models;

namespace NhatTanHRM.Models.ViewModels;

public sealed record ScheduleEmployee(int Id, string Code, string Name, int? BranchId, string BranchName, string? AvatarPath)
{
    public bool IsProbation { get; init; }
    public DateOnly? ProbationStart { get; init; }
    public DateOnly? ProbationEnd { get; init; }
}
public sealed record ScheduleCell(int EmployeeId, DateOnly Date);
public sealed record ScheduleBatchEdit(int EmployeeId, int BranchId, DateOnly Date, long? ScheduleId,
    string? Version, int? ShiftId, DateTime? ShiftUpdatedAtUtc, bool DayOff);

public sealed class ScheduleCommand
{
    public string Operation { get; set; } = "";
    public int BranchId { get; set; }
    public int? SupportBranchId { get; set; }
    public long? ScheduleId { get; set; }
    public string Scope { get; set; } = "one";
    public string Policy { get; set; } = "skip";
    public ScheduleCell[] Cells { get; set; } = [];
    public int[] EmployeeIds { get; set; } = [];
    public DateOnly Start { get; set; }
    public DateOnly? End { get; set; }
    public DateOnly? SourceStart { get; set; }
    public DateOnly? SourceEnd { get; set; }
    public string? CopyTarget { get; set; }
    public int? SourceEmployeeId { get; set; }
    public int? TargetEmployeeId { get; set; }
    public string Repeat { get; set; } = "none";
    public int Interval { get; set; } = 1;
    public int[] Days { get; set; } = [];
    public int? ShiftId { get; set; }
    public int? PatternId { get; set; }
    public int PatternOffset { get; set; }
    public ShiftConfiguration? Configuration { get; set; }
    public string? Note { get; set; }
    public string? Confirmation { get; set; }
}
