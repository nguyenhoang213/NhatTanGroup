using System.Text.Json;
using System.Text.Json.Serialization;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

// Projection and validation only. Shift matching and credits remain in the shared calculator.
public static class AttendanceClosingProjection
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.Strict
    };
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
    public static T Read<T>(string value) => JsonSerializer.Deserialize<T>(value, Json)
        ?? throw new RequestRuleException("Dữ liệu chốt công không hợp lệ.");
    public static bool Editable(AttendanceClosingStatus status) => status is AttendanceClosingStatus.Draft or
        AttendanceClosingStatus.Reopened or AttendanceClosingStatus.Rejected or AttendanceClosingStatus.Withdrawn;
    public static string StatusName(AttendanceClosingStatus status) => status switch
    {
        AttendanceClosingStatus.PendingLevel1 => "Chờ duyệt cấp 1", AttendanceClosingStatus.PendingLevel2 => "Chờ duyệt cấp 2",
        AttendanceClosingStatus.Closed => "Đã chốt", AttendanceClosingStatus.Reopened => "Đã mở lại",
        AttendanceClosingStatus.Rejected => "Bị từ chối", AttendanceClosingStatus.Withdrawn => "Đã thu hồi", _ => "Chưa chốt"
    };
    public static string Tooltip(AttendanceClosingDay day)
    {
        static string Hour(DateTimeOffset? value, bool explained, string? reason) => value.HasValue
            ? value.Value.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm") +
                (explained && !string.IsNullOrWhiteSpace(reason) ? " (" + reason.Trim() + ")" : "") : "—";
        return $"Số công: {day.Total?.ToString("0.##") ?? "Chưa đủ căn cứ"}\nGiờ vào: {Hour(day.CheckIn, day.CheckInExplained, day.CheckInExplanationReason)}\nGiờ ra: {Hour(day.CheckOut, day.CheckOutExplained, day.CheckOutExplanationReason)}";
    }

    public static (AttendanceClosingSummary Summary, AttendanceClosingIssue[] Issues) Build(int employeeId,
        DateOnly month, PersonalAttendanceViewModel report, AttendanceSourceBatch source,
        IReadOnlyList<AttendanceClosingConfirmation> confirmations, DateOnly? startsOn = null)
    {
        var issues = new List<AttendanceClosingIssue>();
        var days = new List<AttendanceClosingDay>();
        var employeeSchedules = source.Schedules.Where(s => s.EmployeeId == employeeId && !s.IsDayOff && s.Configuration != null).ToArray();
        var employeeRequests = source.Requests.Where(r => r.EmployeeId == employeeId).ToArray();
        var map = confirmations.Where(c => c.EmployeeId == employeeId).ToDictionary(c => (c.Day, c.Kind));
        for (var day = month; day < month.AddMonths(1); day = day.AddDays(1))
        {
            void Issue(string code, string message, bool blocking = true) => issues.Add(new(employeeId, day, code, message, blocking));
            if (startsOn.HasValue && day < startsOn.Value) continue;
            var shifts = report.Shifts.GetValueOrDefault(day) ?? [];
            var localNow = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
            var unfinished = day > DateOnly.FromDateTime(localNow) || shifts.SelectMany(s => s.Periods).Any(p => p.ExpectedEnd > localNow);
            var schedules = report.Schedules.GetValueOrDefault(day) ?? [];
            var requests = employeeRequests.Where(r => r.StartsAt < day.AddDays(1).ToDateTime(TimeOnly.MinValue) &&
                r.EndsAt > day.ToDateTime(TimeOnly.MinValue)).ToArray();
            if (requests.Any(r => r.Status == WorkRequestStatus.Pending)) Issue("PendingRequest", "Còn đơn từ ảnh hưởng ngày công chưa xử lý hoàn tất.");
            if (shifts.SelectMany(s => s.Periods).Any(p => p.ExplanationStatus == WorkRequestStatus.Pending))
                Issue("PendingExplanation", "Còn giải trình chấm công đang chờ duyệt.");
            var anomaly = map.GetValueOrDefault((day, AttendanceClosingConfirmationKind.Anomaly));
            var rawToday = report.PunchEvidence.Where(p => DateOnly.FromDateTime(p.OccurredAt.ToOffset(TimeSpan.FromHours(7)).DateTime) == day).ToArray();
            // A next-calendar-day punch can belong to an overnight shift starting earlier.
            var scheduledAtTime = employeeSchedules.Any(s => WorkScheduleRules.OccursOn(s, day));
            if (rawToday.Length > 0 && !scheduledAtTime && anomaly is null)
                Issue("UnscheduledPunch", "Có chấm công nhưng không có lịch, cần xác minh.");
            if (shifts.Any(s => s.RequiresReview)) Issue("Conflict", "Ca, lượt chấm hoặc giải trình có xung đột cần xử lý.");
            if (!unfinished && shifts.Any(s => s.HasMissingPunch) && anomaly is null) Issue("MissingPunch", "Thiếu lượt chấm theo cấu hình ca, cần xử lý hoặc xác minh có lý do.");
            if (shifts.Any(s => s.HasLateViolation)) Issue("Late", "Có đi muộn vượt dung sai.", false);
            if (shifts.Any(s => s.HasEarlyViolation)) Issue("Early", "Có về sớm vượt dung sai.", false);
            decimal holiday = shifts.Sum(s => s.HolidayCredit ?? 0m);
            var holidayConfirmation = map.GetValueOrDefault((day, AttendanceClosingConfirmationKind.Holiday));
            if (source.HolidayDates.Contains(day))
            {
                if (holidayConfirmation is null) Issue("Holiday", "Chưa xác nhận danh sách và định mức hưởng công lễ.");
                else if (holidayConfirmation.Eligible && shifts.Count == 0)
                {
                    if (holidayConfirmation.Credit is null) Issue("HolidayCredit", "Ngày lễ không có lịch phải xác nhận định mức; không mặc định một công.");
                    else holiday = holidayConfirmation.Credit.Value;
                }
            }
            var known = shifts.All(s => s.ActualCredit.HasValue && s.PaidLeaveCredit.HasValue && s.HolidayCredit.HasValue);
            decimal? actual = known ? shifts.Sum(s => s.ActualCredit ?? 0m) : null;
            var paidLeave = shifts.Sum(s => s.PaidLeaveCredit ?? 0m);
            decimal? total = known ? shifts.Sum(s => s.TotalPaidCredit ?? 0m) + (shifts.Count == 0 ? holiday : 0m) : null;
            var adjustment = map.GetValueOrDefault((day, AttendanceClosingConfirmationKind.Adjustment));
            decimal delta = 0m;
            var basis = Write(new { actual, paidLeave, holiday, total, shifts });
            if (adjustment is not null)
            {
                if (adjustment.BasisJson != basis) Issue("AdjustmentChanged", "Căn cứ tính công thay đổi sau điều chỉnh; cần kiểm tra và xác nhận lại.");
                else if (adjustment.Credit.HasValue) { delta = adjustment.Credit.Value - (total ?? 0m); total = adjustment.Credit.Value; }
            }
            if (!unfinished && total is null) Issue("UnknownCredit", "Chưa đủ căn cứ xác định công hưởng lương; không tự coi lượt thiếu là đủ công.");
            if (schedules.Any(s => !s.IsDayOff && s.Configuration == null)) Issue("ShiftConfiguration", "Lịch thiếu cấu hình ca.");
            if (anomaly is not null && anomaly.BasisJson != Write(new { shifts, rawToday = rawToday.Select(p => p.OccurredAt).Distinct().Order().ToArray() }))
                Issue("AnomalyChanged", "Dữ liệu thay đổi sau xác minh bất thường; cần xác minh lại.");
            // Approved overtime snapshots already exclude breaks and overlap, as checked by existing workflow.
            decimal overtimeMinutes = 0m;
            foreach (var request in requests.Where(r => r.Kind == WorkRequestKind.Overtime && r.Status == WorkRequestStatus.Approved &&
                         DateOnly.FromDateTime(r.StartsAt) == day))
            {
                if (request.ActualMinutes.HasValue) overtimeMinutes += request.ActualMinutes.Value;
                else if (request.ApprovedMinutes.HasValue) overtimeMinutes += request.ApprovedMinutes.Value;
                else Issue("Overtime", "Đơn tăng ca chưa có thời lượng được xác nhận.");
            }
            var symbol = !known && adjustment is null ? "?" : holiday > 0 ? "L" : paidLeave > 0 ? "P" : shifts.Count == 0 ? schedules.Any(s => s.IsDayOff) ? "N" : "—" : "";
            if (unfinished) { actual = null; total = null; symbol = "…"; }
            var firstMarker = shifts.SelectMany(s => s.Periods).Where(p => p.CheckIn.HasValue).OrderBy(p => p.CheckIn).FirstOrDefault();
            var lastMarker = shifts.SelectMany(s => s.Periods).Where(p => p.CheckOut.HasValue).OrderByDescending(p => p.CheckOut).FirstOrDefault();
            days.Add(new(day, shifts.Sum(s => s.PlannedCredit ?? 0m), actual, paidLeave, holiday, 0m, delta, total,
                overtimeMinutes / 60m, shifts.Sum(s => s.HolidayWorkedMinutes ?? 0m) / 60m,
                shifts.Sum(s => s.NightWorkedMinutes ?? 0m) / 60m,
                shifts.SelectMany(s => s.Periods).Sum(p => p.LateViolationMinutes),
                shifts.SelectMany(s => s.Periods).Sum(p => p.EarlyViolationMinutes), symbol)
            {
                HasCorrection = adjustment is { Credit: not null } && adjustment.BasisJson == basis ||
                    shifts.SelectMany(s => s.Periods).Any(p => p.ExplanationStatus == WorkRequestStatus.Approved && !p.ExplanationConflict),
                CheckIn = firstMarker?.CheckIn,
                CheckOut = lastMarker?.CheckOut,
                CheckInExplained = firstMarker is { ExplanationStatus: WorkRequestStatus.Approved, ExplanationConflict: false } && firstMarker.CheckIn != firstMarker.OriginalCheckIn,
                CheckOutExplained = lastMarker is { ExplanationStatus: WorkRequestStatus.Approved, ExplanationConflict: false } && lastMarker.CheckOut != lastMarker.OriginalCheckOut,
                CheckInExplanationReason = firstMarker?.ExplanationReason,
                CheckOutExplanationReason = lastMarker?.ExplanationReason
            });
        }
        var configurations = employeeSchedules.Select(s => ShiftRules.Read(s.Configuration!)).ToArray();
        return (new(days)
        {
            HolidayDates = source.HolidayDates.Where(d => d >= month && d < month.AddMonths(1)).Order().ToArray(),
            BeforeWindowDays = configurations.Length == 0 ? 0 : (int)Math.Ceiling(configurations.Max(c => Math.Max(c.CheckInBefore, c.CheckOutBefore)) / 1440m),
            AfterWindowDays = configurations.Length == 0 ? 0 : (int)Math.Ceiling(configurations.Max(c => Math.Max(c.CheckInAfter, c.CheckOutAfter)) / 1440m)
        }, issues.ToArray());
    }

    public static PersonalAttendanceViewModel Restrict(PersonalAttendanceViewModel report, IReadOnlySet<DateOnly> days)
    {
        var windows = report.Schedules.Where(pair => days.Contains(pair.Key)).SelectMany(pair => pair.Value)
            .Where(schedule => !schedule.IsDayOff && schedule.Configuration != null)
            .Select(PersonalAttendanceCalculator.ReceivingEnvelope).ToArray();
        var overtime = report.OvertimeEvidence.Where(r => days.Contains(DateOnly.FromDateTime(r.StartsAt))).ToArray();
        return report with
        {
            Schedules = report.Schedules.Where(p => days.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            Shifts = report.Shifts.Where(p => days.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            Punches = report.Punches.Where(p => days.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            Leaves = report.Leaves.Where(p => days.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            Overtime = report.Overtime.Where(p => days.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            UnscheduledHolidayCredits = report.UnscheduledHolidayCredits.Where(p => days.Contains(p.Key)).ToDictionary(p => p.Key, p => p.Value),
            OvertimeEvidence = overtime,
            PunchEvidence = report.PunchEvidence.Where(p => days.Contains(DateOnly.FromDateTime(p.OccurredAt.ToOffset(TimeSpan.FromHours(7)).DateTime)) ||
                windows.Any(window => p.OccurredAt >= window.From && p.OccurredAt <= window.To) ||
                overtime.Any(r => p.OccurredAt.ToOffset(TimeSpan.FromHours(7)).DateTime >= (r.ActualStart ?? r.StartsAt) &&
                    p.OccurredAt.ToOffset(TimeSpan.FromHours(7)).DateTime <= (r.ActualEnd ?? r.EndsAt))).ToArray()
        };
    }
}
