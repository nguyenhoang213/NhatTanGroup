namespace NhatTanHRM.Services;

public enum AttendanceExplanationAction { None, MakeUpPunch, Explain }

public static class AttendanceExplanationActions
{
    public static AttendanceExplanationAction For(PersonalPeriodResult period)
    {
        if (period.IsFullyExcused) return AttendanceExplanationAction.None;
        if (period.HasMissingPunch) return AttendanceExplanationAction.MakeUpPunch;
        return period.HasLateViolation || period.HasEarlyViolation
            ? AttendanceExplanationAction.Explain
            : AttendanceExplanationAction.None;
    }
}
