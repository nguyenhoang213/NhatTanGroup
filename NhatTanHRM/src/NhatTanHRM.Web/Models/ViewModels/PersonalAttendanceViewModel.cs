using NhatTanHRM.Models;

namespace NhatTanHRM.Models.ViewModels;

public sealed record PersonalAttendanceViewModel(
    DateOnly Month,
    IReadOnlyDictionary<DateOnly, IReadOnlyList<WorkSchedule>> Schedules,
    IReadOnlyDictionary<DateOnly, IReadOnlyList<DateTimeOffset>> Punches,
    IReadOnlyDictionary<DateOnly, IReadOnlyList<string>> Leaves,
    IReadOnlyDictionary<DateOnly, IReadOnlyList<string>> Overtime,
    IReadOnlyDictionary<DateOnly, IReadOnlyList<NhatTanHRM.Services.PersonalShiftResult>> Shifts)
{
    public IReadOnlyCollection<DateOnly> HolidayCalendarDates { get; init; } = new HashSet<DateOnly>();
    public IReadOnlyList<AttendancePunchEvidence> PunchEvidence { get; init; } = [];
    public IReadOnlyDictionary<DateOnly, decimal> UnscheduledHolidayCredits { get; init; } = new Dictionary<DateOnly, decimal>();
    public IReadOnlyList<NhatTanHRM.Services.AttendanceRequestEvidence> OvertimeEvidence { get; init; } = [];
}

public sealed record AttendancePunchEvidence(long Id, DateTimeOffset OccurredAt, int DeviceId, int BranchId, int EmployeeId = 0);

public sealed record PersonalAttendanceDayViewModel(
    DateOnly Day, PersonalAttendanceViewModel Report, bool AllowCreateExplanation);
