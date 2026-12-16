using NhatTanHRM.Services;

using ClosedXML.Excel;
using DocumentFormat.OpenXml.Office2010.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Controllers
{

    public partial class EmployeeController : Controller
    {
        private readonly ApplicationDbContext _context;

        private readonly AdministrativeAddressService addresses;
        private readonly AdministrativeAddressPersistence addressPersistence;

        public EmployeeController(ApplicationDbContext context, AdministrativeAddressService addresses, AdministrativeAddressPersistence addressPersistence)
        {
            _context = context;
            this.addresses = addresses;
            this.addressPersistence = addressPersistence;
        }

        // HIỂN THỊ DANH SÁCH NHÂN VIÊN
        public async Task<IActionResult> Index(string? branchId = null, bool? active = null, string? keyword = null, int page = 1, int pageSize = 25)
        {
            if (!Request.Query.ContainsKey(nameof(active))) active ??= true;
            var ct = HttpContext.RequestAborted;
            var query = FilterEmployees(_context.Employees.AsNoTracking().Where(e => e.EmploymentStage != EmploymentStage.Probation), keyword, branchId, active);
            var paging = await PageInfo.CreateAsync(query, page, pageSize, ct);
            ViewBag.Pagination = paging;
            ViewBag.TotalEmployeeCount = paging.Total;
            ViewBag.SelectedBranchId = int.TryParse(branchId, out var branch) ? (int?)branch : null;
            ViewBag.SelectedBranchFilter = branchId;
            ViewBag.Keyword = keyword;
            ViewBag.ActiveFilter = active;
            ViewBag.Branches = await _context.Branches.AsNoTracking().InDisplayOrder().ToListAsync(ct);
            var employees = await query.Include(e => e.Branch).Include(e => e.Department).Include(e => e.Position)
                .OrderBy(e => e.EmployeeCode).ThenBy(e => e.EmployeeID).Skip(paging.Offset).Take(paging.PageSize).ToListAsync(ct);
            return View(employees);
        }

        private static IQueryable<Employee> FilterEmployees(IQueryable<Employee> query, string? keyword, string? branchId, bool? active)
        {
            query = query.Where(e => e.EmployeeCode != SystemWorkAccess.AdministratorEmployeeCode);
            if (active.HasValue) query = query.Where(e => e.isActive == active.Value);
            if (int.TryParse(branchId, out var branch)) query = query.Where(e => e.BranchID == branch);
            else if (branchId == "unassigned") query = query.Where(e => e.BranchID == null);
            if (!string.IsNullOrWhiteSpace(keyword)) {
                var term = keyword.Trim();
                query = query.Where(e => e.EmployeeCode.Contains(term) || (e.LastName + " " + e.FirstName).Contains(term) ||
                    (e.PhoneNumber ?? "").Contains(term) || e.Branch != null && e.Branch.BranchName.Contains(term) ||
                    e.Department != null && e.Department.DepartmentName.Contains(term) || e.Position != null && e.Position.PositionName.Contains(term));
            }
            return query;
        }

        // =====================================================
        // THÊM NHÂN VIÊN - GET
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var model = new EmployeeEditViewModel();

            model.Employee.EmployeeCode = await GenerateEmployeeCode();

            await LoadEditDropdowns(model);

            return View(model);
        }

        // =====================================================
        // THÊM NHÂN VIÊN - POST
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(EmployeeEditViewModel model)
        {
            model.Employee.EmployeeCode = await GenerateEmployeeCode();
            ModelState.Remove("Employee.EmployeeCode");
            if (!User.IsInRole("SuperAdmin") && await _context.Positions.AnyAsync(position =>
                position.PositionId == model.Employee.PositionID && position.CanApproveAllDepartments))
                return Forbid();
            // Kiểm tra mã nhân viên trùng
            bool exists = await _context.Employees.AnyAsync(e =>
                e.EmployeeCode == model.Employee.EmployeeCode);

            if (exists)
            {
                ModelState.AddModelError(
                    "Employee.EmployeeCode",
                    "Mã nhân viên đã tồn tại."
                );
            }

            // Kiểm tra CCCD, Email, số điện thoại trùng
            await ValidateDuplicateEmployeeData(model);
            await ValidateOrganizationSelections(model);

            addressPersistence.ValidateProfile(model.Profile, null, ModelState);
            if (!ModelState.IsValid)
            {
                await LoadEditDropdowns(model);
                return View(model);
            }

            // Tải ảnh đại diện
            string? avatarPath = null;

            try
            {
                avatarPath = await UploadAvatar(model.Avatar);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("Avatar", ex.Message);

                await LoadEditDropdowns(model);
                return View(model);
            }

            // TẠO NHÂN VIÊN
            var employee = new Employee
            {
                EmployeeCode = model.Employee.EmployeeCode,
                FirstName = model.Employee.FirstName,
                LastName = model.Employee.LastName,
                Gender = model.Employee.Gender,
                DateOfBirth = model.Employee.DateOfBirth,
                Email = model.Employee.Email,
                PhoneNumber = model.Employee.PhoneNumber,
                StartDate = model.Employee.StartDate,
                isActive = true,

                BranchID = model.Employee.BranchID,
                DepartmentID = model.Employee.DepartmentID,
                PositionID = model.Employee.PositionID
            };

            // TẠO HỒ SƠ CÁ NHÂN
            employee.Profile = new EmployeeProfile
            {
                Employee = employee,

                IdentityNumber = model.Profile.IdentityNumber,
                IdentityIssueDate = model.Profile.IdentityIssueDate,
                IdentityIssuePlace = model.Profile.IdentityIssuePlace,

                Nationality = model.Profile.Nationality,
                Ethnicity = model.Profile.Ethnicity,
                Religion = model.Profile.Religion,
                MaritalStatus = model.Profile.MaritalStatus,

                PermanentProvinceCode = model.Profile.PermanentProvinceCode,
                PermanentWardCode = model.Profile.PermanentWardCode,
                PermanentAddressDetail = model.Profile.PermanentAddressDetail,
                PermanentAddressSnapshot = model.Profile.PermanentAddressSnapshot,

                TemporaryProvinceCode = model.Profile.TemporaryProvinceCode,
                TemporaryWardCode = model.Profile.TemporaryWardCode,
                TemporaryAddressDetail = model.Profile.TemporaryAddressDetail,
                TemporaryAddressSnapshot = model.Profile.TemporaryAddressSnapshot,

                AvatarPath = avatarPath
            };
            if (HasSocialInsuranceData(model.SocialInsurance))
                employee.SocialInsurance = model.SocialInsurance;

            // LƯU NHÂN VIÊN TRƯỚC ĐỂ CÓ EMPLOYEE ID
            _context.Employees.Add(employee);
            await using (var codeLock = await EmployeeCodeAllocationLock.Acquire(_context, HttpContext.RequestAborted))
            {
                employee.EmployeeCode = await GenerateEmployeeCode();
                model.Employee.EmployeeCode = employee.EmployeeCode;
                await _context.SaveChangesAsync();
            }

            // LƯU QUÁ TRÌNH HỌC VẤN
            if (model.Educations != null)
            {
                foreach (var education in model.Educations)
                {
                    education.EducationID = 0;
                    education.EmployeeID = employee.EmployeeID;

                    _context.EmployeeEducations.Add(education);
                }
            }

            // LƯU NGƯỜI LIÊN HỆ KHẨN CẤP
            if (model.EmergencyContacts != null)
            {
                foreach (var contact in model.EmergencyContacts)
                {
                    contact.EmergencyContactID = 0;
                    contact.EmployeeID = employee.EmployeeID;

                    _context.EmployeeEmergencyContacts.Add(contact);
                }
            }

            // LƯU TÀI KHOẢN NGÂN HÀNG
            if (model.BankAccounts != null)
            {
                foreach (var bank in model.BankAccounts)
                {
                    bank.BankAccountID = 0;
                    bank.EmployeeID = employee.EmployeeID;

                    _context.EmployeeBankAccounts.Add(bank);
                }
            }

            // LƯU TÀI LIỆU ĐÍNH KÈM
            try
            {
                await SaveNewDocuments(model.NewDocuments, employee.EmployeeID);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("NewDocuments", ex.Message);

                model.Employee.EmployeeID = employee.EmployeeID;
                await LoadEditDropdowns(model);

                return View(model);
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Thêm nhân viên thành công!";

            return this.RecordSaved(employee.EmployeeID, RedirectToAction(nameof(Index)));
        }

        // =====================================================
        // SỬA NHÂN VIÊN - GET
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var employee = await _context.Employees
                .Include(e => e.Profile)
                .Include(e => e.SocialInsurance)
                .Include(e => e.Educations)
                .Include(e => e.EmergencyContacts)
                .Include(e => e.BankAccounts)
                .Include(e => e.Documents)
                .FirstOrDefaultAsync(e => e.EmployeeID == id);

            if (employee == null)
                return NotFound();

            var model = new EmployeeEditViewModel
            {
                Employee = employee,

                Profile = employee.Profile ?? new EmployeeProfile
                {
                    EmployeeID = employee.EmployeeID
                },
                SocialInsurance = employee.SocialInsurance ?? new EmployeeSocialInsurance
                {
                    EmployeeId = employee.EmployeeID
                },

                Educations = employee.Educations.ToList(),

                EmergencyContacts = employee.EmergencyContacts.ToList(),

                BankAccounts = employee.BankAccounts.ToList(),

                Documents = employee.Documents.ToList(),

                NewDocuments = new List<EmployeeDocumentUploadViewModel>()
            };

            await LoadEditDropdowns(model);

            return View(model);
        }

        // =====================================================
        // SỬA NHÂN VIÊN - POST
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            EmployeeEditViewModel model)
        {
            await using var emailTransaction = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            if (id != model.Employee.EmployeeID)
                return BadRequest();

            // KIỂM TRA MÃ NHÂN VIÊN TRÙNG
            bool exists = await _context.Employees.AnyAsync(e =>
                e.EmployeeCode == model.Employee.EmployeeCode &&
                e.EmployeeID != id);

            if (exists)
            {
                ModelState.AddModelError(
                    "Employee.EmployeeCode",
                    "Mã nhân viên đã tồn tại."
                );
            }

            // KIỂM TRA CCCD, EMAIL, SỐ ĐIỆN THOẠI TRÙNG
            await ValidateDuplicateEmployeeData(model, id);

            // LẤY NHÂN VIÊN VÀ TOÀN BỘ DỮ LIỆU LIÊN QUAN
            var employee = await _context.Employees
                .Include(e => e.Profile)
                .Include(e => e.SocialInsurance)
                .Include(e => e.Educations)
                .Include(e => e.EmergencyContacts)
                .Include(e => e.BankAccounts)
                .Include(e => e.Documents)
                .FirstOrDefaultAsync(e => e.EmployeeID == id);

            if (employee == null)
                return NotFound();

            // KIỂM TRA MODEL
            await ValidateOrganizationSelections(model, employee);
            if (!User.IsInRole("SuperAdmin") && await _context.Positions.AnyAsync(position =>
                (position.PositionId == employee.PositionID || position.PositionId == model.Employee.PositionID) &&
                position.CanApproveAllDepartments))
                return Forbid();
            addressPersistence.ValidateProfile(model.Profile, employee.Profile, ModelState);
            if (model.RemoveAvatar && model.Avatar is { Length: > 0 })
                ModelState.AddModelError("Avatar", "Chỉ chọn xóa ảnh hoặc tải ảnh thay thế trong một lần lưu.");
            if (!ModelState.IsValid)
            {
                model.Profile.AvatarPath = employee.Profile?.AvatarPath;
                model.Documents = employee.Documents.ToList();

                await LoadEditDropdowns(model);

                return View(model);
            }

            // =================================================
            // CẬP NHẬT THÔNG TIN NHÂN VIÊN
            // =================================================
            employee.EmployeeCode = model.Employee.EmployeeCode;
            employee.FirstName = model.Employee.FirstName;
            employee.LastName = model.Employee.LastName;
            employee.Gender = model.Employee.Gender;
            employee.DateOfBirth = model.Employee.DateOfBirth;
            employee.Email = model.Employee.Email;
            employee.PhoneNumber = model.Employee.PhoneNumber;
            employee.StartDate = model.Employee.StartDate;
            employee.isActive = model.Employee.isActive;

            employee.BranchID = model.Employee.BranchID;
            employee.DepartmentID = model.Employee.DepartmentID;
            employee.PositionID = model.Employee.PositionID;

            // =================================================
            // TẠO HOẶC CẬP NHẬT HỒ SƠ CÁ NHÂN
            // =================================================
            if (employee.Profile == null)
            {
                employee.Profile = new EmployeeProfile
                {
                    EmployeeID = employee.EmployeeID
                };

                _context.EmployeeProfiles.Add(employee.Profile);
            }

            employee.Profile.IdentityNumber = model.Profile.IdentityNumber;
            employee.Profile.IdentityIssueDate = model.Profile.IdentityIssueDate;
            employee.Profile.IdentityIssuePlace = model.Profile.IdentityIssuePlace;

            employee.Profile.Nationality = model.Profile.Nationality;
            employee.Profile.Ethnicity = model.Profile.Ethnicity;
            employee.Profile.Religion = model.Profile.Religion;
            employee.Profile.MaritalStatus = model.Profile.MaritalStatus;

            employee.Profile.PermanentProvinceCode =
                model.Profile.PermanentProvinceCode;

            employee.Profile.PermanentWardCode =
                model.Profile.PermanentWardCode;

            employee.Profile.PermanentAddressDetail =
                model.Profile.PermanentAddressDetail;

            employee.Profile.TemporaryProvinceCode =
                model.Profile.TemporaryProvinceCode;

            employee.Profile.TemporaryWardCode =
                model.Profile.TemporaryWardCode;

            employee.Profile.TemporaryAddressDetail =
                model.Profile.TemporaryAddressDetail;
            employee.Profile.PermanentAddressSnapshot = model.Profile.PermanentAddressSnapshot;
            employee.Profile.TemporaryAddressSnapshot = model.Profile.TemporaryAddressSnapshot;

            if (HasSocialInsuranceData(model.SocialInsurance))
            {
                employee.SocialInsurance ??= new EmployeeSocialInsurance { EmployeeId = employee.EmployeeID };
                employee.SocialInsurance.SocialInsuranceNumber = model.SocialInsurance.SocialInsuranceNumber?.Trim();
                employee.SocialInsurance.HealthInsuranceNumber = model.SocialInsurance.HealthInsuranceNumber?.Trim();
                employee.SocialInsurance.ParticipationDate = model.SocialInsurance.ParticipationDate;
                employee.SocialInsurance.InsuranceSalary = model.SocialInsurance.InsuranceSalary;
                employee.SocialInsurance.HospitalCode = model.SocialInsurance.HospitalCode?.Trim();
                employee.SocialInsurance.Note = model.SocialInsurance.Note?.Trim();
            }
            else if (employee.SocialInsurance is not null)
            {
                _context.EmployeeSocialInsurances.Remove(employee.SocialInsurance);
            }

            // =================================================
            // CẬP NHẬT ẢNH ĐẠI DIỆN
            // =================================================
            if (model.RemoveAvatar)
            {
                // Retain physical files referenced by historical requests and audit records.
                employee.Profile.AvatarPath = null;
            }
            else if (model.Avatar != null && model.Avatar.Length > 0)
            {
                try
                {
                    var newAvatarPath = await UploadAvatar(model.Avatar);

                    if (newAvatarPath != null)
                    {
                        employee.Profile.AvatarPath = newAvatarPath;
                    }
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError("Avatar", ex.Message);

                    model.Profile.AvatarPath = employee.Profile.AvatarPath;
                    model.Documents = employee.Documents.ToList();

                    await LoadEditDropdowns(model);

                    return View(model);
                }
            }

            // =================================================
            // CẬP NHẬT HỌC VẤN
            // =================================================
            var postedEducations = model.Educations
                ?? new List<EmployeeEducation>();

            var existingEducationIds = postedEducations
                .Where(e => e.EducationID > 0)
                .Select(e => e.EducationID)
                .ToHashSet();

            // Xóa các bản ghi không còn được gửi lên
            var removedEducations = employee.Educations
                .Where(e => !existingEducationIds.Contains(e.EducationID))
                .ToList();

            _context.EmployeeEducations.RemoveRange(removedEducations);

            foreach (var education in postedEducations)
            {
                if (education.EducationID > 0)
                {
                    var existing = employee.Educations
                        .FirstOrDefault(e =>
                            e.EducationID == education.EducationID);

                    if (existing == null)
                        continue;

                    existing.SchoolName = education.SchoolName;
                    existing.Major = education.Major;
                    existing.Degree = education.Degree;
                    existing.EducationLevel = education.EducationLevel;
                    existing.StartDate = education.StartDate;
                    existing.EndDate = education.EndDate;
                    existing.Description = education.Description;
                }
                else
                {
                    education.EducationID = 0;
                    education.EmployeeID = employee.EmployeeID;

                    _context.EmployeeEducations.Add(education);
                }
            }

            // =================================================
            // CẬP NHẬT NGƯỜI LIÊN HỆ KHẨN CẤP
            // =================================================
            var postedContacts = model.EmergencyContacts
                ?? new List<EmployeeEmergencyContact>();

            var existingContactIds = postedContacts
                .Where(c => c.EmergencyContactID > 0)
                .Select(c => c.EmergencyContactID)
                .ToHashSet();

            var removedContacts = employee.EmergencyContacts
                .Where(c => !existingContactIds.Contains(c.EmergencyContactID))
                .ToList();

            _context.EmployeeEmergencyContacts.RemoveRange(removedContacts);

            foreach (var contact in postedContacts)
            {
                if (contact.EmergencyContactID > 0)
                {
                    var existing = employee.EmergencyContacts
                        .FirstOrDefault(c =>
                            c.EmergencyContactID == contact.EmergencyContactID);

                    if (existing == null)
                        continue;

                    existing.FullName = contact.FullName;
                    existing.Relationship = contact.Relationship;
                    existing.PhoneNumber = contact.PhoneNumber;
                    existing.DateOfBirth = contact.DateOfBirth;
                    existing.Address = contact.Address;
                    existing.Note = contact.Note;
                }
                else
                {
                    contact.EmergencyContactID = 0;
                    contact.EmployeeID = employee.EmployeeID;

                    _context.EmployeeEmergencyContacts.Add(contact);
                }
            }

            // =================================================
            // CẬP NHẬT TÀI KHOẢN NGÂN HÀNG
            // =================================================
            var postedBanks = model.BankAccounts
                ?? new List<EmployeeBankAccount>();

            var existingBankIds = postedBanks
                .Where(b => b.BankAccountID > 0)
                .Select(b => b.BankAccountID)
                .ToHashSet();

            var removedBanks = employee.BankAccounts
                .Where(b => !existingBankIds.Contains(b.BankAccountID))
                .ToList();

            _context.EmployeeBankAccounts.RemoveRange(removedBanks);

            foreach (var bank in postedBanks)
            {
                if (bank.BankAccountID > 0)
                {
                    var existing = employee.BankAccounts
                        .FirstOrDefault(b =>
                            b.BankAccountID == bank.BankAccountID);

                    if (existing == null)
                        continue;

                    existing.BankName = bank.BankName;
                    existing.AccountNumber = bank.AccountNumber;
                    existing.AccountHolder = bank.AccountHolder;
                    existing.BranchName = bank.BranchName;
                    existing.IsPrimary = bank.IsPrimary;
                    existing.IsActive = bank.IsActive;
                    existing.Note = bank.Note;
                }
                else
                {
                    bank.BankAccountID = 0;
                    bank.EmployeeID = employee.EmployeeID;

                    _context.EmployeeBankAccounts.Add(bank);
                }
            }

            // =================================================
            // TẢI TÀI LIỆU MỚI
            // =================================================
            try
            {
                await SaveNewDocuments(
                    model.NewDocuments,
                    employee.EmployeeID
                );
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("NewDocuments", ex.Message);

                model.Profile.AvatarPath = employee.Profile.AvatarPath;
                model.Documents = employee.Documents.ToList();

                await LoadEditDropdowns(model);

                return View(model);
            }

            var emailSync = HttpContext.RequestServices.GetRequiredService<EmployeeAccountEmailService>();
            if (await emailSync.SetFromEmployeeAsync(employee, HttpContext.RequestAborted) is { } emailError)
            {
                ModelState.AddModelError("Employee.Email", emailError);
                model.Profile.AvatarPath = employee.Profile.AvatarPath;
                model.Documents = employee.Documents.ToList();
                await LoadEditDropdowns(model);
                return View(model);
            }
            await _context.SaveChangesAsync();
            await emailTransaction.CommitAsync();
            await emailSync.RefreshSelfAfterCommitAsync();

            TempData["Success"] =
                "Cập nhật thông tin nhân viên thành công!";

            return this.RecordSaved(employee.EmployeeID, RedirectToAction(nameof(Index)));
        }

        // =====================================================
        // XÓA NHÂN VIÊN - GET
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var employee = await _context.Employees
                .Include(e => e.Branch)
                .Include(e => e.Department)
                .Include(e => e.Position)
                .Include(e => e.SocialInsurance)
                .FirstOrDefaultAsync(e => e.EmployeeID == id);

            if (employee == null)
                return NotFound();

            return View(employee);
        }

        // =====================================================
        // XÓA NHÂN VIÊN - POST
        // =====================================================
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var employee = await _context.Employees.FindAsync(id);

            if (employee == null)
                return NotFound();

            bool hasAccount = await _context.Users
                .AnyAsync(u => u.EmployeeID == id);

            if (hasAccount)
            {
                TempData["Error"] =
                    "Không thể xóa nhân viên đang liên kết với tài khoản đăng nhập!";

                return RedirectToAction(nameof(Index));
            }

            if (await _context.WorkSchedules.AnyAsync(s => s.EmployeeId == id))
            {
                TempData["Error"] = "Không thể xóa nhân viên đã có lịch làm việc.";
                return RedirectToAction(nameof(Index));
            }

            using (var references = _context.SuspendAuthorizationScopeV2())
            {
                if (await _context.ScheduleReviewItems.AnyAsync(i => i.EmployeeId == id) ||
                    await _context.NewsRecipients.AnyAsync(r => r.EmployeeId == id) ||
                    await _context.CandidateApplicants.AnyAsync(c => c.ConvertedEmployeeId == id))
                {
                    TempData["Error"] = "Không thể xóa nhân viên đang được tham chiếu trong lịch gửi duyệt, bản tin hoặc hồ sơ tuyển dụng.";
                    return RedirectToAction(nameof(Index));
                }
            }
            _context.Employees.Remove(employee);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Xóa nhân viên thành công!";

            return RedirectToAction(nameof(Index));
        }

        // =====================================================
        // NẠP DANH SÁCH DROPDOWN
        // =====================================================
        private async Task LoadEditDropdowns(EmployeeEditViewModel model)
        {
            model.Branches = await _context.Branches
                .Where(b => b.isActive || b.BranchId == model.Employee.BranchID)
                .InDisplayOrder()
                .Select(b => new SelectListItem
                {
                    Value = b.BranchId.ToString(),
                    Text = b.BranchName,
                    Selected = b.BranchId == model.Employee.BranchID
                })
                .ToListAsync();

            model.Departments = await _context.Departments
                .Where(d => d.isActive || d.DepartmentId == model.Employee.DepartmentID)
                .OrderBy(d => d.DepartmentName)
                .Select(d => new SelectListItem
                {
                    Value = d.DepartmentId.ToString(),
                    Text = d.DepartmentName,
                    Selected = d.DepartmentId == model.Employee.DepartmentID
                })
                .ToListAsync();

            model.Positions = await _context.Positions
                .Where(p => p.isActive || p.PositionId == model.Employee.PositionID)
                .OrderBy(p => p.PositionName)
                .Select(p => new SelectListItem
                {
                    Value = p.PositionId.ToString(),
                    Text = p.PositionName,
                    Selected = p.PositionId == model.Employee.PositionID
                })
                .ToListAsync();

        }

        // =====================================================
        // LẤY DANH SÁCH PHƯỜNG / XÃ
        // =====================================================
        [HttpGet]
        public IActionResult GetWards(string provinceCode)
        {
            return Json(addresses.Wards(provinceCode).Select(w => new { value = w.Code, text = w.FullName }));
        }


        // =====================================================
        // XÓA TÀI LIỆU NHÂN VIÊN
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDocument(
            int employeeId,
            int documentId)
        {
            // Kiểm tra tài liệu có thuộc nhân viên này không
            var document = await _context.EmployeeDocuments
                .FirstOrDefaultAsync(d =>
                    d.DocumentID == documentId &&
                    d.EmployeeID == employeeId);

            if (document == null)
            {
                TempData["Error"] = "Không tìm thấy tài liệu cần xóa.";
                return RedirectToAction(nameof(Edit), new { id = employeeId });
            }

            // Lưu đường dẫn file trước khi xóa bản ghi
            var filePath = document.FilePath;

            // Xóa thông tin tài liệu trong database
            _context.EmployeeDocuments.Remove(document);

            await _context.SaveChangesAsync();

            // Xóa file vật lý trên máy chủ
            if (!string.IsNullOrWhiteSpace(filePath))
            {
                const string uploadPrefix = "/uploads/employee-documents/";

                if (filePath.StartsWith(
                    uploadPrefix,
                    StringComparison.OrdinalIgnoreCase))
                {
                    var fileName = Path.GetFileName(filePath);

                    var physicalPath = Path.Combine(
                        Directory.GetCurrentDirectory(),
                        "wwwroot",
                        "uploads",
                        "employee-documents",
                        fileName
                    );

                    if (System.IO.File.Exists(physicalPath))
                    {
                        System.IO.File.Delete(physicalPath);
                    }
                }
            }

            TempData["Success"] = "Xóa tài liệu thành công!";
            if (Request.Headers["X-Record-Modal"] == "1") return Json(new { success = true, deletedDocumentId = documentId });

            return RedirectToAction(nameof(Edit), new { id = employeeId });
        }

        // =====================================================
        // XUẤT DANH SÁCH NHÂN VIÊN RA EXCEL
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> ExportToExcel(string? keyword, string? branchId = null, bool? active = null, bool probation = false)
        {
            // Lấy danh sách nhân viên
            var query = _context.Employees
                .Include(e => e.Branch)
                .Include(e => e.Department)
                .Include(e => e.Position)
                .Include(e => e.Profile)
                .AsNoTracking()
                .AsQueryable();

            query = FilterEmployees(query.Where(e => probation ? e.EmploymentStage == EmploymentStage.Probation : e.EmploymentStage != EmploymentStage.Probation), keyword, branchId, active);

            var employees = await query
                .OrderBy(e => e.EmployeeCode)
                .ToListAsync();

            using var workbook = new XLWorkbook();

            var worksheet = workbook.Worksheets.Add("Danh sách nhân viên");

            // Tiêu đề
            worksheet.Cell(1, 1).Value = "DANH SÁCH NHÂN VIÊN";

            worksheet.Range(1, 1, 1, 13).Merge();

            var title = worksheet.Range(1, 1, 1, 13);

            title.Style.Font.Bold = true;
            title.Style.Font.FontSize = 16;
            title.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            title.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            worksheet.Row(1).Height = 30;

            // Tiêu đề cột
            string[] headers =
            {
        "STT",
        "Mã nhân viên",
        "Họ và tên",
        "Giới tính",
        "Ngày sinh",
        "Số điện thoại",
        "Email",
        "Chi nhánh",
        "Phòng ban",
        "Chức vụ",
        "Trạng thái",
        "Địa chỉ thường trú",
        "Địa chỉ tạm trú"
    };

            for (int i = 0; i < headers.Length; i++)
            {
                worksheet.Cell(3, i + 1).Value = headers[i];
            }

            var headerRange = worksheet.Range(3, 1, 3, 13);

            headerRange.Style.Font.Bold = true;
            headerRange.Style.Fill.BackgroundColor =
                XLColor.LightGray;

            headerRange.Style.Alignment.Horizontal =
                XLAlignmentHorizontalValues.Center;

            headerRange.Style.Alignment.Vertical =
                XLAlignmentVerticalValues.Center;

            headerRange.Style.Border.OutsideBorder =
                XLBorderStyleValues.Thin;

            headerRange.Style.Border.InsideBorder =
                XLBorderStyleValues.Thin;

            // Dữ liệu nhân viên
            int row = 4;
            int stt = 1;

            foreach (var employee in employees)
            {
                worksheet.Cell(row, 1).Value = stt;
                worksheet.Cell(row, 2).Value = employee.EmployeeCode;
                worksheet.Cell(row, 3).Value =
                    $"{employee.LastName} {employee.FirstName}";

                worksheet.Cell(row, 4).Value =
                    employee.Gender ? "Nam" : "Nữ";

                worksheet.Cell(row, 5).Value =
                    string.Format("{0:dd/MM/yyyy}", employee.DateOfBirth);

                worksheet.Cell(row, 6).Value =
                    employee.PhoneNumber ?? "";

                worksheet.Cell(row, 7).Value =
                    employee.Email ?? "";

                worksheet.Cell(row, 8).Value =
                    employee.Branch?.BranchName ?? "";

                worksheet.Cell(row, 9).Value =
                    employee.Department?.DepartmentName ?? "";

                worksheet.Cell(row, 10).Value =
                    employee.Position?.PositionName ?? "";

                worksheet.Cell(row, 11).Value =
                    employee.isActive ? "Đang làm việc" : "Đã nghỉ việc";

                worksheet.Cell(row, 12).Value = employee.Profile?.PermanentFullAddress ?? "";
                worksheet.Cell(row, 13).Value = employee.Profile?.TemporaryFullAddress ?? "";
                row++;
                stt++;
            }

            // Định dạng bảng dữ liệu
            if (row > 4)
            {
                var dataRange = worksheet.Range(3, 1, row - 1, 13);

                dataRange.Style.Border.OutsideBorder =
                    XLBorderStyleValues.Thin;

                dataRange.Style.Border.InsideBorder =
                    XLBorderStyleValues.Thin;

                worksheet.Range(4, 1, row - 1, 1)
                    .Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                worksheet.Range(4, 4, row - 1, 4)
                    .Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;

                worksheet.Range(4, 11, row - 1, 11)
                    .Style.Alignment.Horizontal =
                    XLAlignmentHorizontalValues.Center;
            }

            // Tự động điều chỉnh độ rộng cột
            worksheet.Columns().AdjustToContents();

            // Cố định hàng tiêu đề
            worksheet.SheetView.FreezeRows(3);

            // Bật bộ lọc Excel
            worksheet.Range(3, 1, Math.Max(3, row - 1), 13)
                .SetAutoFilter();

            // Xuất file
            using var stream = new MemoryStream();

            workbook.SaveAs(stream);

            var fileName =
                $"DanhSachNhanVien_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName
            );
        }

        // =====================================================
        // UPLOAD ẢNH ĐẠI DIỆN
        // =====================================================
        private async Task<string?> UploadAvatar(IFormFile? avatar)
        {
            if (avatar == null || avatar.Length == 0)
                return null;

            var allowedExtensions = new[]
            {
                ".jpg", ".jpeg", ".png", ".webp"
            };

            var extension =
                Path.GetExtension(avatar.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(extension))
            {
                throw new InvalidOperationException(
                    "Chỉ chấp nhận file JPG, JPEG, PNG hoặc WEBP."
                );
            }

            if (avatar.Length > 5 * 1024 * 1024)
            {
                throw new InvalidOperationException(
                    "Ảnh không được vượt quá 5MB."
                );
            }

            var fileName = $"{Guid.NewGuid()}{extension}";

            var uploadFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "employees"
            );

            Directory.CreateDirectory(uploadFolder);

            var filePath = Path.Combine(uploadFolder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await avatar.CopyToAsync(stream);
            }

            return "/uploads/employees/" + fileName;
        }

        // =====================================================
        // UPLOAD TÀI LIỆU NHÂN VIÊN
        // =====================================================
        private async Task SaveNewDocuments(
            List<EmployeeDocumentUploadViewModel>? documents,
            int employeeId)
        {
            if (documents == null || documents.Count == 0)
                return;

            var allowedExtensions = new[]
            {
                ".pdf",
                ".jpg",
                ".jpeg",
                ".png",
                ".doc",
                ".docx",
                ".xls",
                ".xlsx"
            };

            var uploadFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "employee-documents"
            );

            Directory.CreateDirectory(uploadFolder);

            foreach (var item in documents)
            {
                // Bỏ qua mục không có tên và loại tài liệu
                if (string.IsNullOrWhiteSpace(item.DocumentName) ||
                    string.IsNullOrWhiteSpace(item.DocumentType))
                {
                    continue;
                }

                string? savedFileName = null;
                string? savedFilePath = null;
                string? contentType = null;
                long fileSize = 0;

                if (item.File != null && item.File.Length > 0)
                {
                    var extension =
                        Path.GetExtension(item.File.FileName).ToLowerInvariant();

                    if (!allowedExtensions.Contains(extension))
                    {
                        throw new InvalidOperationException(
                            $"Tệp {item.File.FileName} không đúng định dạng cho phép."
                        );
                    }

                    // Giới hạn mỗi tài liệu 10MB
                    if (item.File.Length > 10 * 1024 * 1024)
                    {
                        throw new InvalidOperationException(
                            $"Tệp {item.File.FileName} vượt quá dung lượng 10MB."
                        );
                    }

                    savedFileName =
                        $"{Guid.NewGuid()}{extension}";

                    var physicalPath = Path.Combine(
                        uploadFolder,
                        savedFileName
                    );

                    using (var stream = new FileStream(
                        physicalPath,
                        FileMode.Create))
                    {
                        await item.File.CopyToAsync(stream);
                    }

                    savedFilePath =
                        "/uploads/employee-documents/" + savedFileName;

                    contentType = item.File.ContentType;
                    fileSize = item.File.Length;
                }

                var document = new EmployeeDocument
                {
                    EmployeeID = employeeId,

                    DocumentName = item.DocumentName,
                    DocumentType = item.DocumentType,

                    FileName = item.File != null
                        ? Path.GetFileName(item.File.FileName)
                        : string.Empty,

                    FilePath = savedFilePath ?? string.Empty,
                    ContentType = contentType,
                    FileSize = fileSize,

                    UploadDate = DateTime.Now,
                    Description = item.Description
                };

                _context.EmployeeDocuments.Add(document);
            }
        }


        private async Task ValidateOrganizationSelections(EmployeeEditViewModel model, Employee? saved = null)
        {
            var savedBranch = saved?.BranchID;
            var savedDepartment = saved?.DepartmentID;
            var savedPosition = saved?.PositionID;
            if (model.Employee.BranchID is int branch && !await _context.Branches.AnyAsync(b =>
                b.BranchId == branch && (b.isActive || savedBranch == branch)))
                ModelState.AddModelError("Employee.BranchID", "Chi nhánh không tồn tại hoặc đã ngừng hoạt động.");
            if (model.Employee.DepartmentID is int department && !await _context.Departments.AnyAsync(d =>
                d.DepartmentId == department && (d.isActive || savedDepartment == department)))
                ModelState.AddModelError("Employee.DepartmentID", "Phòng ban không tồn tại hoặc đã ngừng hoạt động.");
            if (model.Employee.PositionID is int position && !await _context.Positions.AnyAsync(p =>
                p.PositionId == position && (p.isActive || savedPosition == position)))
                ModelState.AddModelError("Employee.PositionID", "Chức vụ không tồn tại hoặc đã ngừng hoạt động.");
        }

        private async Task ValidateDuplicateEmployeeData(
            EmployeeEditViewModel model,
            int? employeeId = null)
        {
            // Chuẩn hóa dữ liệu
            model.Profile.IdentityNumber =
                model.Profile.IdentityNumber?.Trim();

            model.Employee.Email =
                model.Employee.Email?.Trim();
            if (employeeId.HasValue && await HttpContext.RequestServices.GetRequiredService<EmployeeAccountEmailService>()
                .ValidateEmployeeAsync(employeeId.Value, model.Employee.Email, HttpContext.RequestAborted) is { } emailError)
                ModelState.AddModelError("Employee.Email", emailError);

            model.Employee.PhoneNumber =
                model.Employee.PhoneNumber?.Trim();

            // 1. Kiểm tra CCCD trùng
            if (!string.IsNullOrWhiteSpace(model.Profile.IdentityNumber))
            {
                var identityNumber = model.Profile.IdentityNumber;

                bool identityExists = await _context.EmployeeProfiles
                    .AnyAsync(p =>
                        p.IdentityNumber == identityNumber &&
                        (employeeId == null || p.EmployeeID != employeeId));

                if (identityExists)
                {
                    ModelState.AddModelError(
                        "Profile.IdentityNumber",
                        "Số CCCD/CMND này đã được sử dụng bởi nhân viên khác.");
                }
            }

            // 2. Kiểm tra Email trùng
            if (!string.IsNullOrWhiteSpace(model.Employee.Email))
            {
                var email = model.Employee.Email.ToLower();

                bool emailExists = await _context.Employees
                    .AnyAsync(e =>
                        e.Email != null &&
                        e.Email.ToLower() == email &&
                        (employeeId == null || e.EmployeeID != employeeId));

                if (emailExists)
                {
                    ModelState.AddModelError(
                        "Employee.Email",
                        "Email này đã được sử dụng bởi nhân viên khác.");
                }
            }

            // 3. Kiểm tra số điện thoại trùng
            if (!string.IsNullOrWhiteSpace(model.Employee.PhoneNumber))
            {
                var phoneNumber = model.Employee.PhoneNumber;

                bool phoneExists = await _context.Employees
                    .AnyAsync(e =>
                        e.PhoneNumber == phoneNumber &&
                        (employeeId == null || e.EmployeeID != employeeId));

                if (phoneExists)
                {
                    ModelState.AddModelError(
                        "Employee.PhoneNumber",
                        "Số điện thoại này đã được sử dụng bởi nhân viên khác.");
                }
            }
        }

        private static bool HasSocialInsuranceData(EmployeeSocialInsurance? insurance) => insurance is not null &&
            !string.IsNullOrWhiteSpace(insurance.SocialInsuranceNumber) ||
            insurance is not null && !string.IsNullOrWhiteSpace(insurance.HealthInsuranceNumber) ||
            insurance?.ParticipationDate is not null || insurance?.InsuranceSalary is not null ||
            !string.IsNullOrWhiteSpace(insurance?.HospitalCode) || !string.IsNullOrWhiteSpace(insurance?.Note);


        private async Task<string> GenerateEmployeeCode()
        {
            return await BusinessCodeGenerator.NextAsync(_context.Employees.IgnoreQueryFilters().Select(e => e.EmployeeCode), "NV", 6);
        }
    }
}
