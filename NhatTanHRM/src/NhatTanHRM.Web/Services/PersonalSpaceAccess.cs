using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;

namespace NhatTanHRM.Services;

public static class PersonalSpaceAccess
{
    public static async Task<int?> EmployeeIdAsync(ApplicationDbContext db, ClaimsPrincipal principal,
        CancellationToken ct)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return null;
        return await db.Users.AsNoTracking().Where(user => user.Id == userId && user.isActive &&
                (user.LockoutEnd == null || user.LockoutEnd <= DateTimeOffset.UtcNow) &&
                user.Employee != null && user.Employee.isActive)
            .Select(user => user.EmployeeID).SingleOrDefaultAsync(ct);
    }

    public static async Task<bool> ActiveAccountAsync(ApplicationDbContext db, ClaimsPrincipal principal,
        CancellationToken ct)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return userId is not null && await db.Users.AsNoTracking().AnyAsync(user => user.Id == userId &&
            user.isActive && (user.LockoutEnd == null || user.LockoutEnd <= DateTimeOffset.UtcNow), ct);
    }

}
