using NhatTanHRM.Services;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Controllers;
[AutoValidateAntiforgeryToken]

public sealed partial class CandidateApplicantsController(ApplicationDbContext db, IWebHostEnvironment environment, AdministrativeAddressService addresses, AdministrativeAddressPersistence addressPersistence) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(string? keyword, CandidateStatus? status, int? branchId, CancellationToken ct = default)
    {
        if (status is { } value && !Enum.IsDefined(value) || branchId is <= 0)
            return BadRequest();
        keyword = keyword?.Trim();
        if (keyword?.Length > 100) return BadRequest();
        var query = db.CandidateApplicants.AsNoTracking().AsQueryable();
        if (status is { } selectedStatus) query = query.Where(row => row.Status == selectedStatus);
        if (branchId is { } selectedBranch) query = query.Where(row => row.Branches.Any(link => link.BranchId == selectedBranch));
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(row => row.CandidateCode.Contains(keyword) || row.FullName.Contains(keyword) ||
                row.AppliedPosition.Contains(keyword) || (row.Email != null && row.Email.Contains(keyword)));
        var rows = await query.OrderByDescending(row => row.AppliedOn).ThenBy(row => row.FullName).ThenBy(row => row.Id)
            .Select(row => new CandidateApplicant
            {
                Id = row.Id, CandidateCode = row.CandidateCode, FullName = row.FullName,
                AppliedPosition = row.AppliedPosition, PhoneNumber = row.PhoneNumber, ConvertedEmployeeId = row.ConvertedEmployeeId,
                Email = row.Email, AppliedOn = row.AppliedOn, Status = row.Status
            }).ToListAsync(ct);
        var ids = rows.Select(row => row.Id).ToArray();
        if (ids.Length > 0)
        {
            var links = await db.CandidateApplicantBranches.AsNoTracking().Where(link => ids.Contains(link.CandidateApplicantId))
                .Include(link => link.Branch).OrderBy(link => link.Branch.SortOrder <= 0 ? int.MaxValue : link.Branch.SortOrder).ThenBy(link => link.BranchId).ToListAsync(ct);
            var byCandidate = links.GroupBy(link => link.CandidateApplicantId).ToDictionary(group => group.Key, group => group.ToList());
            foreach (var row in rows)
                if (byCandidate.TryGetValue(row.Id, out var branches)) row.Branches = branches;
        }
        await LoadFilters(ct);
        ViewBag.Keyword = keyword;
        ViewBag.Status = status;
        ViewBag.BranchId = branchId;
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var candidate = await db.CandidateApplicants.AsNoTracking().Include(row => row.Branches).ThenInclude(link => link.Branch)
            .Include(row => row.Educations)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (candidate is null) return NotFound();

        return View(candidate);
    }

    [HttpGet]
    public IActionResult GetWards(string? provinceCode, CancellationToken ct) => Json(addresses.Wards(provinceCode).Select(w => new { value = w.Code, text = w.FullName }));

    [HttpGet]
    public async Task<IActionResult> ExportToExcel(string? keyword, CandidateStatus? status, int? branchId, CancellationToken ct)
    {
        var query = db.CandidateApplicants.AsNoTracking().Include(row => row.Branches).ThenInclude(link => link.Branch).AsQueryable();
        if (status is { } selectedStatus) query = query.Where(row => row.Status == selectedStatus);
        if (branchId is { } selectedBranch) query = query.Where(row => row.Branches.Any(link => link.BranchId == selectedBranch));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            keyword = keyword.Trim();
            query = query.Where(row => row.CandidateCode.Contains(keyword) || row.FullName.Contains(keyword) || row.AppliedPosition.Contains(keyword) || (row.Email != null && row.Email.Contains(keyword)));
        }
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Hồ sơ ứng viên");
        var headers = new[] { "Mã hồ sơ", "Họ tên", "Vị trí ứng tuyển", "Điện thoại", "Email", "Chi nhánh", "Ngày tiếp nhận", "Trạng thái", "Địa chỉ", "Học vấn", "Trường", "Chuyên ngành" };
        for (var col = 0; col < headers.Length; col++) sheet.Cell(1, col + 1).Value = headers[col];
        var rowIndex = 2;
        await foreach (var item in query.OrderByDescending(row => row.AppliedOn).ThenBy(row => row.FullName).AsAsyncEnumerable().WithCancellation(ct))
        {
            var values = new object?[] { item.CandidateCode, item.FullName, item.AppliedPosition, item.PhoneNumber, item.Email,
                string.Join(", ", item.Branches.OrderBy(link => link.Branch.SortOrder <= 0 ? int.MaxValue : link.Branch.SortOrder).ThenBy(link => link.BranchId).Select(link => link.Branch.BranchName)), item.AppliedOn.ToString("dd/MM/yyyy"), StatusName(item.Status), AdministrativeAddressSnapshot.Read(item.AddressSnapshot)?.FullAddress ?? item.Address, item.EducationLevel, item.SchoolName, item.Major };
            for (var col = 0; col < values.Length; col++) sheet.Cell(rowIndex, col + 1).Value = XLCellValue.FromObject(values[col]);
            rowIndex++;
        }
        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream(); workbook.SaveAs(stream);
        return File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"HoSoUngVien_{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var model = new CandidateApplicantForm { AppliedOn = DateOnly.FromDateTime(DateTime.Today) };
        await LoadBranches([], ct);
        LoadStatuses(model.Status);
        return View(model);
    }

    [HttpPost, RequestSizeLimit(16 * 1024 * 1024)]
    public async Task<IActionResult> Create(CandidateApplicantForm model, CancellationToken ct)
    {
        ValidateForm(model);
        ValidateAddress(model);
        await ValidateBranches(model.BranchIds, null, ct);
        await ValidateUploads(model, ct);
        if (!ModelState.IsValid)
        {
            await LoadBranches(model.BranchIds, ct);
                LoadStatuses(model.Status);
            return View(model);
        }

        string? resumeFile = null;
        string? avatarFile = null;
        try
        {
            resumeFile = await StoreFile(model.Resume, "Candidates");
            avatarFile = await StoreFile(model.Avatar, "Candidates");
        }
        catch (InvalidOperationException error)
        {
            DeletePrivateFile(resumeFile);
            DeletePrivateFile(avatarFile);
            ModelState.AddModelError(string.Empty, error.Message);
            await LoadBranches(model.BranchIds, ct);
                LoadStatuses(model.Status);
            return View(model);
        }

        var candidate = new CandidateApplicant
        {
            CandidateCode = "TMP" + Guid.NewGuid().ToString("N")[..16],
            FullName = model.FullName.Trim(), Email = Normalize(model.Email), PhoneNumber = Normalize(model.PhoneNumber),
            DateOfBirth = model.DateOfBirth, AppliedPosition = model.AppliedPosition.Trim(),
            IdentityNumber = Normalize(model.IdentityNumber), IdentityIssueDate = model.IdentityIssueDate,
            IdentityIssuePlace = Normalize(model.IdentityIssuePlace), Address = model.Address, AddressSnapshot = model.AddressSnapshot,
            ProvinceCode = Normalize(model.ProvinceCode), WardCode = Normalize(model.WardCode),
            EducationLevel = Normalize(model.EducationLevel), SchoolName = Normalize(model.SchoolName),
            Major = Normalize(model.Major), Degree = Normalize(model.Degree),
            Source = Normalize(model.Source), AppliedOn = model.AppliedOn!.Value, Status = model.Status,
            Notes = Normalize(model.Notes), ResumeFileName = resumeFile, AvatarFileName = avatarFile,
            CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
        AddRelations(candidate, model);
        db.CandidateApplicants.Add(candidate);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.SaveChangesAsync(ct);
            candidate.CandidateCode = $"UV{candidate.Id:D6}";
            AuditAddress(candidate, null);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch
        {
            DeletePrivateFile(resumeFile);
            DeletePrivateFile(avatarFile);
            throw;
        }
        TempData["Success"] = "Đã tạo hồ sơ ứng viên.";
        return RedirectToAction(nameof(Details), new { id = candidate.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var candidate = await db.CandidateApplicants.AsNoTracking().Include(row => row.Branches)
            .Include(row => row.Educations).SingleOrDefaultAsync(row => row.Id == id, ct);
        if (candidate is null) return NotFound();
        ViewBag.CandidateCode = candidate.CandidateCode;
        var model = ToForm(candidate);
        ViewBag.ResumeFileName = candidate.ResumeFileName;
        ViewBag.AvatarFileName = candidate.AvatarFileName;
        await LoadBranches(model.BranchIds, ct);
        LoadStatuses(model.Status);
        return View(model);
    }

    [HttpPost, RequestSizeLimit(16 * 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, CandidateApplicantForm model, CancellationToken ct)
    {
        if (id != model.Id) return BadRequest();
        var candidate = await db.CandidateApplicants.Include(row => row.Branches).Include(row => row.Educations)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (candidate is null) return NotFound();
        if (candidate.ConvertedEmployeeId != null && model.Status != CandidateStatus.Hired)
            ModelState.AddModelError(nameof(model.Status), "Ứng viên đã chuyển thử việc; giữ trạng thái đã tuyển dụng để bảo toàn nguồn hồ sơ.");
        ValidateForm(model);
        ValidateAddress(model, candidate.AddressSnapshot);
        await ValidateBranches(model.BranchIds, candidate, ct);
        await ValidateUploads(model, ct);
        if (!ModelState.IsValid)
        {
            ViewBag.CandidateCode = candidate.CandidateCode;
            ViewBag.ResumeFileName = candidate.ResumeFileName;
            ViewBag.AvatarFileName = candidate.AvatarFileName;
            await LoadBranches(model.BranchIds, ct);
                LoadStatuses(model.Status);
            return View(model);
        }

        string? newResume = null;
        string? newAvatar = null;
        try
        {
            newResume = await StoreFile(model.Resume, "Candidates");
            newAvatar = await StoreFile(model.Avatar, "Candidates");
        }
        catch (InvalidOperationException error)
        {
            DeletePrivateFile(newResume);
            DeletePrivateFile(newAvatar);
            ModelState.AddModelError(string.Empty, error.Message);
            ViewBag.CandidateCode = candidate.CandidateCode;
            ViewBag.ResumeFileName = candidate.ResumeFileName;
            ViewBag.AvatarFileName = candidate.AvatarFileName;
            await LoadBranches(model.BranchIds, ct);
                LoadStatuses(model.Status);
            return View(model);
        }

        var oldResume = candidate.ResumeFileName;
        var oldAddress = candidate.AddressSnapshot;
        var oldAvatar = candidate.AvatarFileName;
        candidate.FullName = model.FullName.Trim();
        candidate.Email = Normalize(model.Email);
        candidate.PhoneNumber = Normalize(model.PhoneNumber);
        candidate.DateOfBirth = model.DateOfBirth;
        candidate.AppliedPosition = model.AppliedPosition.Trim();
        candidate.IdentityNumber = Normalize(model.IdentityNumber);
        candidate.IdentityIssueDate = model.IdentityIssueDate;
        candidate.IdentityIssuePlace = Normalize(model.IdentityIssuePlace);
        candidate.Address = model.Address;
        candidate.AddressSnapshot = model.AddressSnapshot;
        candidate.ProvinceCode = Normalize(model.ProvinceCode);
        candidate.WardCode = Normalize(model.WardCode);
        candidate.EducationLevel = Normalize(model.EducationLevel);
        candidate.SchoolName = Normalize(model.SchoolName);
        candidate.Major = Normalize(model.Major);
        candidate.Degree = Normalize(model.Degree);
        candidate.Source = Normalize(model.Source);
        candidate.AppliedOn = model.AppliedOn!.Value;
        candidate.Status = model.Status;
        candidate.Notes = Normalize(model.Notes);
        candidate.ResumeFileName = model.RemoveResume ? null : newResume ?? oldResume;
        candidate.AvatarFileName = model.RemoveAvatar ? null : newAvatar ?? oldAvatar;
        var selectedBranches = model.BranchIds.ToHashSet();
        foreach (var link in candidate.Branches.Where(link => !selectedBranches.Contains(link.BranchId)).ToArray())
            candidate.Branches.Remove(link);
        var existingBranches = candidate.Branches.Select(link => link.BranchId).ToHashSet();
        foreach (var branchId in selectedBranches.Where(branchId => !existingBranches.Contains(branchId)))
            candidate.Branches.Add(new CandidateApplicantBranch { CandidateApplicant = candidate, BranchId = branchId });
        candidate.Educations.Clear();
        AddEducations(candidate, model);
        candidate.UpdatedAt = DateTimeOffset.UtcNow;
        AuditAddress(candidate, oldAddress);
        try { await db.SaveChangesAsync(ct); }
        catch
        {
            DeletePrivateFile(newResume);
            DeletePrivateFile(newAvatar);
            throw;
        }
        if (newResume is not null || model.RemoveResume) DeletePrivateFile(oldResume);
        if (newAvatar is not null || model.RemoveAvatar) DeletePrivateFile(oldAvatar);
        TempData["Success"] = "Đã cập nhật hồ sơ ứng viên.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var candidate = await db.CandidateApplicants.AsNoTracking().Include(row => row.Branches).ThenInclude(link => link.Branch)
            .SingleOrDefaultAsync(row => row.Id == id, ct);
        if (candidate?.ConvertedEmployeeId != null) { TempData["Error"] = "Giữ hồ sơ ứng viên đã chuyển thử việc để đối chiếu nguồn tuyển dụng."; return RedirectToAction(nameof(Details), new { id }); }
        return candidate is null ? NotFound() : View(candidate);
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken ct)
    {
        var candidate = await db.CandidateApplicants.SingleOrDefaultAsync(row => row.Id == id, ct);
        if (candidate is null) return NotFound();
        if (candidate.ConvertedEmployeeId != null) { TempData["Error"] = "Không thể xóa hồ sơ ứng viên đã chuyển thử việc."; return RedirectToAction(nameof(Details), new { id }); }
        var resume = candidate.ResumeFileName;
        var avatar = candidate.AvatarFileName;
        db.CandidateApplicants.Remove(candidate);
        await db.SaveChangesAsync(ct);
        DeletePrivateFile(resume);
        DeletePrivateFile(avatar);
        TempData["Success"] = "Đã xóa hồ sơ ứng viên.";
        return RedirectToAction(nameof(Index));
    }

    public static string StatusName(CandidateStatus status) => status switch
    {
        CandidateStatus.New => "Mới tiếp nhận", CandidateStatus.Screening => "Đang sàng lọc",
        CandidateStatus.Interview => "Phỏng vấn", CandidateStatus.Offered => "Đã gửi đề nghị",
        CandidateStatus.Hired => "Đã tuyển dụng", CandidateStatus.Rejected => "Từ chối",
        CandidateStatus.Withdrawn => "Ứng viên rút hồ sơ", _ => "Không xác định"
    };

    [HttpGet]
    public async Task<IActionResult> Resume(int id, CancellationToken ct)
    {
        var candidate = await db.CandidateApplicants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        var fileName = candidate?.ResumeFileName;
        var path = PrivateFilePath(fileName);
        if (path is null || !System.IO.File.Exists(path)) return NotFound();
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var contentType = extension switch
        {
            ".pdf" => "application/pdf", ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/octet-stream"
        };
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, contentType, $"{candidate!.CandidateCode}-CV{extension}");
    }

    [HttpGet]
    public async Task<IActionResult> Avatar(int id, CancellationToken ct)
    {
        var candidate = await db.CandidateApplicants.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, ct);
        var path = PrivateFilePath(candidate?.AvatarFileName);
        if (path is null || !System.IO.File.Exists(path)) return NotFound();
        var contentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", _ => "application/octet-stream"
        };
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, contentType);
    }

    private void ValidateForm(CandidateApplicantForm model)
    {
        if (!Enum.IsDefined(model.Status)) ModelState.AddModelError(nameof(model.Status), "Trạng thái hồ sơ không hợp lệ.");
        if (model.DateOfBirth is { } birth && (birth > DateOnly.FromDateTime(DateTime.Today) || birth.Year < 1900))
            ModelState.AddModelError(nameof(model.DateOfBirth), "Ngày sinh không hợp lệ.");
        if (model.IdentityIssueDate is { } issueDate && (issueDate > DateOnly.FromDateTime(DateTime.Today) || issueDate.Year < 1900))
            ModelState.AddModelError(nameof(model.IdentityIssueDate), "Ngày cấp CCCD không hợp lệ.");
        if (model.Educations.Any(item => item.StartDate.HasValue && item.EndDate.HasValue && item.EndDate < item.StartDate))
            ModelState.AddModelError(nameof(model.Educations), "Thời gian học vấn không hợp lệ: ngày kết thúc phải sau ngày bắt đầu.");
    }

    private async Task ValidateBranches(List<int> branchIds, CandidateApplicant? candidate, CancellationToken ct)
    {
        if (branchIds.Count > 100 || branchIds.Distinct().Count() != branchIds.Count)
        {
            ModelState.AddModelError(nameof(CandidateApplicantForm.BranchIds), "Danh sách chi nhánh không hợp lệ.");
            return;
        }
        if (branchIds.Count == 0) return;
        var existing = candidate?.Branches.Select(link => link.BranchId).ToHashSet() ?? [];
        var valid = await db.Branches.AsNoTracking().Where(row => branchIds.Contains(row.BranchId) &&
            (row.isActive || existing.Contains(row.BranchId))).Select(row => row.BranchId).ToListAsync(ct);
        if (valid.Count != branchIds.Distinct().Count())
            ModelState.AddModelError(nameof(CandidateApplicantForm.BranchIds), "Một hoặc nhiều chi nhánh không tồn tại hoặc đã ngừng hoạt động.");
    }

    private async Task LoadBranches(IEnumerable<int> selected, CancellationToken ct)
    {
        var ids = selected.Distinct().ToArray();
        var branches = await db.Branches.AsNoTracking().Where(row => row.isActive || ids.Contains(row.BranchId))
            .InDisplayOrder().ToListAsync(ct);
        ViewBag.Branches = new MultiSelectList(branches, "BranchId", "BranchName", ids);
    }

    private void ValidateAddress(CandidateApplicantForm model, string? previous = null)
    {
        model.ProvinceCode = Normalize(model.ProvinceCode);
        model.WardCode = Normalize(model.WardCode);
        model.AddressSnapshot = addressPersistence.Build(model.ProvinceCode, model.WardCode, model.Address, model.AddressInput,
            ModelState, nameof(model.ProvinceCode), previous, 500);
    }

    private void LoadStatuses(CandidateStatus selected) => ViewBag.Statuses = Enum.GetValues<CandidateStatus>()
        .Select(status => new SelectListItem(StatusName(status), status.ToString(), status == selected)).ToList();

    private async Task LoadFilters(CancellationToken ct) => ViewBag.Branches = await db.Branches.AsNoTracking()
        .Where(row => row.isActive).InDisplayOrder().ToListAsync(ct);

    private static CandidateApplicantForm ToForm(CandidateApplicant candidate) => new()
    {
        Id = candidate.Id, FullName = candidate.FullName, Email = candidate.Email, PhoneNumber = candidate.PhoneNumber,
        DateOfBirth = candidate.DateOfBirth, AppliedPosition = candidate.AppliedPosition,
        BranchIds = candidate.Branches.Select(link => link.BranchId).ToList(), IdentityNumber = candidate.IdentityNumber,
        IdentityIssueDate = candidate.IdentityIssueDate, IdentityIssuePlace = candidate.IdentityIssuePlace, Address = candidate.Address, AddressSnapshot = candidate.AddressSnapshot,
        ProvinceCode = candidate.ProvinceCode, WardCode = candidate.WardCode,
        EducationLevel = candidate.EducationLevel, SchoolName = candidate.SchoolName, Major = candidate.Major, Degree = candidate.Degree,
        Educations = candidate.Educations.OrderBy(row => row.StartDate).Select(row => new CandidateEducationForm
        {
            SchoolName = row.SchoolName, EducationLevel = row.EducationLevel, Degree = row.Degree, Major = row.Major,
            StartDate = row.StartDate, EndDate = row.EndDate, Description = row.Description
        }).ToList(),
        Source = candidate.Source, AppliedOn = candidate.AppliedOn, Status = candidate.Status, Notes = candidate.Notes
    };

    private static void AddRelations(CandidateApplicant candidate, CandidateApplicantForm model)
    {
        foreach (var branchId in model.BranchIds.Distinct())
            candidate.Branches.Add(new CandidateApplicantBranch { CandidateApplicant = candidate, BranchId = branchId });
        AddEducations(candidate, model);
    }

    private static void AddEducations(CandidateApplicant candidate, CandidateApplicantForm model)
    {
        foreach (var education in model.Educations.Where(row => !string.IsNullOrWhiteSpace(row.SchoolName)))
            candidate.Educations.Add(new CandidateEducation
            {
                CandidateApplicant = candidate, SchoolName = education.SchoolName.Trim(),
                EducationLevel = Normalize(education.EducationLevel), Degree = Normalize(education.Degree),
                Major = Normalize(education.Major), StartDate = education.StartDate, EndDate = education.EndDate,
                Description = Normalize(education.Description)
            });
    }

    private async Task ValidateUploads(CandidateApplicantForm model, CancellationToken ct)
    {
        await ValidateUpload(model.Resume, "Resume", [".pdf", ".doc", ".docx"], 10 * 1024 * 1024, false, ct);
        await ValidateUpload(model.Avatar, "Avatar", [".jpg", ".jpeg", ".png", ".webp"], 5 * 1024 * 1024, true, ct);
    }

    private async Task ValidateUpload(IFormFile? file, string field, string[] extensions, int limit, bool image, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return;
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!extensions.Contains(extension, StringComparer.Ordinal) || file.Length > limit)
        {
            ModelState.AddModelError(field, image ? "Ảnh phải là JPG, PNG hoặc WEBP và không quá 5 MB." : "CV phải là PDF, DOC hoặc DOCX và không quá 10 MB.");
            return;
        }
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(header.AsMemory(), ct);
        var valid = image ? IsImageHeader(extension, header, read) : IsDocumentHeader(extension, header, read);
        if (!valid) ModelState.AddModelError(field, "Nội dung tệp không khớp với định dạng đã chọn.");
    }

    private static bool IsImageHeader(string extension, byte[] bytes, int read) => extension switch
    {
        ".jpg" or ".jpeg" => read >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff,
        ".png" => read >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        ".webp" => read >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
        _ => false
    };

    private static bool IsDocumentHeader(string extension, byte[] bytes, int read) => extension switch
    {
        ".pdf" => read >= 5 && bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
        ".doc" => read >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0xd0, 0xcf, 0x11, 0xe0, 0xa1, 0xb1, 0x1a, 0xe1 }),
        ".docx" => read >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4b && bytes[2] is 0x03 or 0x05 or 0x07 && bytes[3] is 0x04 or 0x06 or 0x08,
        _ => false
    };

    private async Task<string?> StoreFile(IFormFile? file, string folder)
    {
        if (file is null || file.Length == 0) return null;
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var fileName = Guid.NewGuid().ToString("N") + extension;
        var directory = Path.Combine(environment.ContentRootPath, "PrivateUploads", folder);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        try
        {
            await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await file.CopyToAsync(stream);
            return fileName;
        }
        catch (IOException)
        {
            DeletePrivateFile(fileName);
            throw new InvalidOperationException("Không thể lưu tệp hồ sơ. Vui lòng thử lại.");
        }
    }

    private string? PrivateFilePath(string? fileName) => string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName
        ? null : Path.Combine(environment.ContentRootPath, "PrivateUploads", "Candidates", fileName);

    private void DeletePrivateFile(string? fileName)
    {
        var path = PrivateFilePath(fileName);
        if (path is null) return;
        try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void AuditAddress(CandidateApplicant candidate, string? before)
    {
        if (before == candidate.AddressSnapshot) return;
        db.AuditLogs.Add(new AuditLog { EntityName = nameof(CandidateApplicant), EntityID = candidate.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            UserID = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, UserName = User.Identity?.Name,
            Action = "Update", OldValues = before, NewValues = candidate.AddressSnapshot, Description = "Cập nhật địa chỉ ứng viên đã xác nhận." });
    }
}
