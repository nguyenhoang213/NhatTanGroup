
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using NhatTanHRM.Services;
using System.Security.Claims;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Controllers
{

    public partial class AccountManagementController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;
        private readonly EmployeeAccountEmailService emailSync;


        public AccountManagementController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext context, EmployeeAccountEmailService emailSync)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
            this.emailSync = emailSync;
        }

        // Danh sách tài khoản
        public async Task<IActionResult> Index(string? keyword = null, int page = 1, int pageSize = 25)
        {
            var query = _userManager.Users.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(keyword)) {
                var term = keyword.Trim();
                query = query.Where(u => (u.UserName ?? "").Contains(term) || (u.Email ?? "").Contains(term) ||
                    u.Employee != null && (u.Employee.LastName + " " + u.Employee.FirstName).Contains(term) ||
                    _context.UserRoles.Any(link => link.UserId == u.Id && _context.Roles.Any(r => r.Id == link.RoleId && (r.Name ?? "").Contains(term))));
            }
            var paging = await NhatTanHRM.Models.ViewModels.PageInfo.CreateAsync(query, page, pageSize, HttpContext.RequestAborted);
            ViewBag.Pagination = paging; ViewBag.Keyword = keyword;
            var users = await query.OrderBy(u => u.UserName).ThenBy(u => u.Id).Skip(paging.Offset).Take(paging.PageSize)
                .Select(user => new { user.Id, user.UserName, user.Email, user.isActive,
                    EmployeeName = user.Employee == null ? null : user.Employee.LastName + " " + user.Employee.FirstName })
                .ToListAsync(HttpContext.RequestAborted);
            var ids = users.Select(u => u.Id).ToArray();
            var roleLinks = await (from link in _context.UserRoles.AsNoTracking()
                join role in _context.Roles.AsNoTracking() on link.RoleId equals role.Id
                where ids.Contains(link.UserId)
                select new { link.UserId, role.Name }).ToListAsync(HttpContext.RequestAborted);
            var rolesByUser = roleLinks.ToLookup(link => link.UserId, link => link.Name);

            var result = new List<AccountViewModel>();

            foreach (var user in users)
            {
                result.Add(new AccountViewModel
                {
                    UserId = user.Id,
                    UserName = user.UserName ?? "",
                    Email = user.Email ?? "",
                    EmployeeName = user.EmployeeName ?? "Chưa liên kết",
                    Role = string.Join(", ", rolesByUser[user.Id].Where(name => name is not null)),
                    IsActive = user.isActive
                });
            }

            return View(result);
        }


        // Hiển thị trang tạo tài khoản
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new CreateAccountViewModel();
            await LoadCreateRoleOptions(model.Role);
            await LoadEmployees();
            return View(model);
        }

        // Xử lý tạo tài khoản
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateAccountViewModel model)
        {
            model.Email = EmployeeAccountEmailService.Clean(model.Email);
            if (await emailSync.ValidateAccountAsync(model.EmployeeID, model.Email, null, HttpContext.RequestAborted) is { } emailError)
                ModelState.AddModelError(nameof(model.Email), emailError);
            var canAssignRole = await CanAssignRole();
            if (!canAssignRole && !string.Equals(model.Role, "Employee", StringComparison.OrdinalIgnoreCase))
                return Forbid();
            if (!User.IsInRole("SuperAdmin") && await RequestApprovalAccess.IsProtectedEmployee(_context, model.EmployeeID))
                return Forbid();
            if (string.Equals(model.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError("Role", "Không được tạo tài khoản SuperAdmin qua chức năng này.");
            }

            // Quyền chức năng được quản lý tại trang phân quyền tài khoản.

            // Kiểm tra tên đăng nhập đã tồn tại
            if (await _userManager.FindByNameAsync(model.UserName) != null)
            {
                ModelState.AddModelError(
                    "UserName",
                    "Tên đăng nhập đã tồn tại.");
            }

            // Kiểm tra Email đã tồn tại
            if (!string.IsNullOrWhiteSpace(model.Email))
            {
                if (await _userManager.FindByEmailAsync(model.Email) != null)
                {
                    ModelState.AddModelError(
                        "Email",
                        "Email đã được sử dụng.");
                }
            }

            // Kiểm tra nhân viên
            var employee = await _context.Employees
                .FirstOrDefaultAsync(e => e.EmployeeID == model.EmployeeID);

            if (employee == null || !employee.isActive)
            {
                ModelState.AddModelError(
                    "EmployeeID",
                    "Nhân viên không tồn tại hoặc đã ngừng hoạt động.");
            }
            else
            {
                bool alreadyLinked = await _userManager.Users
                    .AnyAsync(u => u.EmployeeID == model.EmployeeID);

                if (alreadyLinked)
                {
                    ModelState.AddModelError(
                        "EmployeeID",
                        "Nhân viên này đã có tài khoản.");
                }
            }

            // Only active, non-SuperAdmin roles may be assigned through account creation.
            var requestedRole = string.IsNullOrWhiteSpace(model.Role) ? null : await _roleManager.FindByNameAsync(model.Role);
            if (requestedRole is null || requestedRole.NormalizedName == "SUPERADMIN" ||
                await _context.RoleMetadata.AnyAsync(item => item.RoleId == requestedRole.Id && !item.IsActive))
            {
                ModelState.AddModelError(
                    "Role",
                    "Vai trò không tồn tại hoặc đã ngừng sử dụng.");
            }
            else model.Role = requestedRole.Name!;

            if (!ModelState.IsValid)
            {
                await LoadCreateRoleOptions(model.Role);
                await LoadEmployees();
                return View(model);
            }

            // Tạo tài khoản
            var user = new ApplicationUser
            {
                UserName = model.UserName,
                Email = model.Email,
                EmailConfirmed = true,
                EmployeeID = model.EmployeeID,
                isActive = true,
                CreateAt = DateTime.Now
            };

            await using var v2Transaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            if (requestedRole is null || !await _context.Roles.AnyAsync(r => r.Id == requestedRole.Id && r.Name == model.Role && r.NormalizedName != "SUPERADMIN") ||
                await _context.RoleMetadata.AnyAsync(item => item.RoleId == requestedRole.Id && !item.IsActive))
            {
                ModelState.AddModelError("Role", "Vai trò đã thay đổi hoặc ngừng sử dụng. Vui lòng chọn lại.");
                await LoadEmployees();
                await LoadCreateRoleOptions(model.Role);
                return View(model);
            }
            var result = await _userManager.CreateAsync(
                user, model.Password);

            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                await LoadEmployees();
                await LoadCreateRoleOptions(model.Role);
                return View(model);
            }

            // Gán Role
            var roleResult = await _userManager.AddToRoleAsync(
                user, model.Role);

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);

                foreach (var error in roleResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        error.Description);
                }

                await LoadEmployees();
                await LoadCreateRoleOptions(model.Role);
                return View(model);
            }

            
                _context.AuthV2UserScopes.Add(new() { UserId = user.Id, Kind = NhatTanHRM.Models.AuthorizationV2.DataScopeV2.Self,
                    ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!, UpdatedAt = DateTimeOffset.UtcNow });
                await _context.SaveChangesAsync();
            
            await WritePermissionAudit(user.Id, "AccountCreated", "AspNetUsers", user.Id, null,
                new { user.UserName, user.Email, user.EmployeeID, Roles = new[] { model.Role }, user.isActive });
            await emailSync.SetFromAccountAsync(user.EmployeeID, user.Email, HttpContext.RequestAborted);
            await _context.SaveChangesAsync();
            await v2Transaction.CommitAsync();

            TempData["Success"] = "Tạo tài khoản thành công!";

            return this.RecordSaved(user.Id, RedirectToAction(nameof(Index)));
        }


        // =========================
        // SỬA TÀI KHOẢN
        // =========================

        // Hiển thị trang sửa
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var user = await _userManager.Users
                .Include(u => u.Employee)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null)
                return NotFound();

            if (await _userManager.IsInRoleAsync(user, "SuperAdmin")) return Forbid();

            // Admin không được sửa SuperAdmin
            if (User.IsInRole("Admin") &&
                (await _userManager.IsInRoleAsync(user, "SuperAdmin") ||
                    await RequestApprovalAccess.IsProtectedEmployee(_context, user.EmployeeID)))
            {
                return Forbid();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var model = new EditAccountViewModel
            {
                UserId = user.Id,
                UserName = user.UserName ?? "",
                Email = user.Email,
                EmployeeID = user.EmployeeID,
                EmployeeName = user.Employee != null
                    ? user.Employee.LastName + " " + user.Employee.FirstName
                    : "Chưa liên kết",
                Role = roles.FirstOrDefault() ?? "Employee",
                IsActive = user.isActive
            };
            await LoadEditEmployees(user.Id, user.EmployeeID);

            // Chỉ SuperAdmin mới được chọn vai trò SuperAdmin
            ViewBag.IsSuperAdmin = User.IsInRole("SuperAdmin");
            LoadRoleOptions(model.Role);

            return View(model);
        }


        // Xử lý sửa tài khoản
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditAccountViewModel model)
        {
            await using var accountTransaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            model.Email = EmployeeAccountEmailService.Clean(model.Email);
            if (await emailSync.ValidateAccountAsync(model.EmployeeID, model.Email, model.UserId, HttpContext.RequestAborted) is { } emailError)
                ModelState.AddModelError(nameof(model.Email), emailError);
            
                var target = await _userManager.FindByIdAsync(model.UserId);
                if (target is null) return NotFound();
                var assigned = await _userManager.GetRolesAsync(target);
                if (assigned.Count != 1) return Conflict("Tài khoản phải có đúng một vai trò trước khi sửa hồ sơ.");
                model.Role = assigned[0]; ModelState.Remove(nameof(model.Role));
            
            var user = await _userManager.Users
                .FirstOrDefaultAsync(u => u.Id == model.UserId);

            if (user == null)
                return NotFound();

            if (await _userManager.IsInRoleAsync(user, "SuperAdmin")) return Forbid();

            bool isSuperAdmin = User.IsInRole("SuperAdmin");

            // Admin không được sửa SuperAdmin
            if (!isSuperAdmin &&
                (await _userManager.IsInRoleAsync(user, "SuperAdmin") ||
                    await RequestApprovalAccess.IsProtectedEmployee(_context, user.EmployeeID) ||
                    await RequestApprovalAccess.IsProtectedEmployee(_context, model.EmployeeID)))
            {
                return Forbid();
            }

            // Không cho phép tự khóa tài khoản đang đăng nhập
            if (user.Id == _userManager.GetUserId(User) && !model.IsActive)
            {
                ModelState.AddModelError(
                    "IsActive",
                    "Bạn không thể tự khóa tài khoản đang sử dụng.");
            }

            // Kiểm tra quyền chọn SuperAdmin
            if (string.Equals(model.Role, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(
                    "Role",
                    "Bạn không có quyền gán vai trò SuperAdmin.");
            }

            var requestedRole = await _roleManager.FindByNameAsync(model.Role);
            if (requestedRole is null || requestedRole.NormalizedName == "SUPERADMIN" ||
                await _context.RoleMetadata.AnyAsync(item => item.RoleId == requestedRole.Id && !item.IsActive))
                ModelState.AddModelError("Role", "Vai trò không tồn tại hoặc đã ngừng sử dụng.");
            // Chức năng được cấp tại trang phân quyền tài khoản; không xử lý module claims ở form này.

            // Kiểm tra tên đăng nhập trùng
            var existingUser = await _userManager.FindByNameAsync(model.UserName);

            if (existingUser != null && existingUser.Id != user.Id)
            {
                ModelState.AddModelError(
                    "UserName",
                    "Tên đăng nhập đã được sử dụng.");
            }

            // Kiểm tra Email trùng nếu có nhập
            string? normalizedEmail = string.IsNullOrWhiteSpace(model.Email)
                ? null
                : model.Email.Trim();

            if (normalizedEmail != null)
            {
                var existingEmail = await _userManager.FindByEmailAsync(normalizedEmail);

                if (existingEmail != null && existingEmail.Id != user.Id)
                {
                    ModelState.AddModelError(
                        "Email",
                        "Email đã được sử dụng.");
                }
            }

            // Kiểm tra nhân viên liên kết
            if (model.EmployeeID.HasValue)
            {
                var employee = await _context.Employees
                    .FirstOrDefaultAsync(e => e.EmployeeID == model.EmployeeID.Value);

                if (employee == null)
                {
                    ModelState.AddModelError(
                        "EmployeeID",
                        "Nhân viên không tồn tại.");
                }
                else if (!employee.isActive && user.EmployeeID != employee.EmployeeID)
                {
                    ModelState.AddModelError(
                        "EmployeeID",
                        "Không thể liên kết với nhân viên đã ngừng hoạt động.");
                }

                bool alreadyLinked = await _userManager.Users
                    .AnyAsync(u => u.EmployeeID == model.EmployeeID &&
                                   u.Id != user.Id);

                if (alreadyLinked)
                {
                    ModelState.AddModelError(
                        "EmployeeID",
                        "Nhân viên này đã được liên kết với tài khoản khác.");
                }
            }

            // Không cho phép hạ quyền SuperAdmin cuối cùng
            if (await _userManager.IsInRoleAsync(user, "SuperAdmin") &&
                model.Role != "SuperAdmin")
            {
                var superAdminCount = await _userManager.GetUsersInRoleAsync("SuperAdmin");

                if (superAdminCount.Count <= 1)
                {
                    ModelState.AddModelError(
                        "Role",
                        "Không thể thay đổi vai trò của SuperAdmin cuối cùng.");
                }
            }

            if (!ModelState.IsValid)
            {
                await LoadEditEmployees(user.Id, model.EmployeeID);
                ViewBag.IsSuperAdmin = isSuperAdmin;
                LoadRoleOptions(model.Role);
                return View(model);
            }

            // Cập nhật thông tin
            var oldRoles = await _userManager.GetRolesAsync(user);

            // Xác định có thay đổi trạng thái hoặc vai trò không
            bool securityChanged =
                user.isActive != model.IsActive ||
                !oldRoles.Contains(model.Role);
            var beforeAccount = new { user.UserName, user.Email, user.EmployeeID, Roles = oldRoles.ToArray(), user.isActive };

            user.Email = normalizedEmail;
            user.EmployeeID = model.EmployeeID;
            user.isActive = model.IsActive;

            var updateResult = await _userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                    ModelState.AddModelError("", error.Description);

                await LoadEditEmployees(user.Id, model.EmployeeID);
                ViewBag.IsSuperAdmin = isSuperAdmin;
                LoadRoleOptions(model.Role);
                return View(model);
            }

            var nameResult = await _userManager.SetUserNameAsync(
                user, model.UserName);

            if (!nameResult.Succeeded)
            {
                foreach (var error in nameResult.Errors)
                    ModelState.AddModelError("", error.Description);

                await LoadEditEmployees(user.Id, model.EmployeeID);
                ViewBag.IsSuperAdmin = isSuperAdmin;
                LoadRoleOptions(model.Role);
                return View(model);
            }

            // Cập nhật SecurityStamp nếu thay đổi trạng thái hoặc vai trò
            if (securityChanged)
            {
                await _userManager.UpdateSecurityStampAsync(user);
            }

            if (securityChanged || beforeAccount.EmployeeID != model.EmployeeID || beforeAccount.Email != normalizedEmail || beforeAccount.UserName != model.UserName)
                await WritePermissionAudit(user.Id, "AccountAccessChanged", "AspNetUsers", user.Id, beforeAccount,
                    new { user.UserName, user.Email, user.EmployeeID, Roles = new[] { model.Role }, user.isActive });

            await emailSync.SetFromAccountAsync(user.EmployeeID, user.Email, HttpContext.RequestAborted);
            await _context.SaveChangesAsync();
            await accountTransaction.CommitAsync();
            TempData["Success"] = "Cập nhật tài khoản thành công!";

            return this.RecordSaved(user.Id, RedirectToAction(nameof(Index)));
        }


        // Nạp danh sách nhân viên có thể liên kết khi sửa
        private async Task LoadEditEmployees(string userId, int? currentEmployeeId)
        {
            var employees = await _context.Employees
                .Where(e =>
                    (e.isActive || e.EmployeeID == currentEmployeeId) &&
                    !_userManager.Users.Any(u =>
                        u.EmployeeID == e.EmployeeID && u.Id != userId))
                .OrderBy(e => e.EmployeeCode)
                .ToListAsync();

            ViewBag.EmployeeEmails = employees.ToDictionary(employee => employee.EmployeeID.ToString(), employee => employee.Email);
            ViewBag.Employees = employees.Select(e => new SelectListItem
            {
                Value = e.EmployeeID.ToString(),
                Text = e.EmployeeCode + " - " +
                       e.LastName + " " + e.FirstName
            }).ToList();
        }


        // =========================
        // XÓA TÀI KHOẢN
        // =========================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return NotFound();

            // Không cho phép tự xóa tài khoản đang đăng nhập
            if (user.Id == _userManager.GetUserId(User))
            {
                TempData["Error"] = "Bạn không thể tự xóa tài khoản đang sử dụng.";
                return RedirectToAction(nameof(Index));
            }

            // Admin không được xóa SuperAdmin
            bool targetIsSuperAdmin =
                await _userManager.IsInRoleAsync(user, "SuperAdmin");

            if (!SuperAdminProtection.CanDelete(targetIsSuperAdmin) || (!User.IsInRole("SuperAdmin") &&
                await RequestApprovalAccess.IsProtectedEmployee(_context, user.EmployeeID)))
                return Forbid();

            // Không cho xóa SuperAdmin cuối cùng
            if (targetIsSuperAdmin)
            {
                var superAdmins = await _userManager.GetUsersInRoleAsync("SuperAdmin");

                if (superAdmins.Count <= 1)
                {
                    TempData["Error"] =
                        "Không thể xóa SuperAdmin cuối cùng của hệ thống.";

                    return RedirectToAction(nameof(Index));
                }
            }

            var rolesBeforeDelete = await _userManager.GetRolesAsync(user);
            var beforeDelete = new { user.UserName, user.Email, user.EmployeeID, Roles = rolesBeforeDelete.ToArray(), user.isActive };
            await using var deletionTransaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            
                if (await _context.AuthV2AuditLogs.AnyAsync(l => l.ActorUserId == user.Id) ||
                    await _context.AuthV2UserScopes.AnyAsync(s => s.ActorUserId == user.Id && s.UserId != user.Id))
                    return Conflict("Tài khoản có lịch sử quản trị cần được vô hiệu hóa để giữ nguyên bằng chứng audit.");
                _context.AuthV2UserScopeBranches.RemoveRange(await _context.AuthV2UserScopeBranches.Where(s => s.UserId == user.Id).ToListAsync());
                _context.AuthV2UserOverrides.RemoveRange(await _context.AuthV2UserOverrides.Where(s => s.UserId == user.Id).ToListAsync());
                _context.AuthV2UserScopes.RemoveRange(await _context.AuthV2UserScopes.Where(s => s.UserId == user.Id).ToListAsync());
                await _context.SaveChangesAsync();
            
            var result = await _userManager.DeleteAsync(user);

            if (result.Succeeded)
            {
                await WritePermissionAudit(user.Id, "AccountDeleted", "AspNetUsers", user.Id, beforeDelete, null);
                await deletionTransaction.CommitAsync();
                TempData["Success"] = "Xóa tài khoản thành công!";
            }
            else
            {
                TempData["Error"] = string.Join(
                    "; ",
                    result.Errors.Select(e => e.Description));
            }

            return RedirectToAction(nameof(Index));
        }

        // Nạp danh sách nhân viên chưa có tài khoản
        private async Task LoadEmployees()
        {
            var linkedEmployeeIds = await _userManager.Users
                .Where(u => u.EmployeeID != null)
                .Select(u => u.EmployeeID!.Value)
                .ToListAsync();

            var employees = await _context.Employees
                .Where(e => e.isActive &&
                            !linkedEmployeeIds.Contains(e.EmployeeID))
                .OrderBy(e => e.EmployeeCode)
                .ToListAsync();

            ViewBag.EmployeeEmails = employees.ToDictionary(employee => employee.EmployeeID.ToString(), employee => employee.Email);
            ViewBag.Employees = employees.Select(e =>
                new SelectListItem
                {
                    Value = e.EmployeeID.ToString(),
                    Text = e.EmployeeCode + " - " +
                           e.LastName + " " + e.FirstName
                }).ToList();
        }

        private Task<bool> CanAssignRole() => HttpContext.RequestServices.GetRequiredService<AuthorizationEngineV2>()
            .IsSuperAdminAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "", HttpContext.RequestAborted);

        private async Task LoadCreateRoleOptions(string selectedRole)
        {
            var canAssign = await CanAssignRole();
            ViewBag.CanAssignCreateRole = canAssign;
            var roles = _roleManager.Roles.AsNoTracking().Where(role => role.NormalizedName != "SUPERADMIN" &&
                !_context.RoleMetadata.Any(meta => meta.RoleId == role.Id && !meta.IsActive));
            if (!canAssign) roles = roles.Where(role => role.NormalizedName == "EMPLOYEE");
            ViewBag.RoleOptions = await roles.OrderBy(role => role.Name)
                .Select(role => new SelectListItem(role.Name!, role.Name, role.Name == selectedRole)).ToListAsync();
        }

        private void LoadRoleOptions(string role)
        {
            ViewBag.IsSuperAdmin = User.IsInRole("SuperAdmin");
            ViewBag.RoleOptions = _roleManager.Roles.AsNoTracking().Where(item => item.NormalizedName != "SUPERADMIN")
                .OrderBy(item => item.Name).Select(item => new SelectListItem(item.Name!, item.Name, item.Name == role)).ToList();
        }

        private async Task WritePermissionAudit(string subjectUserId, string action, string entityType,
            string entityKey, object? before, object? after)
        {
            var policy = await _context.AuthV2PolicyState.SingleAsync(p => p.Slot == 1);
            policy.Version = checked(policy.Version + 1); policy.UpdatedAt = DateTimeOffset.UtcNow;
            policy.ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            _context.AuthV2AuditLogs.Add(new() {
                ActorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "system",
                EntityKey = entityType + ":" + entityKey + ":" + action,
                BeforeJson = System.Text.Json.JsonSerializer.Serialize(before), AfterJson = System.Text.Json.JsonSerializer.Serialize(after),
                Reason = action + ":" + subjectUserId, CreatedAt = DateTimeOffset.UtcNow, PolicyVersion = policy.Version
            });
            await _context.SaveChangesAsync();
        }


    }

    public class AccountViewModel
    {
        public string UserId { get; set; } = "";
        public string UserName { get; set; } = "";
        public string Email { get; set; } = "";
        public string EmployeeName { get; set; } = "";
        public string Role { get; set; } = "";
        public bool IsActive { get; set; }
    }
}

