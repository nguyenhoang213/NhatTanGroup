using NhatTanHRM.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Controllers
{

    public partial class DepartmentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DepartmentController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Danh sách phòng ban
        public async Task<IActionResult> Index(string? keyword = null)
        {
            keyword = keyword?.Trim();
            if (keyword?.Length > 100) return BadRequest();
            ViewBag.Keyword = keyword;
            var departments = await _context.Departments
                .AsNoTracking()
                .Where(d => keyword == null || keyword == "" || d.DepartmentCode.Contains(keyword) || d.DepartmentName.Contains(keyword) || (d.Description != null && d.Description.Contains(keyword)) || d.RequestReviewers.Any(r => (r.Employee.LastName + " " + r.Employee.FirstName).Contains(keyword)))
                .Include(d => d.RequestReviewers).ThenInclude(row => row.Employee)
                .OrderBy(d => d.DepartmentCode)
                .ToListAsync();

            return View(departments);
        }

        // 2. Hiển thị form thêm
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var department = new Department
            {
                DepartmentCode = await GenerateDepartmentCode()
            };

            return await DepartmentForm(department);
        }

        // Xử lý thêm phòng ban
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("DepartmentName,Description,isActive")] Department department, int[] reviewerEmployeeIds)
        {
            // Tự sinh mã ở phía máy chủ
            department.DepartmentCode = await GenerateDepartmentCode();

            // Bỏ qua giá trị mã được gửi từ form
            ModelState.Remove(nameof(Department.DepartmentCode));
            if (!string.IsNullOrWhiteSpace(department.DepartmentName) && await _context.Departments.AnyAsync(x => x.DepartmentName == department.DepartmentName.Trim()))
                ModelState.AddModelError(nameof(Department.DepartmentName), "Tên danh mục đã tồn tại. Chọn danh mục hiện có hoặc dùng tên khác.");

            var reviewers = User.IsInRole("SuperAdmin") ? reviewerEmployeeIds.Distinct().ToArray() : [];
            await ValidateReviewers(reviewers);
            TryValidateModel(department);
            if (!ModelState.IsValid)
            {
                return await DepartmentForm(department, reviewers);
            }

            foreach (var reviewer in reviewers)
                department.RequestReviewers.Add(new() { EmployeeId = reviewer });
            _context.Departments.Add(department);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Thêm phòng ban thành công!";

            return this.RecordSaved(department.DepartmentId, RedirectToAction(nameof(Index)));
        }

        // 3. Hiển thị form sửa
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var department = await _context.Departments.Include(row => row.RequestReviewers)
                .SingleOrDefaultAsync(row => row.DepartmentId == id);

            if (department == null)
                return NotFound();

            return await DepartmentForm(department);
        }

        // Xử lý sửa phòng ban
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, [Bind("DepartmentId,DepartmentCode,DepartmentName,Description,isActive")] Department department,
            int[] reviewerEmployeeIds)
        {
            if (id != department.DepartmentId)
                return NotFound();
            var current = await _context.Departments.Include(row => row.RequestReviewers)
                .SingleOrDefaultAsync(row => row.DepartmentId == id);
            if (current is null) return NotFound();
            var existingReviewers = current.RequestReviewers.Select(row => row.EmployeeId).ToHashSet();
            var canAssign = User.IsInRole("SuperAdmin");
            var reviewers = canAssign ? reviewerEmployeeIds.Distinct().ToArray() : [];
            if (canAssign) await ValidateReviewers(reviewers.Where(reviewer => !existingReviewers.Contains(reviewer)).ToArray());

            bool isDuplicate = await _context.Departments
                .AnyAsync(d =>
                    d.DepartmentCode == department.DepartmentCode &&
                    d.DepartmentId != department.DepartmentId);

            if (isDuplicate)
            {
                ModelState.AddModelError(
                    "DepartmentCode",
                    "Mã phòng ban đã được sử dụng."
                );
            }

            if (!ModelState.IsValid)
                return await DepartmentForm(department, reviewers);

            current.DepartmentCode = department.DepartmentCode;
            current.DepartmentName = department.DepartmentName;
            current.Description = department.Description;
            current.isActive = department.isActive;
            if (canAssign)
            {
                foreach (var removed in current.RequestReviewers.Where(row => !reviewers.Contains(row.EmployeeId)).ToArray())
                    current.RequestReviewers.Remove(removed);
                foreach (var reviewer in reviewers.Where(reviewer => !existingReviewers.Contains(reviewer)))
                    current.RequestReviewers.Add(new() { EmployeeId = reviewer });
            }
            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật phòng ban thành công!";

            return this.RecordSaved(department.DepartmentId, RedirectToAction(nameof(Index)));
        }

        // 4. Hiển thị xác nhận xóa
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var department = await _context.Departments
                .FirstOrDefaultAsync(d => d.DepartmentId == id);

            if (department == null)
                return NotFound();

            return View(department);
        }

        // Xử lý xóa phòng ban
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var department = await _context.Departments
                .FindAsync(id);

            if (department == null)
                return NotFound();

            bool hasEmployees = await _context.Employees
                .AnyAsync(e => e.DepartmentID == id);

            if (hasEmployees)
            {
                TempData["Error"] =
                    "Không thể xóa phòng ban vì vẫn còn nhân viên trực thuộc.";

                return RedirectToAction(nameof(Index));
            }

            _context.Departments.Remove(department);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa phòng ban thành công!";

            return RedirectToAction(nameof(Index));
        }
        // TỰ ĐỘNG SINH MÃ PHÒNG BAN
        private async Task<string> GenerateDepartmentCode()
        {
            return await BusinessCodeGenerator.NextAsync(_context.Departments.Select(d => d.DepartmentCode), "PB");
        }

        private IQueryable<Employee> EligibleReviewers() => _context.Employees.AsNoTracking().Where(employee =>
            employee.isActive && _context.Users.Any(user => user.EmployeeID == employee.EmployeeID && user.isActive &&
                _context.UserRoles.Any(grant => grant.UserId == user.Id && _context.Roles.Any(role =>
                    role.Id == grant.RoleId && (role.Name == "Employee" || role.Name == "Admin" || role.Name == "SuperAdmin")))));

        private async Task ValidateReviewers(int[] employeeIds)
        {
            if (employeeIds.Length > 0 && await EligibleReviewers().CountAsync(row => EF.Parameter(employeeIds).Contains(row.EmployeeID)) != employeeIds.Length)
                ModelState.AddModelError("reviewerEmployeeIds", "Chọn nhân viên đang hoạt động có tài khoản hợp lệ.");
        }

        private async Task<IActionResult> DepartmentForm(Department department, int[]? selected = null)
        {
            if (User.IsInRole("SuperAdmin"))
            {
                selected ??= department.RequestReviewers.Select(row => row.EmployeeId).ToArray();
                var eligible = EligibleReviewers();
                var options = await _context.Employees.AsNoTracking().Where(row => EF.Parameter(selected).Contains(row.EmployeeID) ||
                    eligible.Any(employee => employee.EmployeeID == row.EmployeeID)).OrderBy(row => row.EmployeeCode)
                    .Select(row => new { row.EmployeeID, Name = row.EmployeeCode + " · " + row.LastName + " " + row.FirstName }).ToListAsync();
                ViewBag.Reviewers = new MultiSelectList(options, "EmployeeID", "Name", selected);
            }
            return View(department);
        }
    }
}
