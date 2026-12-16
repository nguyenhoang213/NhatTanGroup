namespace NhatTanHRM.Models.ViewModels;

public sealed record ManagedAttendanceEmployee(int Id, string Code, string Name, string Branch,
    int PunchCount, int ScheduledShiftCount, int LateDays, int LateArrivalMinutes, int LateDepartureMinutes)
{
    public bool CanViewBiometrics { get; init; }
    public IReadOnlyList<ManagedAttendanceDeviceId> DeviceIds { get; init; } = [];
}

public sealed record ManagedAttendanceDeviceId(string Code, string Devices, int DeviceCount, bool Verified);

public sealed record ManagedAttendanceBranch(int Id, string Name);

public sealed record ManagedAttendanceViewModel(DateOnly Month, string? Keyword, int? BranchId,
    IReadOnlyList<ManagedAttendanceBranch> Branches, IReadOnlyList<ManagedAttendanceEmployee> Employees,
    int Page, int TotalCount, bool CanViewAll)
{
    public const int PageSize = 30;
    public int PageCount => (TotalCount + PageSize - 1) / PageSize;
}
