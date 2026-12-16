using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum RequestUnit { Hour, Day, WorkCredit }
public enum WorkRequestKind
{
    Leave = 0,
    Overtime = 1,
    AttendanceExplanation = 2
}
public enum WorkRequestStatus { Pending, Approved, Rejected, Cancelled }
public enum OvertimeDayType { Regular, Rest, Holiday }


public sealed class OvertimeTypeLabel
{
    [Key] public OvertimeDayType DayType { get; set; }
    [MaxLength(100)] public string Name { get; set; } = "";
}

public sealed class LeaveType
{
    public int Id { get; set; }
    [MaxLength(30)] public string Code { get; set; } = "";
    [MaxLength(100)] public string Name { get; set; } = "";
    public bool IsPaid { get; set; }
    public bool DeductAnnualLeave { get; set; }
    public bool RequiresEvidence { get; set; }
    public RequestUnit Unit { get; set; }
    public bool IsActive { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
}

public sealed class LeaveBalance
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int Year { get; set; }
    public RequestUnit Unit { get; set; }
    public decimal Granted { get; set; }
    public decimal Used { get; set; }
}

public sealed class WorkRequest
{
    public int Id { get; set; }
    public WorkRequestKind Kind { get; set; }
    public WorkRequestStatus Status { get; set; }
    public AttendanceExplanation? AttendanceExplanation
    { get; set; }
    public ICollection<WorkRequestAttachment> Attachments { get; set; } = new List<WorkRequestAttachment>();
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public int? LeaveTypeId { get; set; }
    public LeaveType? LeaveType { get; set; }
    [MaxLength(100)] public string? LeaveTypeName { get; set; }
    public bool PaidLeave { get; set; }
    public bool DeductAnnualLeave { get; set; }
    public RequestUnit? LeaveUnit { get; set; }
    public bool FullDay { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    public byte[]? EvidencePdf { get; set; }
    public decimal? LeaveQuantity { get; set; }
    public int ScheduledLeaveMinutes { get; set; }
    public int? ApprovedMinutes { get; set; }
    public DateTime? ActualStart { get; set; }
    public DateTime? ActualEnd { get; set; }
    public int? ActualMinutes { get; set; }
    public int? PayrollMinutes { get; set; }
    public OvertimeDayType? DayType { get; set; }
    public int? NightMinutes { get; set; }
    [MaxLength(500)] public string? WorkContent { get; set; }
    public DateTime? RequestedBreakStart { get; set; }
    public int? RequestedBreakMinutes { get; set; }
    public DateTime? ApprovedStart { get; set; }
    public DateTime? ApprovedEnd { get; set; }
    public DateTime? ActualBreakStart { get; set; }
    public int? ActualBreakMinutes { get; set; }
    public string? OvertimePayrollSnapshot { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class WorkRequestHistory
{
    public long Id { get; set; }
    public int? WorkRequestId { get; set; }
    public WorkRequest? WorkRequest { get; set; }
    public int? LeaveBalanceId { get; set; }
    public LeaveBalance? LeaveBalance { get; set; }
    public int? LeaveTypeId { get; set; }
    public LeaveType? LeaveType { get; set; }
    [MaxLength(450)] public string ActorId { get; set; } = "";
    [MaxLength(40)] public string Action { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    [MaxLength(1500)] public string? Changes { get; set; }
    public DateTimeOffset At { get; set; }
}
