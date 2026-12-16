using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

[Authorize]

public sealed class PersonalAttendanceController(ApplicationDbContext db, PersonalAttendanceReport report) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? year, int? month, CancellationToken ct)
    {
        var employeeId = await db.Users.AsNoTracking()
            .Where(user => user.Id == User.FindFirstValue(ClaimTypes.NameIdentifier))
            .Select(user => user.EmployeeID).SingleOrDefaultAsync(ct);
        if (employeeId is null) return Forbid();
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        var selectedYear = year ?? today.Year;
        var selectedMonth = month ?? today.Month;
        if (selectedYear is < 1901 or > 9997 || selectedMonth is < 1 or > 12) return BadRequest();
        var model = await report.BuildAsync(employeeId.Value, new DateOnly(selectedYear, selectedMonth, 1), ct);
        return Request.Headers["X-Attendance-Refresh"] == "1" ? PartialView("Index", model) : View(model);
    }
}
