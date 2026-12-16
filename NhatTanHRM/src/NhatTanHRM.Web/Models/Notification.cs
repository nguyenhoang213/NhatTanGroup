namespace NhatTanHRM.Models;

public enum NotificationCategory
{
    Profile = 1, Contract, Attendance, Leave, Overtime, Payroll, System, Schedule, Work, News
}

public enum NotificationTarget
{
    ProfileReview = 1, PersonalProfileRequest, ExpiringContracts, PersonalContract, None, PersonalSchedule, WorkRequest, WorkTask, AttendanceExplanation, AttendanceClosing, PayrollBatch, PersonalPayslip, ScheduleReview, News
}

public sealed class Notification
{
    public long Id { get; set; }
    public string UserId { get; set; } = "";
    public NotificationCategory Category { get; set; }
    public NotificationTarget Target { get; set; }
    public int? ReferenceId { get; set; }
    public string EventKey { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime SentAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public bool IsPinned { get; set; }
    public DateTime? DeletedAtUtc { get; set; }
    public bool PushEligible { get; set; }
}
