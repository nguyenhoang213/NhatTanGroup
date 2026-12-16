using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public static class ApprovalRequestTypes
{
    public const string Leave = "LEAVE";
    public const string Overtime = "OVERTIME";
    public const string AttendanceExplanation = "ATTENDANCE_EXPLANATION";
    public const string ProfileChange = "PROFILE_CHANGE";
    public const string AttendanceClosing = "ATTENDANCE_CLOSING";
    public const string Payroll = "PAYROLL";
    public const string WorkSchedule = "WORK_SCHEDULE";

    public static readonly IReadOnlyList<ApprovalRequestTypeDefinition> All =
    [
        new(WorkSchedule, "Xác nhận lịch làm việc", "Schedules.View", "Schedules.Approve", "Schedules.Approve"),
        new(Leave, "Đơn xin nghỉ", "Leave.View", "Leave.Approve", "Leave.Reject"),
        new(Overtime, "Đơn xin tăng ca", "Overtime.View", "Overtime.Approve", "Overtime.Reject"),
        new(AttendanceExplanation, "Đơn giải trình chấm công", "AttendanceExplanation.View",
            "AttendanceExplanation.Approve", "AttendanceExplanation.Reject"),
        new(ProfileChange, "Đơn thay đổi thông tin cá nhân", "ProfileChanges.View",
            "ProfileChanges.Approve", "ProfileChanges.Reject"),
        new(AttendanceClosing, "Chốt công", "AttendanceClosing.View", "AttendanceClosing.Approve", "AttendanceClosing.Approve"),
        new(Payroll, "Duyệt bảng lương", "Payroll.View", "Payroll.Approve", "Payroll.Approve")
    ];

    public static ApprovalRequestTypeDefinition? Find(string code) =>
        All.FirstOrDefault(item => item.Code == code);
}

public sealed record ApprovalRequestTypeDefinition(string Code, string Name, string ViewPermission,
    string ApprovePermission, string RejectPermission);

public enum ApprovalInstanceStatus : byte { Pending = 1, Approved = 2, Rejected = 3, Cancelled = 4 }
public enum ApprovalStepStatus : byte { Waiting = 1, Pending = 2, Approved = 3, Rejected = 4, Skipped = 5 }

public sealed class ApprovalWorkflow
{
    public long Id { get; set; }
    [MaxLength(40)] public string RequestTypeCode { get; set; } = string.Empty;
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(450)] public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset UpdatedAt { get; set; }
    [MaxLength(450)] public string UpdatedBy { get; set; } = string.Empty;
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<ApprovalWorkflowStep> Steps { get; set; } = [];
}

public sealed class ApprovalWorkflowStep
{
    public long Id { get; set; }
    public long WorkflowId { get; set; }
    public ApprovalWorkflow Workflow { get; set; } = null!;
    public byte StepOrder { get; set; }
    public List<ApprovalWorkflowApprover> Approvers { get; set; } = [];
}

public sealed class ApprovalWorkflowApprover
{
    public long Id { get; set; }
    public long WorkflowStepId { get; set; }
    public ApprovalWorkflowStep WorkflowStep { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
}

public sealed class ApprovalInstance
{
    public long Id { get; set; }
    public long WorkflowId { get; set; }
    public ApprovalWorkflow Workflow { get; set; } = null!;
    [MaxLength(40)] public string RequestTypeCode { get; set; } = string.Empty;
    public int? WorkRequestId { get; set; }
    public WorkRequest? WorkRequest { get; set; }
    public int? EmployeeChangeRequestId { get; set; }
    public EmployeeChangeRequest? EmployeeChangeRequest { get; set; }
    public long? AttendanceClosingVersionId { get; set; }
    public AttendanceClosingVersion? AttendanceClosingVersion { get; set; }
    public long? PayrollBatchVersionId { get; set; }
    public PayrollBatchVersion? PayrollBatchVersion { get; set; }
    public long? ScheduleReviewId { get; set; }
    public ScheduleReview? ScheduleReview { get; set; }
    public int RequesterEmployeeId { get; set; }
    public Employee Requester { get; set; } = null!;
    public int BranchId { get; set; }
    public int? DepartmentId { get; set; }
    public byte CurrentStep { get; set; } = 1;
    public byte TotalSteps { get; set; }
    public ApprovalInstanceStatus Status { get; set; } = ApprovalInstanceStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<ApprovalInstanceStep> Steps { get; set; } = [];
    public List<ApprovalActionLog> ActionLogs { get; set; } = [];
}

public sealed class ApprovalInstanceStep
{
    public long Id { get; set; }
    public long InstanceId { get; set; }
    public ApprovalInstance Instance { get; set; } = null!;
    public byte StepOrder { get; set; }
    public ApprovalStepStatus Status { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    [MaxLength(450)] public string? ProcessedByUserId { get; set; }
    public int? ProcessedByEmployeeId { get; set; }
    [MaxLength(500)] public string? ReviewNote { get; set; }
    public List<ApprovalInstanceApprover> Approvers { get; set; } = [];
}

public sealed class ApprovalInstanceApprover
{
    public long Id { get; set; }
    public long InstanceStepId { get; set; }
    public ApprovalInstanceStep InstanceStep { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    [MaxLength(450)] public string UserId { get; set; } = string.Empty;
}

public sealed class ApprovalActionLog
{
    public long Id { get; set; }
    public long InstanceId { get; set; }
    public ApprovalInstance Instance { get; set; } = null!;
    public byte StepOrder { get; set; }
    [MaxLength(30)] public string Action { get; set; } = string.Empty;
    [MaxLength(450)] public string ActorUserId { get; set; } = string.Empty;
    public int? ActorEmployeeId { get; set; }
    public ApprovalInstanceStatus PreviousStatus { get; set; }
    public ApprovalInstanceStatus NewStatus { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
