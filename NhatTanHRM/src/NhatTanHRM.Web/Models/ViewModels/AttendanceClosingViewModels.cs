using System.ComponentModel.DataAnnotations;
using NhatTanHRM.Services;

namespace NhatTanHRM.Models.ViewModels;

public sealed record AttendanceClosingIssue(int EmployeeId, DateOnly Day, string Code, string Message, bool Blocking = true);
public sealed record AttendanceClosingDay(DateOnly Day, decimal Planned, decimal? Actual, decimal PaidLeave,
    decimal Holiday, decimal OtherPaid, decimal Adjustment, decimal? Total, decimal OvertimeHours,
    decimal HolidayHours, decimal NightHours, decimal LateMinutes, decimal EarlyMinutes, string Symbol)
{
    public bool HasCorrection { get; init; }
    public DateTimeOffset? CheckIn { get; init; }
    public DateTimeOffset? CheckOut { get; init; }
    public bool CheckInExplained { get; init; }
    public bool CheckOutExplained { get; init; }
    public string? CheckInExplanationReason { get; init; }
    public string? CheckOutExplanationReason { get; init; }
}
public sealed record AttendanceClosingSummary(IReadOnlyList<AttendanceClosingDay> Days)
{
    public int? DepartmentId { get; init; }
    public string? DepartmentName { get; init; }
    public IReadOnlyList<DateOnly> HolidayDates { get; init; } = [];
    public int BeforeWindowDays { get; init; }
    public int AfterWindowDays { get; init; }
    public decimal Planned => Days.Sum(d => d.Planned);
    public decimal Actual => Days.Sum(d => d.Actual ?? 0m);
    public decimal PaidLeave => Days.Sum(d => d.PaidLeave);
    public decimal Holiday => Days.Sum(d => d.Holiday);
    public decimal OtherPaid => Days.Sum(d => d.OtherPaid);
    public decimal LateMinutes => Days.Sum(d => d.LateMinutes);
    public decimal EarlyMinutes => Days.Sum(d => d.EarlyMinutes);
    public decimal Adjustment => Days.Sum(d => d.Adjustment);
    public decimal Total => Days.Sum(d => d.Total ?? 0m);
    public decimal OvertimeHours => Days.Sum(d => d.OvertimeHours);
    public decimal HolidayHours => Days.Sum(d => d.HolidayHours);
    public decimal NightHours => Days.Sum(d => d.NightHours);
}
public sealed record AttendanceClosingPerson(int EmployeeId, string Code, string Name,
    AttendanceClosingSummary Summary, IReadOnlyList<AttendanceClosingIssue> Issues);
public sealed record AttendanceClosingBranch(long? PeriodId, int BranchId, string Name, DateOnly Month,
    AttendanceClosingStatus Status, int Version, string RowVersion, bool SourceChanged, DateTimeOffset? CalculatedAt,
    IReadOnlyList<AttendanceClosingPerson> Employees, IReadOnlySet<string> Actions)
{
    public int ViewVersion { get; init; }
    public bool Level1Skipped { get; init; }
    public bool Level1EditingLocked { get; init; }
}
public sealed record AttendanceClosingPage(DateOnly Month, int? BranchId, string? Status,
    IReadOnlyList<AttendanceClosingBranch> Branches, IReadOnlyList<ManagedAttendanceBranch> Options);
public class AttendanceClosingCommand
{
    public int BranchId { get; set; }
    public int Year { get; set; }
    public int Month { get; set; }
    [MaxLength(100)] public string? RowVersion { get; set; }
    [MaxLength(500)] public string? Reason { get; set; }
    public int Version { get; set; }
    public bool Approve { get; set; }
}
public sealed record AttendanceClosingDetail(PersonalAttendanceDayViewModel Detail, AttendanceClosingDay Summary,
    int BranchId, DateOnly Month, AttendanceClosingStatus Status, string RowVersion, int EmployeeId,
    bool Historical, bool CanConfirm, bool CanAdjust);
public sealed record AttendanceClosingHistory(int BranchId, DateOnly Month, AttendanceClosingVersion[] Versions,
    ApprovalInstance[] Workflow, AuditLog[] Logs);
public sealed record AttendanceClosingDifference(int EmployeeId, string EmployeeName, DateOnly? Day,
    decimal? Before, decimal? After, string Reason);
public sealed record AttendanceClosingChangeSet(int Version, IReadOnlyList<AttendanceClosingDifference> Changes);
public sealed class AttendanceClosingConfirmCommand : AttendanceClosingCommand
{
    public int[] EmployeeIds { get; set; } = [];
    public AttendanceClosingConfirmationKind Kind { get; set; }
    public DateOnly From { get; set; }
    public DateOnly Until { get; set; }
    public bool Eligible { get; set; }
    public decimal? Credit { get; set; }
}
