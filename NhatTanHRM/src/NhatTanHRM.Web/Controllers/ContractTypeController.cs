using NhatTanHRM.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Controllers
{

    public partial class ContractTypeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ContractTypeController(ApplicationDbContext context)
        {
            _context = context;
        }

        // DANH SÁCH LOẠI HỢP ĐỒNG
        public async Task<IActionResult> Index(string? keyword = null)
        {
            keyword = keyword?.Trim();
            if (keyword?.Length > 100) return BadRequest();
            ViewBag.Keyword = keyword;
            var contractTypes = await _context.ContractTypes
                .AsNoTracking()
                .Where(d => keyword == null || keyword == "" || d.ContractTypeCode.Contains(keyword) || d.ContractTypeName.Contains(keyword) || (d.Description != null && d.Description.Contains(keyword)))
                .OrderBy(t => t.ContractTypeCode)
                .ToListAsync();

            return View(contractTypes);
        }

        // THÊM LOẠI HỢP ĐỒNG - GET
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var contractType = new ContractType
            {
                ContractTypeCode = await GenerateContractTypeCode()
            };

            return View(contractType);
        }

        // THÊM LOẠI HỢP ĐỒNG - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("ContractTypeName,Description,isActive")]
            ContractType contractType)
        {
            contractType.ContractTypeCode =
                await GenerateContractTypeCode();

            ModelState.Remove(nameof(ContractType.ContractTypeCode));
            if (!string.IsNullOrWhiteSpace(contractType.ContractTypeName) && await _context.ContractTypes.AnyAsync(x => x.ContractTypeName == contractType.ContractTypeName.Trim()))
                ModelState.AddModelError(nameof(ContractType.ContractTypeName), "Tên danh mục đã tồn tại. Chọn danh mục hiện có hoặc dùng tên khác.");

            if (!TryValidateModel(contractType))
                return View(contractType);

            _context.ContractTypes.Add(contractType);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu loại hợp đồng. Vui lòng thử lại."
                );

                return View(contractType);
            }

            TempData["Success"] =
                "Thêm loại hợp đồng thành công!";

            return this.RecordSaved(contractType.ContractTypeID, RedirectToAction(nameof(Index)));
        }

        // CHỈNH SỬA LOẠI HỢP ĐỒNG - GET
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var contractType =
                await _context.ContractTypes.FindAsync(id);

            if (contractType == null)
                return NotFound();

            return View(contractType);
        }

        // CHỈNH SỬA LOẠI HỢP ĐỒNG - POST
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("ContractTypeID,ContractTypeName,Description,isActive")]
            ContractType contractType)
        {
            if (id != contractType.ContractTypeID)
                return NotFound();

            var existingContractType =
                await _context.ContractTypes.FindAsync(id);

            if (existingContractType == null)
                return NotFound();

            // GIỮ NGUYÊN MÃ LOẠI HỢP ĐỒNG
            contractType.ContractTypeCode =
                existingContractType.ContractTypeCode;

            ModelState.Remove(nameof(ContractType.ContractTypeCode));

            if (!TryValidateModel(contractType))
                return View(contractType);

            existingContractType.ContractTypeName =
                contractType.ContractTypeName;

            existingContractType.Description =
                contractType.Description;

            existingContractType.isActive =
                contractType.isActive;

            await _context.SaveChangesAsync();

            TempData["Success"] =
                "Cập nhật loại hợp đồng thành công!";

            return this.RecordSaved(contractType.ContractTypeID, RedirectToAction(nameof(Index)));
        }

        // XÓA LOẠI HỢP ĐỒNG - GET
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var contractType = await _context.ContractTypes
                .FirstOrDefaultAsync(t => t.ContractTypeID == id);

            if (contractType == null)
                return NotFound();

            return View(contractType);
        }

        // XÓA LOẠI HỢP ĐỒNG - POST
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var contractType =
                await _context.ContractTypes.FindAsync(id);

            if (contractType == null)
                return NotFound();

            bool hasContracts = await _context.EmployeeContracts
                .AnyAsync(c => c.ContractTypeID == id);

            if (hasContracts)
            {
                TempData["Error"] =
                    "Không thể xóa loại hợp đồng đã được sử dụng!";

                return RedirectToAction(nameof(Index));
            }

            _context.ContractTypes.Remove(contractType);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "Không thể xóa loại hợp đồng. Vui lòng kiểm tra lại.";

                return RedirectToAction(nameof(Index));
            }

            TempData["Success"] =
                "Xóa loại hợp đồng thành công!";

            return RedirectToAction(nameof(Index));
        }

        // TỰ ĐỘNG SINH MÃ LOẠI HỢP ĐỒNG
        private async Task<string> GenerateContractTypeCode()
        {
            return await BusinessCodeGenerator.NextAsync(_context.ContractTypes.Select(t => t.ContractTypeCode), "LHD");
        }
    }
}
