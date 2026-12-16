using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public sealed class EmployeeSeparationService(ApplicationDbContext db, PermissionService permissions)
{
    private async Task<Employee> AuthorizedReturnTarget(string actorId, int id, CancellationToken ct)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(row => row.EmployeeID == id, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy nhân viên.");
        var resource = new PermissionResource(employee.EmployeeID, employee.BranchID, employee.DepartmentID);
        if (!await permissions.AllowsAsync(actorId, "Employees.View", resource, ct) ||
            !await permissions.AllowsAsync(actorId, "Employees.Edit", resource, ct) ||
            !await permissions.CanConfigureAuthorizationV2Async(actorId, ct) && await RequestApprovalAccess.IsProtectedEmployee(db, id))
            throw new UnauthorizedAccessException();
        return employee;
    }

    public async Task<EmployeeReturnToWorkForm> PrepareReturnAsync(string actorId, int id, CancellationToken ct)
    {
        var employee = await AuthorizedReturnTarget(actorId, id, ct);
        if (employee.isActive) throw new RequestRuleException("Nhân viên đang ở trạng thái Đang làm việc.");
        return new() { Id = id, Employee = employee, RowVersion = Convert.ToBase64String(employee.EmploymentStageVersion) };
    }

    public async Task ReturnToWorkAsync(string actorId, EmployeeReturnToWorkForm form, CancellationToken ct)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            var employee = await AuthorizedReturnTarget(actorId, form.Id, ct);
            if (employee.isActive) throw new RequestRuleException("Nhân viên đã quay lại làm việc. Hãy tải lại danh sách.");
            if (string.IsNullOrWhiteSpace(form.RowVersion)) throw new RequestRuleException("Thiếu phiên bản hồ sơ. Hãy tải lại trang.");
            byte[] version;
            try { version = Convert.FromBase64String(form.RowVersion); }
            catch (FormatException) { throw new RequestRuleException("Phiên bản hồ sơ không hợp lệ. Hãy tải lại trang."); }
            if (!version.AsSpan().SequenceEqual(employee.EmploymentStageVersion)) throw new DbUpdateConcurrencyException();
            if (form.Reason?.Length > 500) throw new RequestRuleException("Ghi chú không được vượt quá 500 ký tự.");
            db.Entry(employee).Property(row => row.EmploymentStageVersion).OriginalValue = version;
            employee.isActive = true;
            db.AuditLogs.Add(new AuditLog { EmployeeID = employee.EmployeeID, UserID = actorId,
                EntityName = nameof(Employee), EntityID = employee.EmployeeID.ToString(), Action = "ReturnToWork",
                OldValues = JsonSerializer.Serialize(new { isActive = false }), NewValues = JsonSerializer.Serialize(new { isActive = true }),
                Description = "Xác nhận nhân viên quay lại làm việc. " + form.Reason?.Trim() });
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<(Employee Employee, ApplicationUser? Account)> AuthorizedTarget(string actorId, int id, CancellationToken ct)
    {
        var employee = await db.Employees.SingleOrDefaultAsync(row => row.EmployeeID == id, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy nhân viên.");
        var resource = new PermissionResource(employee.EmployeeID, employee.BranchID, employee.DepartmentID);
        if (!await permissions.AllowsAsync(actorId, "Employees.View", resource, ct) ||
            !await permissions.AllowsAsync(actorId, "Employees.Edit", resource, ct)) throw new UnauthorizedAccessException();
        var account = await db.Users.SingleOrDefaultAsync(user => user.EmployeeID == id, ct);
        if (account is not null)
        {
            if (account.Id == actorId) throw new RequestRuleException("Bạn không thể tự ngừng hoạt động tài khoản đang đăng nhập.");
            if (await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
                where membership.UserId == account.Id && role.NormalizedName == "SUPERADMIN" select membership).AnyAsync(ct))
                throw new RequestRuleException("Không thể cho nghỉ việc nhân viên đang liên kết với tài khoản SuperAdmin cố định.");
            if (!await permissions.AllowsAsync(actorId, "Accounts.Edit", resource, ct)) throw new UnauthorizedAccessException();
        }
        if (!await permissions.CanConfigureAuthorizationV2Async(actorId, ct) && await RequestApprovalAccess.IsProtectedEmployee(db, id))
            throw new UnauthorizedAccessException();
        return (employee, account);
    }

    public async Task<EmployeeResignationForm> PrepareAsync(string actorId, int id, CancellationToken ct)
    {
        var (employee, account) = await AuthorizedTarget(actorId, id, ct);
        if (!employee.isActive) throw new RequestRuleException("Nhân viên đã ở trạng thái Đã nghỉ việc.");
        return new() { Id = id, Employee = employee, RowVersion = Convert.ToBase64String(employee.EmploymentStageVersion),
            AccountId = account?.Id, AccountVersion = account?.ConcurrencyStamp, AccountName = account?.UserName };
    }

    public async Task ResignAsync(string actorId, EmployeeResignationForm form, CancellationToken ct)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            var (employee, account) = await AuthorizedTarget(actorId, form.Id, ct);
            if (!employee.isActive) throw new RequestRuleException("Nhân viên đã ở trạng thái Đã nghỉ việc. Hãy tải lại danh sách.");
            byte[] version;
            if (string.IsNullOrWhiteSpace(form.RowVersion)) throw new RequestRuleException("Thiếu phiên bản hồ sơ. Hãy tải lại trang.");
            try { version = Convert.FromBase64String(form.RowVersion); }
            catch (FormatException) { throw new RequestRuleException("Phiên bản hồ sơ không hợp lệ. Hãy tải lại trang."); }
            if (!version.AsSpan().SequenceEqual(employee.EmploymentStageVersion) ||
                (form.AccountId ?? "") != (account?.Id ?? "") || (form.AccountVersion ?? "") != (account?.ConcurrencyStamp ?? ""))
                throw new DbUpdateConcurrencyException("Hồ sơ hoặc tài khoản liên kết vừa thay đổi. Hãy tải lại trước khi xác nhận.");
            if (form.Reason?.Length > 500) throw new RequestRuleException("Ghi chú không được vượt quá 500 ký tự.");
            db.Entry(employee).Property(row => row.EmploymentStageVersion).OriginalValue = version;
            employee.isActive = false;
            if (account is not null)
            {
                var before = new { account.isActive };
                account.isActive = false;
                account.SecurityStamp = Guid.NewGuid().ToString();
                account.ConcurrencyStamp = Guid.NewGuid().ToString();
                db.AuditLogs.Add(new AuditLog { EmployeeID = employee.EmployeeID, UserID = actorId,
                    EntityName = nameof(ApplicationUser), EntityID = account.Id, Action = "Deactivate",
                    OldValues = JsonSerializer.Serialize(before), NewValues = JsonSerializer.Serialize(new { account.isActive }),
                    Description = "Ngừng hoạt động tài khoản khi nhân viên nghỉ việc. " + form.Reason?.Trim() });
            }
            db.AuditLogs.Add(new AuditLog { EmployeeID = employee.EmployeeID, UserID = actorId,
                EntityName = nameof(Employee), EntityID = employee.EmployeeID.ToString(), Action = "Resign",
                OldValues = JsonSerializer.Serialize(new { isActive = true }), NewValues = JsonSerializer.Serialize(new { isActive = false }),
                Description = "Xác nhận nhân viên nghỉ việc. " + form.Reason?.Trim() });
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch
        {
            if (transaction is not null) await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            throw;
        }
    }
}
