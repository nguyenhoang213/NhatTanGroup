namespace NhatTanHRM.Services;

public sealed record AttendanceMetrics(int LateDays, int LateArrivalMinutes, int LateDepartureMinutes)
{
    public static AttendanceMetrics FromShifts(IEnumerable<PersonalShiftResult> shifts, DateOnly start, DateOnly end)
    {
        var month = shifts.Where(shift => shift.WorkDate >= start && shift.WorkDate < end).ToArray();
        return new AttendanceMetrics(
            month.Where(shift => shift.HasLateViolation).Select(shift => shift.WorkDate).Distinct().Count(),
            month.Sum(shift => shift.LateMinutes ?? 0),
            month.Sum(shift => shift.LateDepartureMinutes ?? 0));
    }
}
