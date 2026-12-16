using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public sealed class CandidateProbationService(ApplicationDbContext db, PermissionService permissions,
    AuthorizationEngineV2 authorization, IWebHostEnvironment environment, IHttpContextAccessor http)
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime);

    public async Task<CandidateApplicant?> Source(string actor, int id, CancellationToken ct)
    {
        using var metadata = db.SuspendAuthorizationScopeV2();
        var row = await db.CandidateApplicants.AsNoTracking().Include(c => c.Branches).Include(c => c.Educations).SingleOrDefaultAsync(c => c.Id == id, ct);
        if (row == null) return null;
        foreach (var code in new[] { "Candidates.View", "Candidates.Edit" })
        {
            var scope = await permissions.GetScopeAsync(actor, code, ct);
            if (scope == null || row.Branches.Count == 0 && !scope.Company) throw new UnauthorizedAccessException();
            foreach (var branch in row.Branches)
                if (!await permissions.AllowsAsync(actor, code, new(BranchId: branch.BranchId), ct)) throw new UnauthorizedAccessException();
        }
        return row;
    }

    public async Task Populate(string actor, CandidateProbationForm form, CandidateApplicant source, CancellationToken ct)
    {
        form.Candidate = source;
        var create = await permissions.GetScopeAsync(actor, "Employees.Create", ct) ?? throw new UnauthorizedAccessException();
        if (create.V2Scope?.Kind == Models.AuthorizationV2.DataScopeV2.Self) throw new UnauthorizedAccessException();
        var branches = await db.Branches.AsNoTracking().Where(b => b.isActive).InDisplayOrder().ToListAsync(ct);
        form.Branches = branches.Where(b => create.Company || create.V2Scope?.Kind == Models.AuthorizationV2.DataScopeV2.OwnDepartment && create.OwnBranchId == b.BranchId ||
            create.Allows(create.EmployeeId, b.BranchId, null)).Select(b => new SelectListItem(b.BranchName, b.BranchId.ToString())).ToArray();
        var ownDepartmentOnly = create.V2Scope?.Kind == Models.AuthorizationV2.DataScopeV2.OwnDepartment;
        form.Departments = await db.Departments.AsNoTracking().Where(d => d.isActive &&
                (!ownDepartmentOnly || d.DepartmentId == create.OwnDepartmentId))
            .OrderBy(d => d.DepartmentName).Select(d => new SelectListItem(d.DepartmentName, d.DepartmentId.ToString())).ToArrayAsync(ct);
        var super = await authorization.IsSuperAdminAsync(actor, ct);
        form.Positions = await db.Positions.AsNoTracking().Where(p => p.isActive && (super || !p.CanApproveAllDepartments))
            .OrderBy(p => p.PositionName).Select(p => new SelectListItem(p.PositionName, p.PositionId.ToString())).ToArrayAsync(ct);
    }

    public async Task<int> Convert(string actor, CandidateProbationForm form, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        using var metadata = db.SuspendAuthorizationScopeV2();
        var source = await Source(actor, form.Id, ct) ?? throw new RequestRuleException("Không tìm thấy ứng viên.");
        if (!await permissions.AllowsAsync(actor, "Employees.Create", new(BranchId: form.BranchId, DepartmentId: form.DepartmentId), ct))
            throw new UnauthorizedAccessException();
        if (source.ConvertedEmployeeId is int converted) return converted;
        if (source.Status != CandidateStatus.Hired) throw new RequestRuleException("Chỉ chuyển ứng viên đã tuyển dụng sang thử việc.");
        if (System.Convert.ToBase64String(source.RowVersion) != form.RowVersion)
            throw new DbUpdateConcurrencyException("Hồ sơ ứng viên vừa thay đổi. Hãy tải lại trang.");
        Validate(form);
        if (!await db.Branches.AnyAsync(b => b.BranchId == form.BranchId && b.isActive, ct) ||
            !await db.Departments.AnyAsync(d => d.DepartmentId == form.DepartmentId && d.isActive, ct) ||
            !await db.Positions.AnyAsync(p => p.PositionId == form.PositionId && p.isActive, ct))
            throw new RequestRuleException("Chọn chi nhánh, phòng ban và chức vụ đang hoạt động.");
        if (!await authorization.IsSuperAdminAsync(actor, ct) && await db.Positions.AnyAsync(p => p.PositionId == form.PositionId && p.CanApproveAllDepartments, ct))
            throw new UnauthorizedAccessException();
        var email = Clean(source.Email); var phone = Clean(source.PhoneNumber); var identity = Clean(source.IdentityNumber);
        if (email != null && await db.Employees.AnyAsync(e => e.Email != null && e.Email.ToLower() == email.ToLower(), ct) ||
            phone != null && await db.Employees.AnyAsync(e => e.PhoneNumber == phone, ct) ||
            identity != null && await db.EmployeeProfiles.AnyAsync(p => p.IdentityNumber == identity, ct))
            throw new RequestRuleException("Đã có hồ sơ nhân viên trùng email, số điện thoại hoặc CCCD/CMND. Hãy kiểm tra trước khi chuyển.");
        var snapshot = AdministrativeAddressSnapshot.Read(source.AddressSnapshot);
        if ((snapshot?.AddressDetail ?? source.Address)?.Length > 255)
            throw new RequestRuleException("Chi tiết địa chỉ ứng viên vượt 255 ký tự. Hãy điều chỉnh hồ sơ ứng viên trước khi chuyển.");
        var employee = new Employee {
            EmployeeCode = await BusinessCodeGenerator.NextAsync(db.Employees.Select(e => e.EmployeeCode), "NV", 6),
            LastName = form.LastName.Trim(), FirstName = form.FirstName.Trim(), Gender = form.Gender!.Value,
            Email = email, PhoneNumber = phone, DateOfBirth = source.DateOfBirth?.ToDateTime(TimeOnly.MinValue),
            StartDate = form.StartsOn!.Value.ToDateTime(TimeOnly.MinValue), BranchID = form.BranchId,
            DepartmentID = form.DepartmentId, PositionID = form.PositionId, isActive = true,
            EmploymentStage = EmploymentStage.Probation, ProbationStartDate = form.StartsOn, ProbationEndDate = form.ExpectedEnd,
            Profile = new EmployeeProfile { IdentityNumber = identity, IdentityIssueDate = source.IdentityIssueDate?.ToDateTime(TimeOnly.MinValue),
                IdentityIssuePlace = Clean(source.IdentityIssuePlace), PermanentProvinceCode = source.ProvinceCode, PermanentWardCode = source.WardCode,
                PermanentAddressDetail = snapshot?.AddressDetail ?? source.Address, PermanentAddressSnapshot = source.AddressSnapshot }
        };
        var educations = source.Educations.Select(e => new EmployeeEducation { SchoolName = e.SchoolName, Major = e.Major,
            Degree = e.Degree, EducationLevel = e.EducationLevel, StartDate = e.StartDate?.ToDateTime(TimeOnly.MinValue),
            EndDate = e.EndDate?.ToDateTime(TimeOnly.MinValue), Description = e.Description }).ToList();
        if (educations.Count == 0 && !string.IsNullOrWhiteSpace(source.SchoolName))
            educations.Add(new() { SchoolName = source.SchoolName, Major = source.Major, Degree = source.Degree, EducationLevel = source.EducationLevel });
        foreach (var education in educations) {
            if (education.SchoolName.Length > 100 || education.Description?.Length > 255)
                throw new RequestRuleException("Thông tin học vấn vượt giới hạn của hồ sơ nhân viên: tên trường tối đa 100 ký tự, mô tả tối đa 255 ký tự. Hãy điều chỉnh hồ sơ ứng viên trước khi chuyển.");
            Validate(education); employee.Educations.Add(education);
        }
        Validate(employee); Validate(employee.Profile);
        var written = new List<string>(); var committing = false;
        try {
            if (source.AvatarFileName != null) employee.Profile.AvatarPath = await Copy(source.AvatarFileName, true, written, ct);
            if (source.ResumeFileName != null) {
                var path = await Copy(source.ResumeFileName, false, written, ct);
                var name = Path.GetFileName(path);
                employee.Documents.Add(new EmployeeDocument { DocumentName = "CV tuyển dụng", DocumentType = "Tuyển dụng",
                    FileName = name, FilePath = path, ContentType = ContentType(name),
                    FileSize = new FileInfo(written[^1]).Length, UploadDate = DateTime.Now });
            }
            db.Employees.Add(employee);
            await db.SaveChangesAsync(ct);
            var tracked = await db.CandidateApplicants.SingleAsync(c => c.Id == source.Id, ct);
            if (tracked.ConvertedEmployeeId != null || System.Convert.ToBase64String(tracked.RowVersion) != form.RowVersion)
                throw new DbUpdateConcurrencyException("Ứng viên vừa được cập nhật hoặc chuyển thử việc. Hãy tải lại.");
            tracked.ConvertedEmployeeId = employee.EmployeeID; tracked.ConvertedAt = tracked.UpdatedAt = DateTimeOffset.UtcNow; tracked.ConvertedBy = actor;
            db.AuditLogs.Add(new AuditLog { EntityName = nameof(CandidateApplicant), EntityID = tracked.Id.ToString(), Action = "ConvertToProbation",
                UserID = actor, UserName = http.HttpContext?.User.Identity?.Name, CreatedAt = DateTime.UtcNow,
                NewValues = JsonSerializer.Serialize(new { tracked.ConvertedEmployeeId, employee.EmployeeCode, employee.BranchID,
                    employee.DepartmentID, employee.PositionID, employee.ProbationStartDate, employee.ProbationEndDate }) });
            await db.SaveChangesAsync(ct); committing = true; await tx.CommitAsync(ct);
            return employee.EmployeeID;
        }
        catch {
            if (!committing) foreach (var path in written) try { File.Delete(path); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
    }

    public async Task ConfirmOfficial(string actor, ConfirmOfficialForm form, CancellationToken ct)
    {
        Validate(form);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var employee = await db.Employees.SingleOrDefaultAsync(e => e.EmployeeID == form.Id, ct) ?? throw new RequestRuleException("Không tìm thấy nhân viên.");
        if (!await permissions.AllowsAsync(actor, "Employees.Edit", new(employee.EmployeeID, employee.BranchID, employee.DepartmentID), ct))
            throw new UnauthorizedAccessException();
        if (!await authorization.IsSuperAdminAsync(actor, ct) && await db.Positions.AnyAsync(p => p.PositionId == employee.PositionID && p.CanApproveAllDepartments, ct))
            throw new UnauthorizedAccessException();
        if (employee.EmploymentStage == EmploymentStage.Official && employee.OfficialFromDate == form.OfficialFrom &&
            await db.AuditLogs.AnyAsync(a => a.EntityName == nameof(Employee) && a.EntityID == form.Id.ToString() && a.Action == "ConfirmOfficial" && a.UserID == actor, ct)) return;
        if (!employee.isActive || employee.EmploymentStage != EmploymentStage.Probation)
            throw new RequestRuleException("Chỉ xác nhận chính thức cho nhân viên đang thử việc và đang hoạt động.");
        if (System.Convert.ToBase64String(employee.EmploymentStageVersion) != form.RowVersion)
            throw new DbUpdateConcurrencyException("Hồ sơ nhân viên vừa thay đổi. Hãy tải lại trang.");
        if (form.OfficialFrom < employee.ProbationStartDate)
            throw new RequestRuleException("Ngày chính thức không được trước ngày bắt đầu thử việc.");
        var before = new { employee.EmploymentStage, employee.OfficialFromDate };
        employee.EmploymentStage = EmploymentStage.Official; employee.OfficialFromDate = form.OfficialFrom;
        db.AuditLogs.Add(new AuditLog { EntityName = nameof(Employee), EntityID = form.Id.ToString(), Action = "ConfirmOfficial",
            UserID = actor, UserName = http.HttpContext?.User.Identity?.Name, CreatedAt = DateTime.UtcNow,
            OldValues = JsonSerializer.Serialize(before), NewValues = JsonSerializer.Serialize(new { employee.EmploymentStage, employee.OfficialFromDate, form.Reason }) });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task<string> Copy(string stored, bool avatar, List<string> written, CancellationToken ct)
    {
        if (Path.GetFileName(stored) != stored) throw new RequestRuleException("Đường dẫn tài liệu ứng viên không hợp lệ.");
        var source = Path.Combine(environment.ContentRootPath, "PrivateUploads", "Candidates", stored);
        var extension = Path.GetExtension(stored).ToLowerInvariant();
        if (!(avatar ? new[] { ".jpg", ".jpeg", ".png", ".webp" } : new[] { ".pdf", ".doc", ".docx" }).Contains(extension))
            throw new RequestRuleException("Định dạng tệp ứng viên không được hỗ trợ.");
        if (!File.Exists(source)) throw new RequestRuleException("Thiếu tệp ảnh hoặc CV nguồn. Hãy bổ sung hồ sơ ứng viên trước khi chuyển.");
        var size = new FileInfo(source).Length;
        if (size <= 0 || size > (avatar ? 5 : 10) * 1024 * 1024) throw new RequestRuleException("Tệp nguồn rỗng hoặc vượt dung lượng cho phép.");
        var name = Guid.NewGuid().ToString("N") + extension;
        var folder = Path.Combine(environment.ContentRootPath, "PrivateUploads", "Recruitment"); Directory.CreateDirectory(folder);
        var destination = Path.Combine(folder, name); written.Add(destination);
        await using var input = File.OpenRead(source);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await input.CopyToAsync(output, ct);
        return "/Employee/RecruitmentFile/" + name + (avatar ? "?kind=avatar" : "");
    }
    public static string ContentType(string name) => Path.GetExtension(name).ToLowerInvariant() switch {
        ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".webp" => "image/webp", ".pdf" => "application/pdf",
        ".doc" => "application/msword", ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document", _ => "application/octet-stream" };
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static void Validate(object model)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(model, new(model), errors, true))
            throw new RequestRuleException(string.Join(" ", errors.Select(e => e.ErrorMessage)) + " Hãy kiểm tra thông tin trước khi chuyển.");
    }
}
