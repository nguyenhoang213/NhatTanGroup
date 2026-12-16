using NhatTanHRM.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Controllers
{

    public partial class PositionController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PositionController(ApplicationDbContext context)
        {
            _context = context;
        }

        // DANH SÁCH CHỨC VỤ
        public async Task<IActionResult> Index(string? keyword = null)
        {
            keyword = keyword?.Trim();
            if (keyword?.Length > 100) return BadRequest();
            ViewBag.Keyword = keyword;
            var positions = await _context.Positions
                .AsNoTracking()
                .Where(d => keyword == null || keyword == "" || d.PositionCode.Contains(keyword) || d.PositionName.Contains(keyword) || (d.Description != null && d.Description.Contains(keyword)))
                .OrderBy(p => p.PositionCode)
                .ToListAsync();

            return View(positions);
        }

        // HIỂN THỊ FORM THÊM CHỨC VỤ
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var position = new Position
            {
                PositionCode = await GeneratePositionCode()
            };

            return View(position);
        }

        // XỬ LÝ THÊM CHỨC VỤ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Position position)
        {
            // Tự động sinh mã ở phía máy chủ
            position.PositionCode = await GeneratePositionCode();
            if (!User.IsInRole("SuperAdmin")) position.CanApproveAllDepartments = false;

            ModelState.Remove(nameof(Position.PositionCode));
            if (!string.IsNullOrWhiteSpace(position.PositionName) && await _context.Positions.AnyAsync(x => x.PositionName == position.PositionName.Trim()))
                ModelState.AddModelError(nameof(Position.PositionName), "Tên danh mục đã tồn tại. Chọn danh mục hiện có hoặc dùng tên khác.");

            if (!TryValidateModel(position))
            {
                return View(position);
            }

            _context.Positions.Add(position);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Thêm chức vụ thành công!";

            return this.RecordSaved(position.PositionId, RedirectToAction(nameof(Index)));
        }

        // SỬA CHỨC VỤ
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var position = await _context.Positions.FindAsync(id);

            if (position == null)
                return NotFound();

            return View(position);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Position position)
        {
            if (id != position.PositionId)
                return NotFound();

            bool exists = await _context.Positions
                .AnyAsync(p =>
                    p.PositionCode == position.PositionCode &&
                    p.PositionId != id
                );

            if (exists)
            {
                ModelState.AddModelError(
                    "PositionCode",
                    "Mã chức vụ đã tồn tại."
                );
            }

            if (!ModelState.IsValid)
                return View(position);

            var existingPosition = await _context.Positions.FindAsync(id);

            if (existingPosition == null)
                return NotFound();
            if (existingPosition.CanApproveAllDepartments && !User.IsInRole("SuperAdmin"))
                return Forbid();

            existingPosition.PositionCode = position.PositionCode;
            existingPosition.PositionName = position.PositionName;
            existingPosition.Description = position.Description;
            existingPosition.isActive = position.isActive;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật chức vụ thành công!";

            return this.RecordSaved(position.PositionId, RedirectToAction(nameof(Index)));
        }

        // XÓA CHỨC VỤ
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var position = await _context.Positions
                .FirstOrDefaultAsync(p => p.PositionId == id);

            if (position == null)
                return NotFound();

            return View(position);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var position = await _context.Positions.FindAsync(id);

            if (position == null)
                return NotFound();
            if (position.CanApproveAllDepartments && !User.IsInRole("SuperAdmin"))
                return Forbid();

            bool hasEmployees = await _context.Employees
                .AnyAsync(e => e.PositionID == id);

            if (hasEmployees)
            {
                TempData["Error"] =
                    "Không thể xóa chức vụ đang có nhân viên!";

                return RedirectToAction(nameof(Index));
            }

            _context.Positions.Remove(position);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa chức vụ thành công!";

            return RedirectToAction(nameof(Index));
        }

        // TỰ ĐỘNG SINH MÃ CHỨC VỤ
        private async Task<string> GeneratePositionCode()
        {
            return await BusinessCodeGenerator.NextAsync(_context.Positions.Select(p => p.PositionCode), "CV");
        }
    }
}
