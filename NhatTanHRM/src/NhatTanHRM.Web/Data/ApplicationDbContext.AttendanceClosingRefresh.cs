using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    private Employee[] AttendanceNewEmployees() => ChangeTracker.Entries<Employee>().Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToArray();
    private Task QueueNewAttendanceEmployeesAsync(Employee[] employees, CancellationToken ct) => QueueAttendanceDirtyAsync(
        employees.Select(e => new AttendanceDirtyRange(e.EmployeeID, e.StartDate.HasValue ? DateOnly.FromDateTime(e.StartDate.Value) : new(1901, 1, 1), new(9997, 12, 31))), ct);
    private static DateOnly AttendanceShiftDay(DateOnly day, int days) => DateOnly.FromDayNumber(Math.Clamp(day.DayNumber + days, DateOnly.MinValue.DayNumber, DateOnly.MaxValue.DayNumber));
    private string? AttendanceDirtyPayload()
    {
        var changes = new List<AttendanceDirtyRange>();
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            foreach (var values in entry.State == EntityState.Added ? new[] { entry.CurrentValues } : new[] { entry.CurrentValues, entry.OriginalValues })
            {
                switch (entry.Entity)
                {
                    case WorkSchedule:
                        changes.Add(new(values.GetValue<int>("EmployeeId"), AttendanceShiftDay(values.GetValue<DateOnly>("WorkDate"), -6), AttendanceShiftDay(values.GetValue<DateOnly>("WorkDate"), 6)));
                        break;
                    case WorkRequest:
                        changes.Add(new(values.GetValue<int>("EmployeeId"), AttendanceShiftDay(DateOnly.FromDateTime(values.GetValue<DateTime>("StartsAt")), -6), AttendanceShiftDay(DateOnly.FromDateTime(values.GetValue<DateTime>("EndsAt")), 6)));
                        break;
                    case AttendanceEvent when values.GetValue<int?>("EmployeeId") is { } employee && values.GetValue<DateTimeOffset?>("OccurredAt") is { } instant:
                        var day = DateOnly.FromDateTime(instant.ToOffset(TimeSpan.FromHours(7)).DateTime);
                        changes.Add(new(employee, AttendanceShiftDay(day, -6), AttendanceShiftDay(day, 6)));
                        break;
                    case Employee employee when entry.State != EntityState.Added && entry.Properties.Any(p => p.IsModified && p.Metadata.Name is "BranchID" or "StartDate" or "isActive" or "DepartmentID"):
                        changes.Add(new(employee.EmployeeID, new(1901, 1, 1), new(9997, 12, 31)));
                        break;
                    case Department when entry.State != EntityState.Added && entry.Properties.Any(p => p.IsModified && p.Metadata.Name == "DepartmentName"):
                        changes.Add(new(0, new(1901, 1, 1), new(9997, 12, 31)));
                        break;
                    case CompanyHoliday:
                        changes.Add(new(0, AttendanceShiftDay(values.GetValue<DateOnly>("StartsOn"), -6), AttendanceShiftDay(values.GetValue<DateOnly>("EndsOn"), 6)));
                        break;
                    case EmployeeContract:
                        changes.Add(new(values.GetValue<int>("EmployeeID"), AttendanceShiftDay(DateOnly.FromDateTime(values.GetValue<DateTime>("StartDate")), -6),
                            values.GetValue<DateTime?>("EndDate") is { } end ? AttendanceShiftDay(DateOnly.FromDateTime(end), 6) : new DateOnly(9997, 12, 31)));
                        break;
                }
            }
        }
        return changes.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(changes.GroupBy(c => c.EmployeeId)
            .Select(g => new AttendanceDirtyRange(g.Key, g.Min(c => c.From), g.Max(c => c.Until))));
    }
    public sealed record AttendanceDirtyRange(int EmployeeId, DateOnly From, DateOnly Until);
    public Task QueueAttendanceDirtyAsync(IEnumerable<AttendanceDirtyRange> changes, CancellationToken ct) =>
        QueueAttendancePayloadAsync(System.Text.Json.JsonSerializer.Serialize(changes), ct);

    private Task QueueAttendancePayloadAsync(string payload, CancellationToken ct) => Database.ExecuteSqlInterpolatedAsync($"""
        DECLARE @now datetimeoffset=SYSUTCDATETIME();
        SELECT DISTINCT p.Id AS PeriodId, NULLIF(j.EmployeeId,0) AS EmployeeId INTO #AttendanceDirty
        FROM OPENJSON({payload}) WITH (EmployeeId int '$.EmployeeId', [From] date '$.From', Until date '$.Until') j
        JOIN AttendanceClosingPeriods p ON 1=1
        LEFT JOIN AttendanceClosingResults bounds ON bounds.PeriodId=p.Id AND bounds.VersionId IS NULL AND bounds.EmployeeId=j.EmployeeId
        WHERE DATEDIFF(day,CONVERT(date,'00010101'),p.[Month])<=DATEDIFF(day,CONVERT(date,'00010101'),j.Until)+COALESCE(TRY_CONVERT(int,JSON_VALUE(bounds.SummaryJson,'$.beforeWindowDays')),0)
        AND DATEDIFF(day,CONVERT(date,'00010101'),DATEADD(month,1,p.[Month]))>DATEDIFF(day,CONVERT(date,'00010101'),j.[From])-COALESCE(TRY_CONVERT(int,JSON_VALUE(bounds.SummaryJson,'$.afterWindowDays')),0)
        AND (j.EmployeeId=0 OR bounds.Id IS NOT NULL
        OR EXISTS(SELECT 1 FROM Employees e WHERE e.EmployeeID=j.EmployeeId AND e.BranchID=p.BranchId)
        OR EXISTS(SELECT 1 FROM WorkSchedules s WHERE s.EmployeeId=j.EmployeeId AND s.BranchId=p.BranchId AND s.WorkDate>=p.[Month] AND s.WorkDate<DATEADD(month,1,p.[Month])));
        UPDATE q SET RequestedAt=@now, CompletedAt=NULL, Error=NULL, Attempts=0
        FROM AttendanceClosingRefreshes q JOIN #AttendanceDirty d ON d.PeriodId=q.PeriodId AND (d.EmployeeId=q.EmployeeId OR d.EmployeeId IS NULL AND q.EmployeeId IS NULL);
        INSERT AttendanceClosingRefreshes(PeriodId,EmployeeId,RequestedAt,Attempts)
        SELECT d.PeriodId,d.EmployeeId,@now,0 FROM #AttendanceDirty d
        WHERE NOT EXISTS(SELECT 1 FROM AttendanceClosingRefreshes q WITH(UPDLOCK,HOLDLOCK) WHERE q.PeriodId=d.PeriodId AND (q.EmployeeId=d.EmployeeId OR q.EmployeeId IS NULL AND d.EmployeeId IS NULL));
        DROP TABLE #AttendanceDirty;
        """, ct);
}
