namespace NhatTanHRM.Models.ViewModels;

public sealed record DashboardViewModel(
    string Name, DateTime Now, DashboardManagement? Management, DashboardPersonal? Personal,
    bool HasPersonalRole, NotificationHeader? Notifications)
{
    public DateOnly Today => DateOnly.FromDateTime(Now);
    public string Greeting => Now.Hour < 12 ? "Chào buổi sáng" :
        Now.Hour < 18 ? "Chào buổi chiều" : "Chào buổi tối";
}

public sealed record DashboardBranch(int Id, string Name);
public sealed record DashboardBar(string Label, int Count);
public sealed record DashboardActivity(string Label, DateTime AtUtc);

public sealed record DashboardManagement(
    bool CanApprove, int? BranchId, IReadOnlyList<DashboardBranch> Branches,
    int Employees, int ActiveEmployees, int BranchCount, int DepartmentCount,
    int ActiveContracts, int ExpiringContracts, int ExpiredContracts, int PendingRequests, int Unscheduled,
    IReadOnlyList<DashboardBar> ByBranch, IReadOnlyList<DashboardBar> ByDepartment,
    IReadOnlyList<DashboardBar> ByContract, IReadOnlyList<DashboardActivity> Activity);

public sealed record DashboardPersonal(
    string? Branch, string? Position, IReadOnlyList<DashboardDay> Week,
    IReadOnlyList<DashboardShift> Upcoming, IReadOnlyList<DashboardRequest> Requests);

public sealed record DashboardDay(DateOnly Date, IReadOnlyList<DashboardShift> Shifts)
{
    public string Status => Shifts.Any(s => s.Configuration is not null) ? "Có ca" :
        Shifts.Count > 0 ? "Ngày nghỉ" : "Chưa xếp";
}

public sealed record DashboardShift(DateOnly StartDate, string Branch, ShiftConfiguration? Configuration);
public sealed record DashboardRequest(long Id, DateTime SentAt, string Status,
    string Title="Thay đổi hồ sơ", string Controller="MyProfile", string Action="RequestDetails",
    int? BranchId=null, int? Year=null, int? Month=null);
