using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

// Called within the existing business transaction. No mass reconciliation or startup writes.
public sealed class EmployeeAccountEmailService(ApplicationDbContext db, UserManager<ApplicationUser> users,
    AuthorizationEngineV2 authorization, IHttpContextAccessor http)
{
    private ApplicationUser? updatedSelf;
    public static string? Clean(string? email) => string.IsNullOrWhiteSpace(email) ? null : email.Trim();

    public async Task<string?> ValidateAccountAsync(int? employeeId, string? email, string? userId, CancellationToken ct = default)
    {
        var value = Clean(email); var normalized = users.NormalizeEmail(value);
        if (value?.Length > (employeeId.HasValue ? 100 : 256)) return employeeId.HasValue
            ? "Email liên kết hồ sơ nhân viên không được vượt quá 100 ký tự." : "Email không được vượt quá 256 ký tự.";
        if (normalized is not null && await db.Users.AsNoTracking().AnyAsync(user => user.Id != userId && user.NormalizedEmail == normalized, ct))
            return "Email đã được sử dụng bởi tài khoản khác.";
        if (employeeId.HasValue && normalized is not null && await db.Employees.AsNoTracking()
            .AnyAsync(employee => employee.EmployeeID != employeeId && employee.Email != null && employee.Email.ToUpper() == normalized, ct))
            return "Email đã được sử dụng trong hồ sơ nhân viên khác.";
        return null;
    }

    public async Task<string?> ValidateEmployeeAsync(int employeeId, string? email, CancellationToken ct = default)
    {
        var account = await db.Users.SingleOrDefaultAsync(user => user.EmployeeID == employeeId, ct);
        if (account is null || string.Equals(Clean(account.Email), Clean(email), StringComparison.Ordinal)) return null;
        if (await users.IsInRoleAsync(account, "SuperAdmin") &&
            !await authorization.IsSuperAdminAsync(http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", ct))
            return "Email này không thể thay đổi qua hồ sơ nhân viên. Vui lòng liên hệ quản trị viên.";
        return await ValidateAccountAsync(employeeId, email, account.Id, ct);
    }

    public async Task SetFromAccountAsync(int? employeeId, string? email, CancellationToken ct = default)
    {
        if (!employeeId.HasValue) return;
        var employee = await db.Employees.SingleAsync(item => item.EmployeeID == employeeId, ct);
        employee.Email = Clean(email);
        // The caller's SaveChanges keeps the existing employee field audit.
    }

    public async Task<string?> SetFromEmployeeAsync(Employee employee, CancellationToken ct = default)
    {
        var error = await ValidateEmployeeAsync(employee.EmployeeID, employee.Email, ct);
        if (error is not null) return error;
        var account = await db.Users.SingleOrDefaultAsync(user => user.EmployeeID == employee.EmployeeID, ct);
        var email = Clean(employee.Email);
        employee.Email = email;
        if (account is null || string.Equals(Clean(account.Email), email, StringComparison.Ordinal)) return null;
        var before = account.Email;
        account.Email = email;
        var result = await users.UpdateAsync(account); // Uses Identity's configured email normalizer and concurrency stamp.
        if (!result.Succeeded) return "Không thể đồng bộ email tài khoản. Vui lòng tải lại và thử lại.";
        result = await users.UpdateSecurityStampAsync(account);
        if (!result.Succeeded) return "Tài khoản vừa thay đổi. Vui lòng tải lại và thử lại.";
        if (account.Id == http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)) updatedSelf = account;
        db.AuditLogs.Add(new AuditLog
        {
            UserID = http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), UserName = http.HttpContext?.User.Identity?.Name,
            EmployeeID = employee.EmployeeID, EntityName = "AspNetUsers", EntityID = account.Id, Action = "Update",
            OldValues = System.Text.Json.JsonSerializer.Serialize(new { Email = before }),
            NewValues = System.Text.Json.JsonSerializer.Serialize(new { Email = email }), Description = "Đồng bộ email từ hồ sơ nhân viên"
        });
        return null;
    }

    public async Task RefreshSelfAfterCommitAsync()
    {
        if (updatedSelf is not null && http.HttpContext?.RequestServices.GetService<SignInManager<ApplicationUser>>() is { } signIn)
            await signIn.RefreshSignInAsync(updatedSelf);
    }
}
