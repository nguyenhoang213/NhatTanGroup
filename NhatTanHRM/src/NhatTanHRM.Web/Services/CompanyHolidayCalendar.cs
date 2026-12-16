using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public static class CompanyHolidayCalendar
{
    public static IQueryable<CompanyHoliday> ActiveInRange(ApplicationDbContext db, DateOnly first, DateOnly last) =>
        db.CompanyHolidays.AsNoTracking().Where(row => row.IsActive && row.StartsOn <= last && row.EndsOn >= first);
}
