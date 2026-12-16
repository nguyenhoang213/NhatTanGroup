using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public sealed record PayrollAttendanceInput(long PeriodId, long VersionId, int VersionNumber,
    int EmployeeId, IReadOnlyDictionary<string, decimal> Values);

/// <summary>Maps immutable closing evidence only; never reconstructs shifts or punches.</summary>
public static class PayrollAttendanceProjection
{
    public static readonly IReadOnlySet<string> SupportedCodes = new HashSet<string>([
        "CONG_KE_HOACH", "CONG_THUC_TE", "CONG_PHEP_HUONG_LUONG", "CONG_LE_HUONG_LUONG",
        "CONG_DIEU_CHINH", "CONG_HUONG_LUONG", "GIO_TANG_CA", "GIO_LAM_DEM"
    ], StringComparer.Ordinal);

    public static PayrollAttendanceInput Official(AttendanceClosingPeriod period, AttendanceClosingVersion version,
        AttendanceClosingResult result, ApprovalInstance approval, bool hasPendingRefresh)
    {
        if (period.Status != AttendanceClosingStatus.Closed || period.SourceChanged || hasPendingRefresh ||
            period.OfficialVersion != version.Number || period.LatestVersion != version.Number ||
            version.Status != AttendanceClosingStatus.Closed || version.PeriodId != period.Id ||
            result.PeriodId != period.Id || result.VersionId != version.Id ||
            approval.AttendanceClosingVersionId != version.Id || approval.RequestTypeCode != ApprovalRequestTypes.AttendanceClosing ||
            approval.Status != ApprovalInstanceStatus.Approved || approval.BranchId != period.BranchId ||
            approval.TotalSteps != 2 || approval.Steps.Count != 2 ||
            !approval.Steps.Any(s => s.StepOrder == 1 && s.Status == ApprovalStepStatus.Approved && !string.IsNullOrEmpty(s.ProcessedByUserId)) ||
            !approval.Steps.Any(s => s.StepOrder == 2 && s.Status == ApprovalStepStatus.Approved && !string.IsNullOrEmpty(s.ProcessedByUserId)))
            throw new PayrollFormulaException("Chốt công chưa hợp lệ, chưa duyệt đủ hai cấp hoặc cần cập nhật nguồn.");
        if (approval.Steps.Single(s => s.StepOrder == 1).ProcessedByUserId == approval.Steps.Single(s => s.StepOrder == 2).ProcessedByUserId)
            throw new PayrollFormulaException("Hai cấp duyệt Chốt công phải độc lập.");
        var issues = AttendanceClosingProjection.Read<AttendanceClosingIssue[]>(result.IssuesJson);
        if (issues.Any(i => i.Blocking)) throw new PayrollFormulaException("Snapshot Chốt công còn lỗi bắt buộc.");
        var summary = AttendanceClosingProjection.Read<AttendanceClosingSummary>(result.SummaryJson);
        var days = summary.Days;
        if (period.Month.Day != 1 || days.Count == 0 || days.Select(d => d.Day).Distinct().Count() != days.Count ||
            days.Any(d => d.Day < period.Month || d.Day >= period.Month.AddMonths(1) || !d.Total.HasValue || !d.Actual.HasValue || d.Total < 0 || d.Actual < 0))
            throw new PayrollFormulaException("Dữ liệu ngày trong snapshot Chốt công thiếu hoặc không hợp lệ.");
        return new(period.Id, version.Id, version.Number, result.EmployeeId, new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            ["CONG_KE_HOACH"] = summary.Planned, ["CONG_THUC_TE"] = summary.Actual,
            ["CONG_PHEP_HUONG_LUONG"] = summary.PaidLeave, ["CONG_LE_HUONG_LUONG"] = summary.Holiday,
            ["CONG_DIEU_CHINH"] = summary.Adjustment, ["CONG_HUONG_LUONG"] = summary.Total,
            ["GIO_TANG_CA"] = summary.OvertimeHours, ["GIO_LAM_DEM"] = summary.NightHours
        });
    }
}
