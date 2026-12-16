using NhatTanHRM.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace NhatTanHRM.Controllers
{

    public partial class MyProfileController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration configuration;
        private readonly ApprovalWorkflowService workflow;
        private readonly AdministrativeAddressPersistence addressPersistence;

        public MyProfileController(
             ApplicationDbContext context,
             UserManager<ApplicationUser> userManager,
             IWebHostEnvironment environment,
             IConfiguration configuration,
             ApprovalWorkflowService workflow, AdministrativeAddressPersistence addressPersistence)
        {
            _context = context;
            _userManager = userManager;
            _environment = environment;
            this.configuration = configuration;
            this.workflow = workflow;
            this.addressPersistence = addressPersistence;
        }

        // Lấy EmployeeID của tài khoản đang đăng nhập
        private async Task<int?> GetCurrentEmployeeID()
        {
            var currentUser = await _userManager.GetUserAsync(User);

            return currentUser?.EmployeeID;
        }

        // GET: MyProfile/Index
        public async Task<IActionResult> Index()
        {
            var employeeID = await GetCurrentEmployeeID();

            if (!employeeID.HasValue)
            {
                return View("NotLinked");
            }

            var employee = await _context.Employees
                .AsNoTracking()
                .Include(e => e.Branch)
                .Include(e => e.Department)
                .Include(e => e.Position)
                  .Include(e => e.Profile)
                .Include(e => e.Educations)
                .Include(e => e.EmergencyContacts)
                .Include(e => e.BankAccounts)
                .Include(e => e.Documents)
                .FirstOrDefaultAsync(e =>
                    e.EmployeeID == employeeID.Value);

            if (employee == null)
            {
                return NotFound("Không tìm thấy hồ sơ nhân viên.");
            }

            return View(employee);
        }

        [HttpGet]
        public async Task<IActionResult> RequestChange()
        {
            var employeeID = await GetCurrentEmployeeID();

            if (employeeID == null)
                return NotFound("Tài khoản chưa được liên kết với nhân viên.");

            var employee = await _context.Employees
                .Include(e => e.Branch)
                .Include(e => e.Department)
                .Include(e => e.Position)
                  .Include(e => e.Profile)
                .Include(e => e.Educations)
                .Include(e => e.EmergencyContacts)
                .Include(e => e.BankAccounts)
                .Include(e => e.Documents)
                .FirstOrDefaultAsync(e => e.EmployeeID == employeeID);

            if (employee == null)
                return NotFound();

            var model = new EmployeeChangeRequestViewModel
            {
                Employee = employee,
                Profile = employee.Profile ?? new EmployeeProfile
                {
                    EmployeeID = employee.EmployeeID
                },

                Educations = employee.Educations.ToList(),
                EmergencyContacts = employee.EmergencyContacts.ToList(),
                BankAccounts = employee.BankAccounts.ToList(),
                Documents = employee.Documents.ToList(),

                Branches = await _context.Branches
                    .Where(x => x.isActive).InDisplayOrder()
                    .Select(x => new SelectListItem
                    {
                        Value = x.BranchId.ToString(),
                        Text = x.BranchName
                    }).ToListAsync(),

                Departments = await _context.Departments
                    .Where(x => x.isActive)
                    .Select(x => new SelectListItem
                    {
                        Value = x.DepartmentId.ToString(),
                        Text = x.DepartmentName
                    }).ToListAsync(),

                Positions = await _context.Positions
                    .Where(x => x.isActive)
                    .Select(x => new SelectListItem
                    {
                        Value = x.PositionId.ToString(),
                        Text = x.PositionName
                    }).ToListAsync(),


            };

            return View(model);
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestChange(EmployeeChangeRequestViewModel model)
        {
            var employeeID = await GetCurrentEmployeeID();

            if (!employeeID.HasValue)
                return NotFound("Tài khoản chưa được liên kết với nhân viên.");

            // Lấy hồ sơ chính thức từ database
            var employee = await _context.Employees
                .Include(e => e.Profile)
                .Include(e => e.Educations)
                .Include(e => e.EmergencyContacts)
                .Include(e => e.BankAccounts)
                .Include(e => e.Documents)
                .FirstOrDefaultAsync(e => e.EmployeeID == employeeID.Value);

            if (employee == null)
                return NotFound("Không tìm thấy hồ sơ nhân viên.");

            // Tạo yêu cầu thay đổi mới
            var request = new EmployeeChangeRequest
            {
                EmployeeID = employee.EmployeeID,
                RequestDate = DateTime.Now,
                Status = "Pending"
            };

            // Hàm thêm chi tiết thay đổi
            void AddChange(string fieldKey, object? oldValue, object? newValue)
            {
                var oldJson = JsonSerializer.Serialize(oldValue);
                var newJson = JsonSerializer.Serialize(newValue);

                if (oldJson == newJson)
                    return;

                request.Details.Add(new EmployeeChangeRequestDetail
                {
                    FieldKey = fieldKey,
                    OldValue = oldJson,
                    NewValue = newJson
                });
            }

            // =====================================
            // 1. THÔNG TIN CÁ NHÂN NHÂN VIÊN
            // =====================================

            // Các thông tin cá nhân được phép đề xuất thay đổi
            AddChange(
                "LastName",
                employee.LastName,
                model.Employee.LastName?.Trim());

            AddChange(
                "FirstName",
                employee.FirstName,
                model.Employee.FirstName?.Trim());

            AddChange(
                "Gender",
                employee.Gender,
                model.Employee.Gender);

            AddChange(
                "DateOfBirth",
                employee.DateOfBirth,
                model.Employee.DateOfBirth);

            AddChange(
                "Email",
                employee.Email,
                model.Employee.Email?.Trim());

            AddChange(
                "PhoneNumber",
                employee.PhoneNumber,
                model.Employee.PhoneNumber?.Trim());

            // =====================================
            // 2. HỒ SƠ CÁ NHÂN
            // =====================================

            var oldProfile = employee.Profile ?? new EmployeeProfile
            {
                EmployeeID = employee.EmployeeID
            };

            var newProfile = model.Profile ?? new EmployeeProfile();
            var addressState = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
            addressPersistence.ValidateProfile(newProfile, oldProfile, addressState);
            foreach (var entry in addressState)
                foreach (var error in entry.Value.Errors) ModelState.AddModelError(entry.Key, error.ErrorMessage);
            if (!addressState.IsValid)
            {
                model.Documents = employee.Documents.ToList();
                await LoadRequestSelections(model);
                return View(model);
            }

            AddChange("Nationality", oldProfile.Nationality, newProfile.Nationality);
            AddChange("Ethnicity", oldProfile.Ethnicity, newProfile.Ethnicity);
            AddChange("Religion", oldProfile.Religion, newProfile.Religion);
            AddChange("MaritalStatus", oldProfile.MaritalStatus, newProfile.MaritalStatus);

            // =====================================
            // 3. GIẤY TỜ VÀ ĐỊA CHỈ
            // =====================================

            AddChange("IdentityNumber", oldProfile.IdentityNumber, newProfile.IdentityNumber);
            AddChange("IdentityIssueDate", oldProfile.IdentityIssueDate, newProfile.IdentityIssueDate);
            AddChange("IdentityIssuePlace", oldProfile.IdentityIssuePlace, newProfile.IdentityIssuePlace);

            AddChange("PermanentProvinceCode", oldProfile.PermanentProvinceCode, newProfile.PermanentProvinceCode);
            AddChange("PermanentWardCode", oldProfile.PermanentWardCode, newProfile.PermanentWardCode);
            AddChange("PermanentAddressDetail", oldProfile.PermanentAddressDetail, newProfile.PermanentAddressDetail);

            AddChange("TemporaryProvinceCode", oldProfile.TemporaryProvinceCode, newProfile.TemporaryProvinceCode);
            AddChange("TemporaryWardCode", oldProfile.TemporaryWardCode, newProfile.TemporaryWardCode);
            AddChange("TemporaryAddressDetail", oldProfile.TemporaryAddressDetail, newProfile.TemporaryAddressDetail);
            AddChange("Profile.PermanentAddressSnapshot", oldProfile.PermanentAddressSnapshot, newProfile.PermanentAddressSnapshot);
            AddChange("Profile.TemporaryAddressSnapshot", oldProfile.TemporaryAddressSnapshot, newProfile.TemporaryAddressSnapshot);

            // =====================================
            // 4. HỌC VẤN
            // =====================================

            // =====================================
            // 4. HỌC VẤN
            // =====================================

            foreach (var item in model.Educations)
            {
                // Học vấn mới
                if (item.EducationID == 0)
                {
                    AddChange(
                        "Education.Add",
                        null,
                        new
                        {
                            item.SchoolName,
                            item.Major,
                            item.Degree,
                            item.EducationLevel,
                            item.StartDate,
                            item.EndDate,
                            item.Description
                        });

                    continue;
                }

                // Tìm bản ghi học vấn cũ
                var oldItem = employee.Educations
                    .FirstOrDefault(x => x.EducationID == item.EducationID);

                if (oldItem == null)
                    continue;

                // Chỉ so sánh nội dung, không so sánh ID
                AddChange(
                    $"Education.{item.EducationID}",
                    new
                    {
                        oldItem.SchoolName,
                        oldItem.Major,
                        oldItem.Degree,
                        oldItem.EducationLevel,
                        oldItem.StartDate,
                        oldItem.EndDate,
                        oldItem.Description
                    },
                    new
                    {
                        item.SchoolName,
                        item.Major,
                        item.Degree,
                        item.EducationLevel,
                        item.StartDate,
                        item.EndDate,
                        item.Description
                    });
            }

            // =====================================
            // 5. LIÊN HỆ KHẨN CẤP
            // =====================================

            // So sánh từng người thân
            var oldContacts = employee.EmergencyContacts.ToList();

            foreach (var contact in model.EmergencyContacts)
            {
                // Bản ghi mới: chưa có EmergencyContactID trong database
                if (contact.EmergencyContactID == 0)
                {
                    request.Details.Add(new EmployeeChangeRequestDetail
                    {
                        FieldKey = "EmergencyContact.Add",
                        OldValue = null,
                        NewValue = JsonSerializer.Serialize(new
                        {
                            contact.FullName,
                            contact.Relationship,
                            contact.DateOfBirth,
                            contact.PhoneNumber,
                            contact.Address,
                            contact.Note
                        })
                    });

                    continue;
                }

                // Bản ghi cũ: tìm dữ liệu tương ứng trong database
                var oldContact = oldContacts.FirstOrDefault(
                    x => x.EmergencyContactID == contact.EmergencyContactID);

                if (oldContact == null)
                    continue;

                AddChange(
                    $"EmergencyContact.{contact.EmergencyContactID}",
                    new
                    {
                        oldContact.FullName,
                        oldContact.Relationship,
                        oldContact.DateOfBirth,
                        oldContact.PhoneNumber,
                        oldContact.Address,
                        oldContact.Note
                    },
                    new
                    {
                        contact.FullName,
                        contact.Relationship,
                        contact.DateOfBirth,
                        contact.PhoneNumber,
                        contact.Address,
                        contact.Note
                    }
                );
            }

            // =====================================
            // 6. TÀI KHOẢN NGÂN HÀNG
            // =====================================

            // =====================================
            // 6. TÀI KHOẢN NGÂN HÀNG
            // =====================================

            foreach (var item in model.BankAccounts)
            {
                // Tài khoản ngân hàng mới
                if (item.BankAccountID == 0)
                {
                    AddChange(
                        "BankAccount.Add",
                        null,
                        new
                        {
                            item.BankName,
                            item.AccountNumber,
                            item.AccountHolder,
                            item.BranchName,
                            item.IsPrimary,
                            item.IsActive,
                            item.Note
                        });

                    continue;
                }

                // Tìm tài khoản cũ
                var oldItem = employee.BankAccounts
                    .FirstOrDefault(x => x.BankAccountID == item.BankAccountID);

                if (oldItem == null)
                    continue;

                // Chỉ so sánh các trường dữ liệu
                AddChange(
                    $"BankAccount.{item.BankAccountID}",
                    new
                    {
                        oldItem.BankName,
                        oldItem.AccountNumber,
                        oldItem.AccountHolder,
                        oldItem.BranchName,
                        oldItem.IsPrimary,
                        oldItem.IsActive,
                        oldItem.Note
                    },
                    new
                    {
                        item.BankName,
                        item.AccountNumber,
                        item.AccountHolder,
                        item.BranchName,
                        item.IsPrimary,
                        item.IsActive,
                        item.Note
                    });
            }

            // =====================================
            // 7. TÀI LIỆU MỚI CHỜ DUYỆT
            // =====================================

            async Task<IActionResult> FileError(string message)
            {
                ModelState.AddModelError("", message);
                model.Profile ??= new EmployeeProfile();
                model.Profile.AvatarPath = oldProfile.AvatarPath;
                model.Documents = employee.Documents.ToList();
                await LoadRequestSelections(model);
                return View(model);
            }
            var pendingDocuments = (model.NewDocuments ?? [])
                .Where(x => x.File != null && x.File.Length > 0)
                .ToList();

            try
            {
                if (model.Avatar is not null) throw new RequestRuleException("Đổi ảnh đại diện trực tiếp tại Hồ sơ của tôi, không cần gửi duyệt. Vui lòng chọn lại tệp tại mục Đổi ảnh đại diện.");
                foreach (var document in pendingDocuments)
                {
                    EmployeeChangeFiles.Validate(document.File!, false);
                    if (string.IsNullOrWhiteSpace(document.DocumentName) || string.IsNullOrWhiteSpace(document.DocumentType))
                        throw new RequestRuleException("Nhập tên và loại tài liệu cho mỗi tệp đính kèm.");
                }
            }
            catch (RequestRuleException error) { return await FileError(error.Message); }

            // Lưu file vào thư mục chờ duyệt
            var savedFiles = new List<string>();

            try
            {
                var changeFiles = new EmployeeChangeFiles(_environment);
                foreach (var document in pendingDocuments)
                {
                    var file = document.File!;
                    var savedRelative = await changeFiles.SaveAsync(file, employee.EmployeeID, false, savedFiles, HttpContext.RequestAborted);
                    var storedFileName = Path.GetFileName(savedRelative);

                    // Đường dẫn tương đối để lưu vào database
                    var relativePath = savedRelative;

                    request.Details.Add(new EmployeeChangeRequestDetail
                    {
                        FieldKey = "Document.Add",
                        OldValue = null,
                        NewValue = JsonSerializer.Serialize(new
                        {
                            DocumentName = document.DocumentName,
                            DocumentType = document.DocumentType,
                            FileName = Path.GetFileName(file.FileName.Replace('\\','/')),
                            StoredFileName = storedFileName,
                            FilePath = relativePath,
                            ContentType = file.ContentType,
                            FileSize = file.Length,
                            Description = document.Description
                        })
                    });
                }

                if (!request.Details.Any())
                {
                    TempData["Error"] = "Bạn chưa có thông tin nào thay đổi.";
                    return RedirectToAction(nameof(RequestChange));
                }

                var workflowEnabled = configuration.GetValue<bool>(
                    $"ApprovalWorkflow:Enabled:{ApprovalRequestTypes.ProfileChange}");
                await using var transaction = workflowEnabled
                    ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable)
                    : null;
                _context.EmployeeChangeRequests.Add(request);
                await _context.SaveChangesAsync();
                if (workflowEnabled)
                {
                    if (employee.BranchID is not int branchId)
                        throw new RequestRuleException(ApprovalWorkflowService.MissingConfiguration);
                    var instance = await workflow.CreateInstanceAsync(ApprovalRequestTypes.ProfileChange,
                        employee.EmployeeID, branchId, employee.DepartmentID, null, request.RequestID,
                        CancellationToken.None);
                    foreach (var approver in instance.Steps.Single(step => step.StepOrder == instance.CurrentStep).Approvers)
                        _context.Notifications.Add(new Notification
                        {
                            UserId = approver.UserId, Category = NotificationCategory.Profile,
                            Target = NotificationTarget.ProfileReview, ReferenceId = request.RequestID,
                            EventKey = $"profile-change:{request.RequestID}:step:{instance.CurrentStep}",
                            Title = $"Yêu cầu thay đổi hồ sơ chờ duyệt cấp {instance.CurrentStep}",
                            Message = $"Yêu cầu #{request.RequestID} đang chờ bạn xử lý.",
                            SentAtUtc = DateTime.UtcNow
                        });
                    await _context.SaveChangesAsync();
                    await transaction!.CommitAsync();
                }
            }
            catch (Exception error)
            {
                // Nếu lưu yêu cầu thất bại, xóa các file đã lưu tạm
                foreach (var path in savedFiles)
                {
                    if (System.IO.File.Exists(path))
                        System.IO.File.Delete(path);
                }

                if (error is RequestRuleException)
                {
                    return await FileError(error.Message);
                }
                throw;
            }

            TempData["Success"] = "Đã gửi đề xuất thay đổi hồ sơ thành công.";

            return this.RecordSaved(request.RequestID, RedirectToAction(nameof(MyRequests)), detailAction: nameof(RequestDetails));

        }
        private async Task LoadRequestSelections(EmployeeChangeRequestViewModel model)
        {
            model.Branches = await _context.Branches.Where(x => x.isActive).InDisplayOrder()
                .Select(x => new SelectListItem(x.BranchName, x.BranchId.ToString())).ToListAsync();
            model.Departments = await _context.Departments.Where(x => x.isActive)
                .Select(x => new SelectListItem(x.DepartmentName, x.DepartmentId.ToString())).ToListAsync();
            model.Positions = await _context.Positions.Where(x => x.isActive)
                .Select(x => new SelectListItem(x.PositionName, x.PositionId.ToString())).ToListAsync();
        }
        [HttpGet]
        public async Task<IActionResult> MyRequests()
        {
            var employeeID = await GetCurrentEmployeeID();

            if (!employeeID.HasValue)
                return NotFound();

            var requests = await _context.EmployeeChangeRequests
                .Include(x => x.Details)
                .Where(x => x.EmployeeID == employeeID.Value)
                .OrderByDescending(x => x.RequestDate)
                .ToListAsync();

            return View(requests);
        }
        [HttpGet]
        public async Task<IActionResult> RequestDetails(int id)
        {
            var employeeID = await GetCurrentEmployeeID();

            if (!employeeID.HasValue)
                return NotFound();

            var request = await _context.EmployeeChangeRequests
                .Include(x => x.Details)
                .FirstOrDefaultAsync(x =>
                    x.RequestID == id &&
                    x.EmployeeID == employeeID.Value);

            if (request == null)
                return NotFound();

            ViewBag.ApprovalTimeline = await workflow.TimelineForEmployeeChangeRequestAsync(id, HttpContext.RequestAborted);
            return View(request);
        }
    }
}
