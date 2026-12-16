using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed record ApprovalValidationError(int StatusCode, string Message);

/// <summary>Validates and applies attendance adjustments only at final approval.</summary>
public sealed class AttendanceExplanationFinalApprovalService(ApplicationDbContext db, PersonalAttendanceReport report,
    AttendanceClosingService closing, IHttpContextAccessor http)
{
    public async Task<ApprovalValidationError?> ApplyAsync(WorkRequest request, AttendanceExplanation explanation,
        AttendanceExplanationDecisionForm form, string? note, CancellationToken ct)
    {
                var actor = http.HttpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (actor is null) return new ApprovalValidationError(403, "Cần đăng nhập để điều chỉnh chấm công.");
                await closing.CheckSourceEditAsync(actor, request.BranchId, explanation.WorkDate, ct);
                var schedule = await db.WorkSchedules
                    .AsNoTracking()
                    .SingleOrDefaultAsync(row =>
                        row.Id == explanation.WorkScheduleId,
                        ct);

                if (schedule is null ||
                    schedule.Status !=
                        WorkScheduleStatus.Published ||
                    schedule.IsDayOff ||
                    schedule.EmployeeId != request.EmployeeId ||
                    schedule.BranchId != request.BranchId ||
                    schedule.WorkDate != explanation.WorkDate ||
                    string.IsNullOrWhiteSpace(
                        schedule.Configuration))
                    return new ApprovalValidationError(409, 
                        "Lịch làm việc đã thay đổi hoặc bị khóa.");

                var shift = ShiftRules.Read(
                    schedule.Configuration);

                var periods = shift.Periods
                    .OrderBy(period =>
                        ShiftRules.Interval(period).Start)
                    .ToArray();

                if (explanation.PeriodIndex < 0 ||
                    explanation.PeriodIndex >= periods.Length)
                    return new ApprovalValidationError(409, 
                        "Khung ca đã thay đổi.");

                var period =
                    periods[explanation.PeriodIndex];

                var (start, end) =
                    ShiftRules.Interval(period);

                var origin = schedule.WorkDate
                    .ToDateTime(TimeOnly.MinValue);

                if (origin.AddMinutes(start) !=
                        explanation.ExpectedStart ||
                    origin.AddMinutes(end) !=
                        explanation.ExpectedEnd ||
                    explanation.ScheduleFingerprint is { } fingerprint &&
                        fingerprint != AttendanceExplanationFingerprint.Of(schedule.Configuration))
                    return new ApprovalValidationError(409, 
                        "Giờ làm việc đã thay đổi.");

                // Lấy lại dữ liệu chấm công hiện tại

                var month = new DateOnly(
                    schedule.WorkDate.Year,
                    schedule.WorkDate.Month, 1);

                var attendance = await report.BuildAsync(
                    request.EmployeeId, month, ct);

                if (!attendance.Shifts.TryGetValue(
                        schedule.WorkDate, out var dayShifts))
                    return new ApprovalValidationError(409, 
                        "Không tìm thấy kết quả chấm công.");

                var current = dayShifts
                    .FirstOrDefault(row =>
                        row.ScheduleId == schedule.Id)?
                    .Periods.FirstOrDefault(row =>
                        row.PeriodIndex ==
                            explanation.PeriodIndex);

                if (current is null ||
                    current.IsFullyExcused)
                    return new ApprovalValidationError(409, 
                        "Khung ca không còn phù hợp để giải trình.");

                if (current.CheckIn !=
                        explanation.OriginalCheckIn ||
                    current.CheckOut !=
                        explanation.OriginalCheckOut)
                    return new ApprovalValidationError(409, 
                        "Dữ liệu chấm công đã thay đổi sau khi gửi đơn.");

                // Giờ được người quản lý duyệt

                var approvedIn =
                    VietnamTime(form.ApprovedCheckIn)
                    ?? explanation.RequestedCheckIn;

                var approvedOut =
                    VietnamTime(form.ApprovedCheckOut)
                    ?? explanation.RequestedCheckOut;

                // Không bổ sung giờ ngoài nội dung đơn

                if (approvedIn.HasValue &&
                    !explanation.RequestedCheckIn.HasValue)
                    return new ApprovalValidationError(400, 
                        "Đơn không đề nghị sửa giờ vào.");

                if (approvedOut.HasValue &&
                    !explanation.RequestedCheckOut.HasValue)
                    return new ApprovalValidationError(400, 
                        "Đơn không đề nghị sửa giờ ra.");

                var requiredStart =
                    current.RequiredStart ??
                    explanation.ExpectedStart;

                var requiredEnd =
                    current.RequiredEnd ??
                    explanation.ExpectedEnd;

                var earliestIn = VietnamTime(
                    requiredStart.AddMinutes(
                        -shift.CheckInBefore));

                var latestIn = VietnamTime(
                    requiredStart.AddMinutes(
                        shift.CheckInAfter));

                var earliestOut = VietnamTime(
                    requiredEnd.AddMinutes(
                        -shift.CheckOutBefore));

                var latestOut = VietnamTime(
                    requiredEnd.AddMinutes(
                        shift.CheckOutAfter));

                if (approvedIn.HasValue &&
                    (approvedIn < earliestIn ||
                     approvedIn > latestIn ||
                     approvedIn > DateTimeOffset.UtcNow))
                    return new ApprovalValidationError(400, 
                        "Giờ vào được duyệt không hợp lệ.");

                if (approvedOut.HasValue &&
                    (approvedOut < earliestOut ||
                     approvedOut > latestOut ||
                     approvedOut > DateTimeOffset.UtcNow))
                    return new ApprovalValidationError(400, 
                        "Giờ ra được duyệt không hợp lệ.");

                var effectiveIn =
                    approvedIn ?? current.CheckIn;

                var effectiveOut =
                    approvedOut ?? current.CheckOut;

                if (effectiveIn.HasValue &&
                    effectiveOut.HasValue &&
                    effectiveOut <= effectiveIn)
                    return new ApprovalValidationError(400, 
                        "Giờ ra phải lớn hơn giờ vào.");

                var usedByOtherPeriods = attendance.Shifts.Values.SelectMany(rows => rows)
                    .SelectMany(row => row.Periods.Select(period => new { row.ScheduleId, Period = period }))
                    .Where(row => row.ScheduleId != schedule.Id || row.Period.PeriodIndex != explanation.PeriodIndex)
                    .SelectMany(row => new[] { row.Period.CheckIn, row.Period.CheckOut })
                    .Where(value => value.HasValue).Select(value => value!.Value).ToHashSet();
                if (approvedIn.HasValue && usedByOtherPeriods.Contains(approvedIn.Value) ||
                    approvedOut.HasValue && usedByOtherPeriods.Contains(approvedOut.Value))
                    return new ApprovalValidationError(400, "Giờ duyệt đã được sử dụng ở khung ca khác.");

                var excuseLate =
                    form.ExcuseLateArrival ||
                    explanation.Type ==
                        AttendanceExplanationType.LateArrival;

                var excuseEarly =
                    form.ExcuseEarlyDeparture ||
                    explanation.Type ==
                        AttendanceExplanationType.EarlyDeparture;

                if (excuseLate &&
                    current.LateMinutes is not > 0)
                    return new ApprovalValidationError(400, 
                        "Không có vi phạm đi muộn.");

                if (excuseEarly &&
                    current.EarlyMinutes is not > 0)
                    return new ApprovalValidationError(400, 
                        "Không có vi phạm về sớm.");

                // Bắt buộc có ghi chú nếu điều chỉnh
                // khác nội dung nhân viên đề nghị

                if ((approvedIn !=
                        explanation.RequestedCheckIn ||
                     approvedOut !=
                        explanation.RequestedCheckOut ||
                     (excuseLate &&
                      explanation.Type !=
                        AttendanceExplanationType.LateArrival) ||
                     (excuseEarly &&
                      explanation.Type !=
                        AttendanceExplanationType.EarlyDeparture))
                    && string.IsNullOrWhiteSpace(note))
                    return new ApprovalValidationError(400, 
                        "Vui lòng ghi lý do điều chỉnh.");

                explanation.ApprovedCheckIn = approvedIn;
                explanation.ApprovedCheckOut = approvedOut;

                explanation.ExcuseLateArrival = excuseLate;
                explanation.ExcuseEarlyDeparture = excuseEarly;        return null;
    }

    private static DateTimeOffset? VietnamTime(DateTime? value)
    {
        if (!value.HasValue) return null;
        return new DateTimeOffset(DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified), TimeSpan.FromHours(7));
    }
}
