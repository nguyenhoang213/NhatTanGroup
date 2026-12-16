using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyScheduleController(ApplicationDbContext db, PermissionService permissions) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date, string? view, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var employeeId = await PersonalSpaceAccess.EmployeeIdAsync(db, User, cancellationToken);
        if (!employeeId.HasValue)
            return Forbid();

        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);
        var anchor = date ?? today;
        if (!ModelState.IsValid || anchor.Year is < 1901 or > 9997)
            return BadRequest("Ngày xem lịch không hợp lệ.");

        var month = view == "month";
        var start = month ? new DateOnly(anchor.Year, anchor.Month, 1) : anchor.AddDays(-(((int)anchor.DayOfWeek + 6) % 7));
        var end = month ? start.AddMonths(1).AddDays(-1) : start.AddDays(6);
        var query = db.WorkSchedules.AsNoTracking().Include(s => s.Branch).Where(s => s.EmployeeId == employeeId &&
            (s.Status == WorkScheduleStatus.Published || s.Status == WorkScheduleStatus.Locked));
        var lookback = start.AddDays(-6);
        var rows = await query.Where(s => s.WorkDate <= end &&
            (s.WorkDate >= lookback || !s.IsDayOff && s.Configuration!.Contains(WorkScheduleRules.DispatchJson)))
            .OrderBy(s => s.WorkDate).ThenBy(s => s.Id).ToListAsync(cancellationToken);
        rows.RemoveAll(s => s.WorkDate < lookback && !WorkScheduleRules.Intersects(s, start, end));
        var recent = today.AddDays(-6);
        var currentCandidates = await query.Where(s => s.WorkDate <= today &&
            (s.WorkDate >= recent || !s.IsDayOff && s.Configuration!.Contains(WorkScheduleRules.DispatchJson)))
            .OrderBy(s => s.WorkDate).ThenBy(s => s.Id).ToListAsync(cancellationToken);
        var current = currentCandidates.Where(s => WorkScheduleRules.OccursOn(s, today)).ToList();
        var upcoming = await query.Where(s => s.WorkDate > today && !s.IsDayOff)
            .OrderBy(s => s.WorkDate).ThenBy(s => s.Id).Take(8).ToListAsync(cancellationToken);

        ViewBag.Holidays = await CompanyHolidayCalendar.ActiveInRange(db, start, end)
            .OrderBy(item => item.StartsOn).ThenBy(item => item.Name).ToListAsync(cancellationToken);
        var coverageStart = start < today ? start : today;
        var coverageEnd = end > today ? end : today;
        var to = coverageEnd.AddDays(1).ToDateTime(TimeOnly.MinValue);
        foreach (var row in rows.Concat(current).Concat(upcoming).DistinctBy(row => row.Id))
        {
            if (row.WorkDate < coverageStart) coverageStart = row.WorkDate;
            var rowEnd = LeaveScheduleCalendar.EndOfSchedule(row);
            if (rowEnd > to) to = rowEnd;
        }
        var from = coverageStart.ToDateTime(TimeOnly.MinValue);
        var approvedLeaves = await WorkRequestRules.ApprovedLeave(db, employeeId.Value, from, to)
            .OrderBy(row => row.StartsAt).ThenBy(row => row.Id)
            .Select(row => new LeaveScheduleCalendar.Entry(row.Id, row.EmployeeId, row.StartsAt, row.EndsAt, row.LeaveTypeName))
            .ToListAsync(cancellationToken);
        var leaves = approvedLeaves.SelectMany(entry => LeaveScheduleCalendar.Days(entry, start, end)).ToList();
        var extraDates = upcoming.Select(row => row.WorkDate).Append(today).Distinct()
            .Where(day => day < start || day > end);
        foreach (var day in extraDates)
            leaves.AddRange(approvedLeaves.SelectMany(entry => LeaveScheduleCalendar.Days(entry, day, day)));

        var effective = rows.Concat(current).Concat(upcoming).DistinctBy(row => row.Id)
            .ToDictionary(row => row.Id, row => LeaveScheduleCalendar.WithLeaveApplied(row, approvedLeaves));
        List<WorkSchedule> Display(IEnumerable<WorkSchedule> source) =>
            source.Select(row => effective[row.Id]).OfType<WorkSchedule>().ToList();
        var overtimeRequests = db.WorkRequests.AsNoTracking().Where(row => row.EmployeeId == employeeId);
        async Task<List<LeaveScheduleCalendar.DayEntry>> LoadOvertime(DateOnly first, DateOnly last)
        {
            var approved = await OvertimeScheduleCalendar.Approved(overtimeRequests, first, last).ToListAsync(cancellationToken);
            return approved.SelectMany(entry => OvertimeScheduleCalendar.Days(entry, first, last)).ToList();
        }
        var overtime = await LoadOvertime(start, end);
        if (today < start || today > end) overtime.AddRange(await LoadOvertime(today, today));
        var tasks = await PersonalScheduleTasks.Load(db, permissions, userId!, employeeId.Value, anchor, cancellationToken);
        var calendarTasks = await PersonalScheduleTasks.LoadCalendar(db, permissions, userId!, employeeId.Value, start, end, today, cancellationToken);
        var statusIds = calendarTasks.Values.SelectMany(items => items).Select(task => task.CustomStatusId).OfType<int>().Distinct().ToArray();
        ViewBag.FilterStatuses = await db.WorkWorkspaceStatuses.AsNoTracking().Where(status => statusIds.Contains(status.Id)).ToListAsync(cancellationToken);
        return View(new PersonalSchedule(start, end, today, anchor, month, Display(rows), Display(current), Display(upcoming))
        { Leaves = leaves, Overtime = overtime, Tasks = tasks, CalendarTasks = calendarTasks });
    }

    public sealed record PersonalSchedule(DateOnly Start, DateOnly End, DateOnly Today, DateOnly Selected, bool Month,
        List<WorkSchedule> Rows, List<WorkSchedule> Current, List<WorkSchedule> Upcoming)
    {
        public IReadOnlyList<LeaveScheduleCalendar.DayEntry> Leaves { get; init; } = [];
        public IReadOnlyList<LeaveScheduleCalendar.DayEntry> Overtime { get; init; } = [];
        public PersonalScheduleTaskDay? Tasks { get; init; }
        public IReadOnlyDictionary<DateOnly, IReadOnlyList<PersonalScheduleTaskPreview>> CalendarTasks { get; init; } = new Dictionary<DateOnly, IReadOnlyList<PersonalScheduleTaskPreview>>();
    }
}
