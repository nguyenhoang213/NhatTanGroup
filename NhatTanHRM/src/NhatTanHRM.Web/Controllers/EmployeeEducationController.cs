using NhatTanHRM.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Controllers
{

    public class EmployeeEducationController : Controller
    {
        private readonly ApplicationDbContext _context;

        public EmployeeEducationController(ApplicationDbContext context)
        {
            _context = context;
        }

        // DANH SÁCH HỌC VẤN
        public async Task<IActionResult> Index(int employeeId)
        {
            var employee = await _context.Employees
                .FirstOrDefaultAsync(e => e.EmployeeID == employeeId);

            if (employee == null)
                return NotFound();

            var educations = await _context.EmployeeEducations
                .Where(e => e.EmployeeID == employeeId)
                .OrderByDescending(e => e.StartDate)
                .ToListAsync();

            ViewBag.Employee = employee;

            return View(educations);
        }

        // THÊM HỌC VẤN - GET
        [HttpGet]
        public async Task<IActionResult> Create(int employeeId)
        {
            var employee = await _context.Employees
                .FirstOrDefaultAsync(e => e.EmployeeID == employeeId);

            if (employee == null)
                return NotFound();

            ViewBag.Employee = employee;

            return View(new EmployeeEducation
            {
                EmployeeID = employeeId
            });
        }

        // THÊM HỌC VẤN - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(EmployeeEducation model)
        {
            var employeeExists = await _context.Employees
                .AnyAsync(e => e.EmployeeID == model.EmployeeID);

            if (!employeeExists)
                return NotFound();

            if (model.StartDate.HasValue &&
                model.EndDate.HasValue &&
                model.EndDate < model.StartDate)
            {
                ModelState.AddModelError(
                    "EndDate",
                    "Ngày kết thúc không được trước ngày bắt đầu."
                );
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Employee = await _context.Employees
                    .FirstOrDefaultAsync(e => e.EmployeeID == model.EmployeeID);

                return View(model);
            }

            _context.EmployeeEducations.Add(model);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Thêm thông tin học vấn thành công!";

            return this.RecordSaved(model.EmployeeID, RedirectToAction(
                nameof(Index),
                new { employeeId = model.EmployeeID }
            ), detailController: "Employee");
        }

        // SỬA HỌC VẤN - GET
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var education = await _context.EmployeeEducations
                .Include(e => e.Employee)
                .FirstOrDefaultAsync(e => e.EducationID == id);

            if (education == null)
                return NotFound();

            ViewBag.Employee = education.Employee;

            return View(education);
        }

        // SỬA HỌC VẤN - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            EmployeeEducation model)
        {
            if (id != model.EducationID)
                return BadRequest();

            var education = await _context.EmployeeEducations
                .FirstOrDefaultAsync(e => e.EducationID == id);

            if (education == null)
                return NotFound();

            if (model.StartDate.HasValue &&
                model.EndDate.HasValue &&
                model.EndDate < model.StartDate)
            {
                ModelState.AddModelError(
                    "EndDate",
                    "Ngày kết thúc không được trước ngày bắt đầu."
                );
            }

            if (!ModelState.IsValid)
            {
                ViewBag.Employee = await _context.Employees
                    .FirstOrDefaultAsync(e => e.EmployeeID == education.EmployeeID);

                return View(model);
            }

            education.SchoolName = model.SchoolName;
            education.Major = model.Major;
            education.Degree = model.Degree;
            education.EducationLevel = model.EducationLevel;
            education.StartDate = model.StartDate;
            education.EndDate = model.EndDate;
            education.Description = model.Description;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật thông tin học vấn thành công!";

            return this.RecordSaved(model.EmployeeID, RedirectToAction(
                nameof(Index),
                new { employeeId = education.EmployeeID }
            ), detailController: "Employee");
        }

        // XÓA HỌC VẤN
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var education = await _context.EmployeeEducations
                .FirstOrDefaultAsync(e => e.EducationID == id);

            if (education == null)
                return NotFound();

            int employeeId = education.EmployeeID;

            _context.EmployeeEducations.Remove(education);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa thông tin học vấn thành công!";

            return RedirectToAction(
                nameof(Index),
                new { employeeId }
            );
        }
    }
}
