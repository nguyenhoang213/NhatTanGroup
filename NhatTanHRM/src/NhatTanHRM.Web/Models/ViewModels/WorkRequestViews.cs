using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class WorkRequestForm
{
    [EnumDataType(typeof(WorkRequestKind))] public WorkRequestKind Kind { get; set; }
    public int? LeaveTypeId { get; set; }
    public int? BranchId { get; set; }
    public bool IsFullDayLeave => Kind == WorkRequestKind.Leave && StartTime is null && EndTime is null;
    [Required(ErrorMessage = "Chọn ngày bắt đầu.")] public DateOnly? From { get; set; }
    [Required(ErrorMessage = "Chọn ngày kết thúc.")] public DateOnly? To { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    [Required(ErrorMessage = "Nhập lý do.")] [StringLength(500)] public string Reason { get; set; } = "";
    [StringLength(500)] public string? WorkContent { get; set; }
    public DateOnly? BreakDate { get; set; }
    public TimeOnly? BreakTime { get; set; }
    [Range(0, 1439)] public int? BreakMinutes { get; set; }
    public List<OvertimeBreakForm> Breaks { get; set; } = [];
    public IFormFile? Evidence { get; set; }
}

public sealed class OvertimeBreakForm
{
    public DateOnly? Date { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
}

public sealed class LeaveTypeForm
{
    public int Id { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever] public string? Code { get; set; }
    [Required(ErrorMessage = "Nhập tên loại nghỉ.")] [StringLength(100)] public string Name { get; set; } = "";
    [EnumDataType(typeof(RequestUnit))] public RequestUnit Unit { get; set; }
    public bool IsPaid { get; set; }
    public bool DeductAnnualLeave { get; set; }
    public bool RequiresEvidence { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Version { get; set; }
}

public sealed record WorkRequestSummary(int Id, string EmployeeCode, string Employee, string Branch, string Label, DateTime Start, DateTime End, bool FullDay,
    WorkRequestStatus Status, int? Approved, int? Actual, int? Payroll, DateTime? ApprovedEnd);

public sealed record WorkRequestList(WorkRequestKind Kind, bool Review, int Page, IReadOnlyList<WorkRequestSummary> Rows,
    IReadOnlyList<LeaveBalance> Balances)
{
    public int? BranchId { get; init; }
    public string? Keyword { get; init; }
    public IReadOnlyDictionary<int, string> Branches { get; init; } = new Dictionary<int, string>();
}

public sealed record WorkRequestDetails(WorkRequest Request, bool CanReview, bool IsOwner,
    IReadOnlyList<WorkRequestHistory> History, IReadOnlyList<WorkSchedule> Schedules,
    IReadOnlyList<AttendanceEvent> Punches, bool HasEvidence);
