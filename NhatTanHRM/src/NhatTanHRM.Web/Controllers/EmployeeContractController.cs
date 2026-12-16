using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers
{
    [Authorize]

    public partial class EmployeeContractController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;

        public EmployeeContractController(
            ApplicationDbContext context,
            IWebHostEnvironment environment)
        {
            _context = context;
            _environment = environment;
        }

        // DANH SÁCH HỢP ĐỒNG
        public async Task<IActionResult> Index(string? keyword, ContractStatus? status, bool expiring = false, int? branchId = null, int page = 1, int pageSize = 25)
        {
            var today = DateTime.Today;
            ViewData["Keyword"] = keyword;
            ViewData["Status"] = status;
            ViewData["Expiring"] = expiring;
            ViewData["WarningDays"] = ContractExpiry.WarningDays;
            ViewData["BranchId"] = branchId;
            ViewData["ExpiringCount"] = await _context.EmployeeContracts
                .Where(c => branchId == null || c.Employee.BranchID == branchId)
                .ExpiringWithinWarningPeriod(today).CountAsync(HttpContext.RequestAborted);
            var query = FilterContracts(keyword, status, expiring, today, branchId);
            var paging = await PageInfo.CreateAsync(query, page, pageSize, HttpContext.RequestAborted);
            ViewBag.Pagination = paging;
            var rows = await query.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.ContractID).Skip(paging.Offset).Take(paging.PageSize).ToListAsync(HttpContext.RequestAborted);
            return View(rows);
        }

        // =====================================================
        // XEM CHI TIẾT HỢP ĐỒNG
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var contract = await FindDetails(_context.EmployeeContracts.AsNoTracking(), id);
            return contract == null ? NotFound() : View(contract);
        }

        private static Task<EmployeeContract?> FindDetails(IQueryable<EmployeeContract> contracts, int id)
        {
            return contracts.Include(c => c.Employee)
                    .ThenInclude(e => e.Branch)
                .Include(c => c.Employee)
                    .ThenInclude(e => e.Department)
                .Include(c => c.Employee)
                    .ThenInclude(e => e.Position)
                .Include(c => c.ContractType)
                .FirstOrDefaultAsync(c => c.ContractID == id);
        }

        // =====================================================
        // TẢI XUỐNG FILE HỢP ĐỒNG
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Download(int id)
        {
            var contract = await _context.EmployeeContracts
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ContractID == id);

            return contract == null ? NotFound() : DownloadFile(contract, nameof(Details));
        }

        private IActionResult DownloadFile(EmployeeContract contract, string detailsAction)
        {
            if (string.IsNullOrWhiteSpace(contract.FilePath))
            {
                TempData["Error"] = "Hợp đồng chưa có file đính kèm.";

                return RedirectToAction(detailsAction, new { id = contract.ContractID });
            }

            string fileName = Path.GetFileName(contract.FilePath);

            string filePath = Path.Combine(
                _environment.ContentRootPath,
                "PrivateUploads",
                "Contracts",
                fileName);

            if (!System.IO.File.Exists(filePath))
            {
                TempData["Error"] = "Không tìm thấy file hợp đồng.";

                return RedirectToAction(detailsAction, new { id = contract.ContractID });
            }

            string extension = Path.GetExtension(fileName)
                .ToLowerInvariant();

            string contentType = extension switch
            {
                ".pdf" => "application/pdf",

                ".doc" => "application/msword",

                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",

                ".jpg" or ".jpeg" => "image/jpeg",

                ".png" => "image/png",

                _ => "application/octet-stream"
            };

            string downloadName =
                contract.ContractCode + extension;

            return PhysicalFile(
                filePath,
                contentType,
                downloadName);
        }


        private async Task LoadDropdowns(
            EmployeeContractViewModel model)
        {
            int employeeId = model.Contract.EmployeeID;
            int contractTypeId = model.Contract.ContractTypeID;

            // DANH SÁCH NHÂN VIÊN
            model.Employees = await _context.Employees
                .AsNoTracking()
                .Where(e =>
                    e.isActive ||
                    e.EmployeeID == employeeId)
                .OrderBy(e => e.EmployeeCode)
                .Select(e => new SelectListItem
                {
                    Value = e.EmployeeID.ToString(),

                    Text = e.EmployeeCode + " - "
                        + e.LastName + " " + e.FirstName
                        + (e.isActive ? "" : " (Đã nghỉ)")
                })
                .ToListAsync();

            // DANH SÁCH LOẠI HỢP ĐỒNG
            model.ContractTypes = await _context.ContractTypes
                .AsNoTracking()
                .Where(t =>
                    t.isActive ||
                    t.ContractTypeID == contractTypeId)
                .OrderBy(t => t.ContractTypeName)
                .Select(t => new SelectListItem
                {
                    Value = t.ContractTypeID.ToString(),

                    Text = t.ContractTypeName
                        + (t.isActive ? "" : " (Ngừng hoạt động)")
                })
                .ToListAsync();
        }


        private async Task<string> GenerateContractCode()
        {
            return await BusinessCodeGenerator.NextAsync(_context.EmployeeContracts.IgnoreQueryFilters().Select(c => c.ContractCode), "HD");
        }
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new EmployeeContractViewModel
            {
                Contract = new EmployeeContract
                {
                    ContractCode = await GenerateContractCode(),

                    SignedDate = DateTime.Today,

                    StartDate = DateTime.Today,

                    Status = ContractStatus.Active
                }
            };

            await LoadDropdowns(model);

            return View(model);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            EmployeeContractViewModel model)
        {
            var contract = model.Contract;

            // TỰ ĐỘNG SINH MÃ HỢP ĐỒNG
            contract.ContractCode = await GenerateContractCode();

            ModelState.Remove("Contract.ContractCode");

            // KIỂM TRA NHÂN VIÊN
            bool employeeExists = await _context.Employees
                .AnyAsync(e =>
                    e.EmployeeID == contract.EmployeeID &&
                    e.isActive);

            if (!employeeExists)
            {
                ModelState.AddModelError(
                    "Contract.EmployeeID",
                    "Vui lòng chọn nhân viên đang làm việc.");
            }

            // KIỂM TRA LOẠI HỢP ĐỒNG
            bool contractTypeExists = await _context.ContractTypes
                .AnyAsync(t =>
                    t.ContractTypeID == contract.ContractTypeID &&
                    t.isActive);

            if (!contractTypeExists)
            {
                ModelState.AddModelError(
                    "Contract.ContractTypeID",
                    "Vui lòng chọn loại hợp đồng hợp lệ.");
            }

            // KIỂM TRA NGÀY BẮT ĐẦU
            if (contract.StartDate == default)
            {
                ModelState.AddModelError(
                    "Contract.StartDate",
                    "Vui lòng nhập ngày bắt đầu hợp đồng.");
            }

            // KIỂM TRA NGÀY HẾT HẠN
            if (contract.EndDate.HasValue &&
                contract.EndDate.Value.Date < contract.StartDate.Date)
            {
                ModelState.AddModelError(
                    "Contract.EndDate",
                    "Ngày hết hạn không được trước ngày bắt đầu.");
            }

            // KIỂM TRA MỨC LƯƠNG
            if (contract.BasicSalary < 0)
            {
                ModelState.AddModelError(
                    "Contract.BasicSalary",
                    "Mức lương không được nhỏ hơn 0.");
            }

            // KIỂM TRA FILE HỢP ĐỒNG
            if (model.ContractFile != null)
            {
                var allowedExtensions = new[]
                {
            ".pdf", ".doc", ".docx",
            ".jpg", ".jpeg", ".png"
        };

                var extension = Path.GetExtension(
                    model.ContractFile.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError(
                        "ContractFile",
                        "Định dạng file hợp đồng không được hỗ trợ.");
                }

                if (model.ContractFile.Length == 0)
                {
                    ModelState.AddModelError(
                        "ContractFile",
                        "File hợp đồng không có nội dung.");
                }

                if (model.ContractFile.Length > 10 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        "ContractFile",
                        "Dung lượng file không được vượt quá 10MB.");
                }
            }

            // KIỂM TRA DỮ LIỆU
            if (!ModelState.IsValid)
            {
                await LoadDropdowns(model);

                return View(model);
            }

            // CHỈ LẤY CÁC THÔNG TIN ĐƯỢC PHÉP NHẬP
            var newContract = new EmployeeContract
            {
                ContractCode = contract.ContractCode,
                EmployeeID = contract.EmployeeID,
                ContractTypeID = contract.ContractTypeID,
                SignedDate = contract.SignedDate,
                StartDate = contract.StartDate,
                EndDate = contract.EndDate,
                BasicSalary = contract.BasicSalary,
                SignedBy = contract.SignedBy,
                Note = contract.Note,

                Status = CalculateContractStatus(
                    contract.StartDate,
                    contract.EndDate),
                CreatedAt = DateTime.UtcNow
            };

            string? savedFileName = null;

            try
            {
                // LƯU FILE HỢP ĐỒNG
                if (model.ContractFile != null)
                {
                    savedFileName = await UploadContractFile(
                        model.ContractFile);

                    newContract.FilePath = savedFileName;
                }

                // LƯU DATABASE
                _context.EmployeeContracts.Add(newContract);

                await _context.SaveChangesAsync();
            }
            catch (Exception)
            {
                // Xóa file nếu lưu database thất bại
                if (!string.IsNullOrEmpty(savedFileName))
                {
                    DeleteContractFile(savedFileName);
                }

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu hợp đồng. Vui lòng thử lại.");

                await LoadDropdowns(model);

                return View(model);
            }

            TempData["Success"] = "Thêm hợp đồng thành công!";

            return this.RecordSaved(contract.ContractID, RedirectToAction(nameof(Index)));
        }

        private async Task<string> UploadContractFile(
            IFormFile file)
        {
            // THƯ MỤC LƯU FILE HỢP ĐỒNG
            string folderPath = Path.Combine(
                _environment.ContentRootPath,
                "PrivateUploads",
                "Contracts");

            // TẠO THƯ MỤC NẾU CHƯA TỒN TẠI
            Directory.CreateDirectory(folderPath);

            // LẤY PHẦN MỞ RỘNG
            string extension = Path.GetExtension(
                file.FileName).ToLowerInvariant();

            // TẠO TÊN FILE DUY NHẤT
            string fileName =
                Guid.NewGuid().ToString("N") + extension;

            string filePath = Path.Combine(
                folderPath,
                fileName);

            // LƯU FILE
            try
            {
                using var stream = new FileStream(
                    filePath,
                    FileMode.CreateNew);

                await file.CopyToAsync(stream);
            }
            catch
            {
                DeleteContractFile(fileName);
                throw;
            }

            return fileName;
        }

        private void DeleteContractFile(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                return;

            string filePath = Path.Combine(
                _environment.ContentRootPath,
                "PrivateUploads",
                "Contracts",
                Path.GetFileName(fileName));

            try
            {
                if (System.IO.File.Exists(filePath))
                {
                    System.IO.File.Delete(filePath);
                }
            }
            catch (IOException)
            {
                // Không làm gián đoạn quá trình xử lý
            }
            catch (UnauthorizedAccessException)
            {
                // Không có quyền xóa file
            }
        }
        // =====================================================
        // XÁC ĐỊNH TRẠNG THÁI HỢP ĐỒNG
        // =====================================================
        private ContractStatus CalculateContractStatus(
            DateTime startDate,
            DateTime? endDate)
        {
            var today = DateTime.Today;

            if (startDate.Date > today)
            {
                return ContractStatus.Pending;
            }

            if (endDate.HasValue &&
                endDate.Value.Date < today)
            {
                return ContractStatus.Expired;
            }

            return ContractStatus.Active;
        }


        // =====================================================
        // CHỈNH SỬA HỢP ĐỒNG - GET
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var contract = await _context.EmployeeContracts
                .Include(c => c.Employee)
                .Include(c => c.ContractType)
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (contract == null)
            {
                return NotFound();
            }

            // Không chỉnh sửa hợp đồng đã chấm dứt hoặc đã hủy
            if (contract.Status == ContractStatus.Terminated ||
                contract.Status == ContractStatus.Cancelled)
            {
                TempData["Error"] =
                    "Không thể chỉnh sửa hợp đồng đã chấm dứt hoặc đã hủy.";

                return RedirectToAction(nameof(Index));
            }

            var model = new EmployeeContractViewModel
            {
                Contract = contract
            };

            await LoadDropdowns(model);

            return View(model);
        }

        // =====================================================
        // CHỈNH SỬA HỢP ĐỒNG - POST
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            EmployeeContractViewModel model)
        {
            if (id != model.Contract.ContractID)
            {
                return NotFound();
            }

            var existingContract = await _context.EmployeeContracts
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (existingContract == null)
            {
                return NotFound();
            }

            // KIỂM TRA TRẠNG THÁI
            if (existingContract.Status == ContractStatus.Terminated ||
                existingContract.Status == ContractStatus.Cancelled)
            {
                TempData["Error"] =
                    "Không thể chỉnh sửa hợp đồng đã chấm dứt hoặc đã hủy.";

                return RedirectToAction(nameof(Index));
            }

            var contract = model.Contract;

            // GIỮ NGUYÊN CÁC THÔNG TIN KHÔNG ĐƯỢC SỬA
            contract.ContractCode = existingContract.ContractCode;
            contract.EmployeeID = existingContract.EmployeeID;
            contract.FilePath = existingContract.FilePath;
            contract.Status = existingContract.Status;

            ModelState.Remove("Contract.ContractCode");
            ModelState.Remove("Contract.EmployeeID");
            ModelState.Remove("Contract.FilePath");
            ModelState.Remove("Contract.Status");

            // KIỂM TRA LOẠI HỢP ĐỒNG
            bool contractTypeExists = await _context.ContractTypes
                .AnyAsync(t =>
                    t.ContractTypeID == contract.ContractTypeID &&
                    (t.isActive ||
                     t.ContractTypeID == existingContract.ContractTypeID));

            if (!contractTypeExists)
            {
                ModelState.AddModelError(
                    "Contract.ContractTypeID",
                    "Vui lòng chọn loại hợp đồng hợp lệ.");
            }

            // KIỂM TRA NGÀY BẮT ĐẦU
            if (contract.StartDate == default)
            {
                ModelState.AddModelError(
                    "Contract.StartDate",
                    "Vui lòng nhập ngày bắt đầu hợp đồng.");
            }

            // KIỂM TRA NGÀY HẾT HẠN
            if (contract.EndDate.HasValue &&
                contract.EndDate.Value.Date < contract.StartDate.Date)
            {
                ModelState.AddModelError(
                    "Contract.EndDate",
                    "Ngày hết hạn không được trước ngày bắt đầu.");
            }

            // KIỂM TRA MỨC LƯƠNG
            if (contract.BasicSalary < 0)
            {
                ModelState.AddModelError(
                    "Contract.BasicSalary",
                    "Mức lương không được nhỏ hơn 0.");
            }

            // KIỂM TRA FILE HỢP ĐỒNG MỚI
            if (model.ContractFile != null)
            {
                var allowedExtensions = new[]
                {
            ".pdf", ".doc", ".docx",
            ".jpg", ".jpeg", ".png"
        };

                string extension = Path.GetExtension(
                    model.ContractFile.FileName)
                    .ToLowerInvariant();

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError(
                        "ContractFile",
                        "Định dạng file không được hỗ trợ.");
                }

                if (model.ContractFile.Length == 0)
                {
                    ModelState.AddModelError(
                        "ContractFile",
                        "File hợp đồng không có nội dung.");
                }

                if (model.ContractFile.Length > 10 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        "ContractFile",
                        "Dung lượng file không được vượt quá 10MB.");
                }
            }

            // KIỂM TRA DỮ LIỆU
            if (!ModelState.IsValid)
            {
                await LoadDropdowns(model);

                return View(model);
            }

            // LƯU ĐƯỜNG DẪN FILE CŨ
            string? oldFileName = existingContract.FilePath;

            string? newFileName = null;

            try
            {
                // TẢI FILE MỚI NẾU CÓ
                if (model.ContractFile != null)
                {
                    newFileName = await UploadContractFile(
                        model.ContractFile);

                    existingContract.FilePath = newFileName;
                }

                // CẬP NHẬT THÔNG TIN
                existingContract.ContractTypeID =
                    contract.ContractTypeID;

                existingContract.SignedDate =
                    contract.SignedDate;

                existingContract.StartDate =
                    contract.StartDate;

                existingContract.EndDate =
                    contract.EndDate;

                existingContract.BasicSalary =
                    contract.BasicSalary;

                existingContract.SignedBy =
                    contract.SignedBy;

                existingContract.Note =
                    contract.Note;

                // TỰ ĐỘNG TÍNH TRẠNG THÁI
                existingContract.Status = CalculateContractStatus(
                    contract.StartDate,
                    contract.EndDate);

                // NGÀY CẬP NHẬT
                existingContract.UpdatedAt = DateTime.UtcNow;

                // LƯU DATABASE
                await _context.SaveChangesAsync();
            }
            catch (Exception)
            {
                // Xóa file mới nếu lưu database thất bại
                if (!string.IsNullOrWhiteSpace(newFileName))
                {
                    DeleteContractFile(newFileName);
                }

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể cập nhật hợp đồng. Vui lòng thử lại.");

                await LoadDropdowns(model);

                return View(model);
            }

            // CHỈ XÓA FILE CŨ SAU KHI LƯU THÀNH CÔNG
            if (!string.IsNullOrWhiteSpace(newFileName) &&
                !string.IsNullOrWhiteSpace(oldFileName))
            {
                DeleteContractFile(oldFileName);
            }

            TempData["Success"] =
                "Cập nhật hợp đồng thành công!";

            return this.RecordSaved(contract.ContractID, RedirectToAction(
                nameof(Details),
                new { id }));
        }
        // =====================================================
        // XÓA HỢP ĐỒNG - GET
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var contract = await _context.EmployeeContracts
                .Include(c => c.Employee)
                .Include(c => c.ContractType)
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (contract == null)
            {
                return NotFound();
            }

            if (contract.Status != ContractStatus.Draft)
            {
                TempData["Error"] =
                    "Chỉ được xóa hợp đồng ở trạng thái bản nháp.";

                return RedirectToAction(nameof(Index));
            }

            return View(contract);
        }
        // =====================================================
        // XÓA HỢP ĐỒNG - POST
        // =====================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var contract = await _context.EmployeeContracts
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (contract == null)
            {
                return NotFound();
            }

            if (contract.Status != ContractStatus.Draft)
            {
                TempData["Error"] =
                    "Không thể xóa hợp đồng này.";

                return RedirectToAction(nameof(Index));
            }

            string? fileName = contract.FilePath;

            try
            {
                _context.EmployeeContracts.Remove(contract);

                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "Không thể xóa hợp đồng. Vui lòng kiểm tra lại.";

                return RedirectToAction(nameof(Index));
            }

            // Xóa file sau khi xóa database thành công
            DeleteContractFile(fileName);

            TempData["Success"] =
                "Xóa hợp đồng thành công!";

            return RedirectToAction(nameof(Index));
        }
        // =====================================================
        // HỦY HỢP ĐỒNG - GET
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Cancel(int id)
        {
            var contract = await _context.EmployeeContracts
                .Include(c => c.Employee)
                .Include(c => c.ContractType)
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (contract == null)
            {
                return NotFound();
            }

            if (contract.Status != ContractStatus.Pending ||
                contract.StartDate.Date <= DateTime.Today)
            {
                TempData["Error"] =
                    "Chỉ được hủy hợp đồng chưa có hiệu lực.";

                return RedirectToAction(nameof(Index));
            }

            return View(contract);
        }
        // =====================================================
        // HỦY HỢP ĐỒNG - POST
        // =====================================================
        [HttpPost, ActionName("Cancel")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelConfirmed(int id)
        {
            var contract = await _context.EmployeeContracts
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (contract == null)
            {
                return NotFound();
            }

            if (contract.Status != ContractStatus.Pending ||
                contract.StartDate.Date <= DateTime.Today)
            {
                TempData["Error"] =
                    "Không thể hủy hợp đồng này.";

                return RedirectToAction(nameof(Index));
            }

            contract.Status = ContractStatus.Cancelled;

            contract.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                TempData["Error"] =
                    "Không thể hủy hợp đồng. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }

            TempData["Success"] =
                "Hủy hợp đồng thành công!";

            return RedirectToAction(
                nameof(Details),
                new { id });
        }

        [HttpGet]
        public Task<IActionResult> Renew(int id)
        {
            return RenewContractAsync(id, new RenewContractViewModel(), submit: false);
        }

        [HttpPost, ActionName(nameof(Renew))]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> RenewConfirmed(int id, RenewContractViewModel model)
        {
            return RenewContractAsync(id, model, submit: true);
        }

        private async Task<IActionResult> RenewContractAsync(
            int id, RenewContractViewModel model, bool submit)
        {
            var contract = await _context.EmployeeContracts
                .AsNoTracking()
                .Include(c => c.Employee)
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (contract == null)
                return NotFound();

            var today = DateTime.Today;
            if (!contract.CanRenew(today))
            {
                TempData["Error"] = "Chỉ được gia hạn hợp đồng có thời hạn đang hiệu lực hoặc đã hết hạn.";
                return RedirectToAction(nameof(Details), new { id });
            }

            model.Contract = contract;
            var currentEndDate = contract.EndDate!.Value.Date;
            if (!submit)
            {
                model.PreviousEndDate = currentEndDate;
                return View(nameof(Renew), model);
            }

            if (model.PreviousEndDate?.Date != currentEndDate)
            {
                TempData["Error"] = "Ngày hết hạn đã thay đổi. Vui lòng kiểm tra lại hợp đồng.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var newEndDate = model.NewEndDate?.Date;
            if (newEndDate.HasValue && (newEndDate <= currentEndDate || newEndDate < today))
            {
                ModelState.AddModelError(nameof(model.NewEndDate),
                    "Ngày hết hạn mới phải sau ngày hết hạn hiện tại và từ hôm nay trở đi.");
            }

            if (!ModelState.IsValid)
                return View(nameof(Renew), model);

            try
            {
                var status = CalculateContractStatus(contract.StartDate, newEndDate);
                var updatedAt = DateTime.UtcNow;
                var affected = await _context.EmployeeContracts
                    .Where(c => c.ContractID == id &&
                                c.Status == contract.Status &&
                                c.StartDate == contract.StartDate &&
                                c.EndDate == contract.EndDate &&
                                c.UpdatedAt == contract.UpdatedAt)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(c => c.EndDate, newEndDate)
                        .SetProperty(c => c.Status, status)
                        .SetProperty(c => c.UpdatedAt, updatedAt));

                if (affected == 0)
                    TempData["Error"] = "Hợp đồng đã thay đổi. Vui lòng kiểm tra lại.";
                else
                    TempData["Success"] = "Gia hạn hợp đồng thành công.";
            }
            catch (System.Data.Common.DbException)
            {
                ModelState.AddModelError(string.Empty,
                    "Không thể gia hạn hợp đồng. Vui lòng thử lại.");
                return View(nameof(Renew), model);
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet]
        public async Task<IActionResult> Terminate(int id)
        {
            return await TerminateContractAsync(id, new TerminateContractViewModel
            {
                TerminationDate = DateTime.Today
            }, submit: false);
        }

        [HttpPost, ActionName(nameof(Terminate))]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TerminateConfirmed(
            int id, TerminateContractViewModel model)
        {
            return await TerminateContractAsync(id, model, submit: true);
        }

        private async Task<IActionResult> TerminateContractAsync(
            int id, TerminateContractViewModel model, bool submit)
        {
            var contract = await _context.EmployeeContracts
                .AsNoTracking()
                .Include(c => c.Employee)
                .Include(c => c.ContractType)
                .FirstOrDefaultAsync(c => c.ContractID == id);

            if (contract == null)
                return NotFound();

            var today = DateTime.Today;

            if (!contract.CanTerminate(today))
            {
                TempData["Error"] = "Chỉ được chấm dứt hợp đồng đang có hiệu lực.";
                return RedirectToAction(nameof(Details), new { id });
            }

            model.Contract = contract;
            if (!submit)
                return View(nameof(Terminate), model);

            var terminationDate = model.TerminationDate?.Date;
            if (terminationDate.HasValue &&
                (terminationDate.Value < contract.StartDate.Date ||
                 terminationDate.Value > today))
            {
                ModelState.AddModelError(nameof(model.TerminationDate),
                    "Ngày chấm dứt phải nằm trong khoảng từ ngày bắt đầu đến hôm nay.");
            }

            if (!ModelState.IsValid)
                return View(nameof(Terminate), model);

            try
            {
                var reason = model.TerminationReason!.Trim();
                var updatedAt = DateTime.UtcNow;
                var affected = await _context.EmployeeContracts
                    .Where(c => c.ContractID == id &&
                                c.Status == ContractStatus.Active &&
                                c.StartDate == contract.StartDate &&
                                c.EndDate == contract.EndDate &&
                                c.UpdatedAt == contract.UpdatedAt)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(c => c.Status, ContractStatus.Terminated)
                        .SetProperty(c => c.TerminationDate, terminationDate)
                        .SetProperty(c => c.TerminationReason, reason)
                        .SetProperty(c => c.UpdatedAt, updatedAt));

                if (affected == 0)
                    TempData["Error"] = "Hợp đồng đã thay đổi. Vui lòng kiểm tra lại.";
                else
                    TempData["Success"] = "Chấm dứt hợp đồng thành công.";
            }
            catch (System.Data.Common.DbException)
            {
                ModelState.AddModelError(string.Empty,
                    "Không thể chấm dứt hợp đồng. Vui lòng thử lại.");
                return View(nameof(Terminate), model);
            }

            return RedirectToAction(nameof(Details), new { id });
        }
    }

}
