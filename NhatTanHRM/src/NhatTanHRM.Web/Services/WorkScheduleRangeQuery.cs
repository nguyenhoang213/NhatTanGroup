using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class WorkScheduleRangeQuery
{
    public static IQueryable<WorkSchedule> InRange(ApplicationDbContext db, IQueryable<WorkSchedule> source, DateOnly start, DateOnly end)
    {
        var from = start.ToDateTime(TimeOnly.MinValue);
        var until = end.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var lookback = start.AddDays(-6);
        // Configuration is stored as JSON, including dispatches longer than six days.
        // This composable ID subquery only narrows source; EF still applies every global
        // scope filter and caller's employee/branch predicates to the outer query.
        var intersecting = db.Database.SqlQuery<long>($"""
            SELECT s.[Id] AS [Value]
            FROM [WorkSchedules] AS s
            WHERE s.[IsDayOff] = 0 AND s.[WorkDate] < {from}
              AND EXISTS (
                SELECT 1 FROM OPENJSON(CASE WHEN ISJSON(s.[Configuration]) = 1 THEN s.[Configuration] ELSE N'[]' END, '$.periods')
                WITH ([StartDay] int '$.startDay', [EndDay] int '$.endDay', [Starts] varchar(5) '$.start', [Ends] varchar(5) '$.end') p
                WHERE CAST(DATEDIFF(day, {from}, s.[WorkDate]) AS bigint) * 1440 + CAST(COALESCE(p.[EndDay], 0) AS bigint) * 1440
                        + DATEDIFF(minute, CAST('00:00' AS time), TRY_CONVERT(time, p.[Ends])) > 0
                  AND CAST(DATEDIFF(day, {until}, s.[WorkDate]) AS bigint) * 1440 + CAST(COALESCE(p.[StartDay], 0) AS bigint) * 1440
                        + DATEDIFF(minute, CAST('00:00' AS time), TRY_CONVERT(time, p.[Starts])) < 0
              )
            """);
        return source.Where(s => s.WorkDate <= end &&
            (s.WorkDate >= lookback || !s.IsDayOff && s.Configuration != null && s.Configuration.Contains(WorkScheduleRules.DispatchJson)) &&
            (s.WorkDate >= start || intersecting.Contains(s.Id)));
    }
}
