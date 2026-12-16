using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

/// <summary>Applies existing profile changes at final approval within the caller transaction.</summary>
public sealed class EmployeeChangeRequestFinalApprovalService(ApplicationDbContext db, IWebHostEnvironment environment, AdministrativeAddressPersistence addressPersistence, AdministrativeAddressService addresses, EmployeeAccountEmailService emailSync)
{
    public async Task ApplyAsync(EmployeeChangeRequest request, List<(string Source, string Destination)> movedFiles)
    {
        var employee = request.Employee;
        bool checkIdentityNumber = false;
        bool checkEmail = false;
        bool checkPhoneNumber = false;
                var jsonOptions = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                foreach (var detail in request.Details)
                {
                    if (detail.FieldKey is "Profile.PermanentAddressSnapshot" or "Profile.TemporaryAddressSnapshot")
                    {
                        employee.Profile ??= new EmployeeProfile { EmployeeID = employee.EmployeeID };
                        var json = JsonSerializer.Deserialize<string>(detail.NewValue ?? "null");
                        if (detail.FieldKey == "Profile.PermanentAddressSnapshot") employee.Profile.PermanentAddressSnapshot = json;
                        else employee.Profile.TemporaryAddressSnapshot = json;
                        continue;
                    }
                    switch (detail.FieldKey)
                    {
                        case "AvatarPath":
                        case "Profile.AvatarPath":
                            employee.Profile ??= new EmployeeProfile { EmployeeID = employee.EmployeeID };
                            employee.Profile.AvatarPath = new EmployeeChangeFiles(environment).ApproveAvatar(request, detail, movedFiles);
                            break;
                        // =========================
                        // THÔNG TIN NHÂN VIÊN
                        // =========================

                        case "LastName":
                            employee.LastName =
                                JsonSerializer.Deserialize<string>(
                                    detail.NewValue ?? "null") ?? "";

                            if (string.IsNullOrWhiteSpace(employee.LastName))
                                throw new Exception("Họ nhân viên không được để trống.");

                            break;

                        case "FirstName":
                            employee.FirstName =
                                JsonSerializer.Deserialize<string>(
                                    detail.NewValue ?? "null") ?? "";

                            if (string.IsNullOrWhiteSpace(employee.FirstName))
                                throw new Exception("Tên nhân viên không được để trống.");

                            break;

                        case "Gender":
                            employee.Gender =
                                JsonSerializer.Deserialize<bool>(
                                    detail.NewValue ?? "false");
                            break;

                        case "DateOfBirth":
                            employee.DateOfBirth =
                                JsonSerializer.Deserialize<DateTime?>(
                                    detail.NewValue ?? "null");
                            break;

                        case "Email":
                            employee.Email =
                                JsonSerializer.Deserialize<string>(
                                    detail.NewValue ?? "null")?.Trim();

                            checkEmail = true;
                            break;

                        case "PhoneNumber":
                            employee.PhoneNumber =
                                JsonSerializer.Deserialize<string>(
                                    detail.NewValue ?? "null")?.Trim();

                            checkPhoneNumber = true;
                            break;

                        // =========================
                        // THÔNG TIN GIẤY TỜ
                        // =========================
                        case "IdentityNumber":

                        case "Profile.IdentityNumber":
                            {
                                if (employee.Profile == null)
                                {
                                    employee.Profile = new EmployeeProfile
                                    {
                                        EmployeeID = employee.EmployeeID
                                    };
                                }

                                employee.Profile.IdentityNumber =
                                    JsonSerializer.Deserialize<string>(
                                        detail.NewValue ?? "null")?.Trim();

                                checkIdentityNumber = true;

                                var identityNumber = employee.Profile.IdentityNumber;

                                if (!string.IsNullOrWhiteSpace(identityNumber) &&
                                    !System.Text.RegularExpressions.Regex.IsMatch(
                                        identityNumber, @"^(?:\d{9}|\d{12})$"))
                                {
                                    throw new Exception(
                                        "Số CCCD/CMND phải gồm đúng 9 hoặc 12 chữ số.");
                                }

                                break;
                            }
                        case "IdentityIssueDate":
                        case "Profile.IdentityIssueDate":
                            {
                                if (employee.Profile == null)
                                {
                                    employee.Profile = new EmployeeProfile
                                    {
                                        EmployeeID = employee.EmployeeID
                                    };
                                }

                                var date = JsonSerializer.Deserialize<DateTime?>(
                                    detail.NewValue ?? "null");

                                if (date.HasValue &&
                                    (date.Value.Year < 1900 ||
                                     date.Value.Date > DateTime.Today))
                                {
                                    throw new Exception(
                                        "Ngày cấp giấy tờ không hợp lệ.");
                                }

                                employee.Profile.IdentityIssueDate = date;
                                break;
                            }

                        case "IdentityIssuePlace":
                        case "Profile.IdentityIssuePlace":
                            {
                                if (employee.Profile == null)
                                {
                                    employee.Profile = new EmployeeProfile
                                    {
                                        EmployeeID = employee.EmployeeID
                                    };
                                }

                                employee.Profile.IdentityIssuePlace =
                                    JsonSerializer.Deserialize<string>(
                                        detail.NewValue ?? "null");

                                break;
                            }

                        case "Nationality":
                        case "Ethnicity":
                        case "Religion":
                        case "MaritalStatus":
                        case "PermanentProvinceCode":
                        case "PermanentWardCode":
                        case "PermanentAddressDetail":
                        case "TemporaryProvinceCode":
                        case "TemporaryWardCode":
                        case "TemporaryAddressDetail":
                            {
                                employee.Profile ??= new EmployeeProfile { EmployeeID = employee.EmployeeID };
                                var value = JsonSerializer.Deserialize<string>(detail.NewValue ?? "null");
                                switch (detail.FieldKey)
                                {
                                    case "Nationality": employee.Profile.Nationality = value; break;
                                    case "Ethnicity": employee.Profile.Ethnicity = value; break;
                                    case "Religion": employee.Profile.Religion = value; break;
                                    case "MaritalStatus": employee.Profile.MaritalStatus = value; break;
                                    case "PermanentProvinceCode": employee.Profile.PermanentProvinceCode = value; break;
                                    case "PermanentWardCode": employee.Profile.PermanentWardCode = value; break;
                                    case "PermanentAddressDetail": employee.Profile.PermanentAddressDetail = value; break;
                                    case "TemporaryProvinceCode": employee.Profile.TemporaryProvinceCode = value; break;
                                    case "TemporaryWardCode": employee.Profile.TemporaryWardCode = value; break;
                                    case "TemporaryAddressDetail": employee.Profile.TemporaryAddressDetail = value; break;
                                }
                                break;
                            }

                        // =========================
                        // LIÊN HỆ KHẨN CẤP
                        // =========================

                        case "Education.Add":
                            {
                                var education = JsonSerializer.Deserialize<EducationApprovalData>(
                                    detail.NewValue ?? "null", jsonOptions)
                                    ?? throw new Exception("Dữ liệu học vấn không hợp lệ.");
                                employee.Educations.Add(new EmployeeEducation
                                {
                                    EmployeeID = employee.EmployeeID,
                                    SchoolName = education.SchoolName ?? "",
                                    Major = education.Major, Degree = education.Degree,
                                    EducationLevel = education.EducationLevel,
                                    StartDate = education.StartDate, EndDate = education.EndDate,
                                    Description = education.Description
                                });
                                break;
                            }

                        case "BankAccount.Add":
                            {
                                var account = JsonSerializer.Deserialize<BankAccountApprovalData>(
                                    detail.NewValue ?? "null", jsonOptions)
                                    ?? throw new Exception("Dữ liệu tài khoản ngân hàng không hợp lệ.");
                                employee.BankAccounts.Add(new EmployeeBankAccount
                                {
                                    EmployeeID = employee.EmployeeID,
                                    BankName = account.BankName ?? "", AccountNumber = account.AccountNumber ?? "",
                                    AccountHolder = account.AccountHolder ?? "", BranchName = account.BranchName,
                                    IsPrimary = account.IsPrimary, IsActive = account.IsActive,
                                    Note = account.Note
                                });
                                break;
                            }

                        case "EmergencyContact.Add":
                            {
                                var contact =
                                    JsonSerializer.Deserialize<EmergencyContactApprovalData>(
                                        detail.NewValue ?? "null", jsonOptions);

                                if (contact == null)
                                    throw new Exception("Dữ liệu người thân không hợp lệ.");

                                employee.EmergencyContacts.Add(
                                    new EmployeeEmergencyContact
                                    {
                                        EmployeeID = employee.EmployeeID,
                                        FullName = contact.FullName ?? "",
                                        Relationship = contact.Relationship ?? "",
                                        PhoneNumber = contact.PhoneNumber,
                                        DateOfBirth = ReadContactBirthDate(contact.DateOfBirth),
                                        Address = contact.Address,
                                        Note = contact.Note
                                    });

                                break;
                            }

                        case "EmergencyContacts":
                            {
                                var oldContacts =
                                    JsonSerializer.Deserialize<List<EmergencyContactApprovalData>>(
                                        detail.OldValue ?? "[]", jsonOptions)
                                    ?? new List<EmergencyContactApprovalData>();

                                var newContacts =
                                    JsonSerializer.Deserialize<List<EmergencyContactApprovalData>>(
                                        detail.NewValue ?? "[]", jsonOptions)
                                    ?? new List<EmergencyContactApprovalData>();

                                var processedContactIds = new HashSet<int>();

                                for (int i = 0; i < newContacts.Count; i++)
                                {
                                    var item = newContacts[i];

                                    var existingId = item.EmergencyContactID.HasValue
                                        ? item.EmergencyContactID > 0 ? item.EmergencyContactID : null
                                        : i < oldContacts.Count ? oldContacts[i].EmergencyContactID : null;
                                    if (existingId.HasValue)
                                    {
                                        var oldId = existingId.Value;
                                        if (!processedContactIds.Add(oldId))
                                            throw new Exception("Người thân bị lặp trong yêu cầu.");

                                        var existing = employee.EmergencyContacts
                                            .FirstOrDefault(x =>
                                                x.EmergencyContactID == oldId);

                                        if (existing == null)
                                            throw new Exception(
                                                "Không tìm thấy người thân cần cập nhật.");

                                        existing.FullName = item.FullName ?? "";
                                        existing.Relationship = item.Relationship ?? "";
                                        existing.PhoneNumber = item.PhoneNumber;
                                        if (item.HasDateOfBirth) existing.DateOfBirth = ReadContactBirthDate(item.DateOfBirth);
                                        existing.Address = item.Address;
                                        existing.Note = item.Note;
                                    }
                                    else
                                    {
                                        employee.EmergencyContacts.Add(
                                            new EmployeeEmergencyContact
                                            {
                                                EmployeeID = employee.EmployeeID,
                                                FullName = item.FullName ?? "",
                                                Relationship = item.Relationship ?? "",
                                                PhoneNumber = item.PhoneNumber,
                                                DateOfBirth = ReadContactBirthDate(item.DateOfBirth),
                                                Address = item.Address,
                                                Note = item.Note
                                            });
                                    }
                                }

                                break;
                            }

                        // =========================
                        // TÀI KHOẢN NGÂN HÀNG
                        // =========================

                        case "BankAccounts":
                            {
                                var oldAccounts =
                                    JsonSerializer.Deserialize<List<BankAccountApprovalData>>(
                                        detail.OldValue ?? "[]", jsonOptions)
                                    ?? new List<BankAccountApprovalData>();

                                var newAccounts =
                                    JsonSerializer.Deserialize<List<BankAccountApprovalData>>(
                                        detail.NewValue ?? "[]", jsonOptions)
                                    ?? new List<BankAccountApprovalData>();

                                var processedAccountIds = new HashSet<int>();

                                for (int i = 0; i < newAccounts.Count; i++)
                                {
                                    var item = newAccounts[i];

                                    var existingId = item.BankAccountID.HasValue
                                        ? item.BankAccountID > 0 ? item.BankAccountID : null
                                        : i < oldAccounts.Count ? oldAccounts[i].BankAccountID : null;
                                    if (existingId.HasValue)
                                    {
                                        var oldId = existingId.Value;
                                        if (!processedAccountIds.Add(oldId))
                                            throw new Exception("Tài khoản ngân hàng bị lặp trong yêu cầu.");

                                        var existing = employee.BankAccounts
                                            .FirstOrDefault(x =>
                                                x.BankAccountID == oldId);

                                        if (existing == null)
                                            throw new Exception(
                                                "Không tìm thấy tài khoản ngân hàng cần cập nhật.");

                                        existing.BankName = item.BankName ?? "";
                                        existing.AccountNumber = item.AccountNumber ?? "";
                                        existing.AccountHolder = item.AccountHolder ?? "";
                                        existing.BranchName = item.BranchName;
                                        existing.IsPrimary = item.IsPrimary;
                                        existing.IsActive = item.IsActive;
                                        existing.Note = item.Note;
                                    }
                                    else
                                    {
                                        employee.BankAccounts.Add(
                                            new EmployeeBankAccount
                                            {
                                                EmployeeID = employee.EmployeeID,
                                                BankName = item.BankName ?? "",
                                                AccountNumber = item.AccountNumber ?? "",
                                                AccountHolder = item.AccountHolder ?? "",
                                                BranchName = item.BranchName,
                                                IsPrimary = item.IsPrimary,
                                                IsActive = item.IsActive,
                                                Note = item.Note
                                            });
                                    }
                                }

                                break;
                            }

                        // =========================
                        // TÀI LIỆU MỚI
                        // =========================

                        case "Document.Add":
                            {
                                var documentData =
                                    JsonSerializer.Deserialize<DocumentApprovalData>(
                                        detail.NewValue ?? "null", jsonOptions);

                                if (documentData == null)
                                    throw new Exception("Thông tin tài liệu không hợp lệ.");

                                if (string.IsNullOrWhiteSpace(documentData.StoredFileName) ||
                                    string.IsNullOrWhiteSpace(documentData.FilePath))
                                {
                                    throw new Exception("Không tìm thấy đường dẫn file tài liệu.");
                                }

                                var storedFileName =
                                    Path.GetFileName(documentData.StoredFileName);

                                if (storedFileName != documentData.StoredFileName || !EmployeeChangeFiles.SafeLeaf(storedFileName))
                                    throw new Exception("Tên file không hợp lệ.");

                                var pendingPrefix =
                                    $"/uploads/pending-employee-documents/{employee.EmployeeID}/";

                                if (documentData.FilePath != pendingPrefix + storedFileName)
                                {
                                    throw new Exception("Đường dẫn file chờ duyệt không hợp lệ.");
                                }

                                var webRoot = environment.WebRootPath;

                                if (string.IsNullOrWhiteSpace(webRoot))
                                    webRoot = Path.Combine(
                                        Directory.GetCurrentDirectory(), "wwwroot");

                                var sourcePath = Path.Combine(
                                    webRoot,
                                    "uploads",
                                    "pending-employee-documents",
                                    employee.EmployeeID.ToString(),
                                    storedFileName);

                                if (!System.IO.File.Exists(sourcePath))
                                    throw new Exception(
                                        $"Không tìm thấy file chờ duyệt: {storedFileName}");

                                var destinationFolder = Path.Combine(
                                    webRoot,
                                    "uploads",
                                    "employee-documents",
                                    employee.EmployeeID.ToString());

                                Directory.CreateDirectory(destinationFolder);

                                var destinationPath = Path.Combine(
                                    destinationFolder, storedFileName);

                                if (System.IO.File.Exists(destinationPath))
                                    throw new Exception("File tài liệu đã tồn tại.");

                                System.IO.File.Move(sourcePath, destinationPath);

                                movedFiles.Add((sourcePath, destinationPath));

                                employee.Documents.Add(
                                    new EmployeeDocument
                                    {
                                        EmployeeID = employee.EmployeeID,
                                        DocumentName = documentData.DocumentName ?? "",
                                        DocumentType = documentData.DocumentType ?? "",
                                        FileName = documentData.FileName ?? storedFileName,
                                        FilePath =
                                            $"/uploads/employee-documents/{employee.EmployeeID}/{storedFileName}",
                                        ContentType = documentData.ContentType ?? "",
                                        FileSize = documentData.FileSize,
                                        UploadDate = DateTime.Now,
                                        Description = documentData.Description
                                    });

                                break;
                            }

                        default:
                            if (detail.FieldKey.StartsWith("Education.", StringComparison.Ordinal) &&
                                int.TryParse(detail.FieldKey["Education.".Length..], out var educationId))
                            {
                                var education = employee.Educations.SingleOrDefault(row => row.EducationID == educationId)
                                    ?? throw new Exception("Không tìm thấy học vấn cần cập nhật.");
                                var update = JsonSerializer.Deserialize<EducationApprovalData>(detail.NewValue ?? "null", jsonOptions)
                                    ?? throw new Exception("Dữ liệu học vấn không hợp lệ.");
                                education.SchoolName = update.SchoolName ?? "";
                                education.Major = update.Major;
                                education.Degree = update.Degree;
                                education.EducationLevel = update.EducationLevel;
                                education.StartDate = update.StartDate;
                                education.EndDate = update.EndDate;
                                education.Description = update.Description;
                                break;
                            }
                            if (detail.FieldKey.StartsWith("EmergencyContact.", StringComparison.Ordinal) &&
                                int.TryParse(detail.FieldKey["EmergencyContact.".Length..], out var contactId))
                            {
                                var contact = employee.EmergencyContacts.SingleOrDefault(row => row.EmergencyContactID == contactId)
                                    ?? throw new Exception("Không tìm thấy người thân cần cập nhật.");
                                var update = JsonSerializer.Deserialize<EmergencyContactApprovalData>(detail.NewValue ?? "null", jsonOptions)
                                    ?? throw new Exception("Dữ liệu người thân không hợp lệ.");
                                contact.FullName = update.FullName ?? "";
                                contact.Relationship = update.Relationship ?? "";
                                contact.PhoneNumber = update.PhoneNumber;
                                if (update.HasDateOfBirth) contact.DateOfBirth = ReadContactBirthDate(update.DateOfBirth);
                                contact.Address = update.Address;
                                contact.Note = update.Note;
                                break;
                            }
                            if (detail.FieldKey.StartsWith("BankAccount.", StringComparison.Ordinal) &&
                                int.TryParse(detail.FieldKey["BankAccount.".Length..], out var bankId))
                            {
                                var account = employee.BankAccounts.SingleOrDefault(row => row.BankAccountID == bankId)
                                    ?? throw new Exception("Không tìm thấy tài khoản ngân hàng cần cập nhật.");
                                var update = JsonSerializer.Deserialize<BankAccountApprovalData>(detail.NewValue ?? "null", jsonOptions)
                                    ?? throw new Exception("Dữ liệu tài khoản ngân hàng không hợp lệ.");
                                account.BankName = update.BankName ?? "";
                                account.AccountNumber = update.AccountNumber ?? "";
                                account.AccountHolder = update.AccountHolder ?? "";
                                account.BranchName = update.BranchName;
                                account.IsPrimary = update.IsPrimary;
                                account.IsActive = update.IsActive;
                                account.Note = update.Note;
                                break;
                            }
                            throw new Exception(
                                $"Chưa hỗ trợ duyệt loại thay đổi: {detail.FieldKey}");
                    }
                }

                if (employee.Profile is { } profile)
                {
                    // Older requests keep their FieldKeys. Enrich only an address actually changed by this request.
                    foreach (var kind in new[] { "Permanent", "Temporary" })
                    {
                        var changed = request.Details.Any(d => d.FieldKey.Replace("Profile.", "", StringComparison.Ordinal)
                            is var key && (key == kind + "ProvinceCode" || key == kind + "WardCode" || key == kind + "AddressDetail" || key == kind + "AddressSnapshot"));
                        if (!changed) continue;
                        var permanent = kind == "Permanent";
                        var p = permanent ? profile.PermanentProvinceCode : profile.TemporaryProvinceCode;
                        var w = permanent ? profile.PermanentWardCode : profile.TemporaryWardCode;
                        var detail = permanent ? profile.PermanentAddressDetail : profile.TemporaryAddressDetail;
                        var json = permanent ? profile.PermanentAddressSnapshot : profile.TemporaryAddressSnapshot;
                        var snapshot = AdministrativeAddressSnapshot.Read(json);
                        if ((p is not null && addresses.Province(p) is null) || (w is not null && !addresses.ValidNew(p, w)))
                            throw new RequestRuleException("Địa chỉ đề xuất chưa xác minh được theo danh mục hợp lệ.");
                        if (snapshot is null || snapshot.ProvinceCode != p || snapshot.WardCode != w || snapshot.AddressDetail != detail)
                        {
                            var state = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
                            json = addressPersistence.Build(p, w, detail, new AddressInput(), state, kind, json);
                            if (!state.IsValid) throw new RequestRuleException("Địa chỉ đề xuất không hợp lệ.");
                            if (permanent) profile.PermanentAddressSnapshot = json; else profile.TemporaryAddressSnapshot = json;
                        }
                    }
                }
                // Kiểm tra thông tin bắt buộc trước khi lưu
                if (string.IsNullOrWhiteSpace(employee.LastName) ||
                    string.IsNullOrWhiteSpace(employee.FirstName))
                {
                    throw new Exception(
                        "Họ và tên nhân viên không được để trống.");
                }

                // =========================
                // KIỂM TRA TRÙNG DỮ LIỆU
                // =========================

                // Kiểm tra CCCD/CMND
                if (checkIdentityNumber &&
                    !string.IsNullOrWhiteSpace(employee.Profile?.IdentityNumber))
                {
                    var identityNumber = employee.Profile.IdentityNumber.Trim();

                    bool identityExists = await db.EmployeeProfiles
                        .AnyAsync(p =>
                            p.EmployeeID != employee.EmployeeID &&
                            p.IdentityNumber != null &&
                            p.IdentityNumber.Trim() == identityNumber);

                    if (identityExists)
                    {
                        throw new Exception(
                            $"Số CCCD/CMND {identityNumber} đã được sử dụng bởi nhân viên khác.");
                    }
                }

                // Kiểm tra Email
                if (checkEmail &&
                    !string.IsNullOrWhiteSpace(employee.Email))
                {
                    var email = employee.Email.Trim().ToLower();

                    bool emailExists = await db.Employees
                        .AnyAsync(e =>
                            e.EmployeeID != employee.EmployeeID &&
                            e.Email != null &&
                            e.Email.Trim().ToLower() == email);

                    if (emailExists)
                    {
                        throw new Exception(
                            $"Email {employee.Email} đã được sử dụng bởi nhân viên khác.");
                    }
                }

                if (checkEmail && await emailSync.SetFromEmployeeAsync(employee) is { } emailError)
                    throw new InvalidOperationException(emailError);

                // Kiểm tra số điện thoại
                if (checkPhoneNumber &&
                    !string.IsNullOrWhiteSpace(employee.PhoneNumber))
                {
                    var phoneNumber = employee.PhoneNumber.Trim();

                    bool phoneExists = await db.Employees
                        .AnyAsync(e =>
                            e.EmployeeID != employee.EmployeeID &&
                            e.PhoneNumber != null &&
                            e.PhoneNumber.Trim() == phoneNumber);

                    if (phoneExists)
                    {
                        throw new Exception(
                            $"Số điện thoại {phoneNumber} đã được sử dụng bởi nhân viên khác.");
                    }
                }


    }
        private class EducationApprovalData
        {
            public string? SchoolName { get; set; }
            public string? Major { get; set; }
            public string? Degree { get; set; }
            public string? EducationLevel { get; set; }
            public DateTime? StartDate { get; set; }
            public DateTime? EndDate { get; set; }
            public string? Description { get; set; }
        }

        private static string? ReadContactBirthDate(string? value)
        {
            if (!NhatTanHRM.Models.Validation.PartialBirthDateAttribute.TryNormalize(value, out var date))
                throw new Exception("Ngày sinh người thân không hợp lệ.");
            return date;
        }

        private class EmergencyContactApprovalData
        {
            public int? EmergencyContactID { get; set; }
            public string? FullName { get; set; }
            public string? Relationship { get; set; }
            public string? PhoneNumber { get; set; }
            private string? dateOfBirth;
            public string? DateOfBirth { get => dateOfBirth; set { dateOfBirth = value; HasDateOfBirth = true; } }
            [System.Text.Json.Serialization.JsonIgnore] public bool HasDateOfBirth { get; private set; }
            public string? Address { get; set; }
            public string? Note { get; set; }
        }

        // DTO dùng để đọc JSON tài khoản ngân hàng
        private class BankAccountApprovalData
        {
            public int? BankAccountID { get; set; }
            public string? BankName { get; set; }
            public string? AccountNumber { get; set; }
            public string? AccountHolder { get; set; }
            public string? BranchName { get; set; }
            public bool IsPrimary { get; set; }
            public bool IsActive { get; set; }
            public string? Note { get; set; }
        }

        // DTO dùng để đọc JSON tài liệu
        private class DocumentApprovalData
        {
            public string? DocumentName { get; set; }
            public string? DocumentType { get; set; }
            public string? FileName { get; set; }
            public string? StoredFileName { get; set; }
            public string? FilePath { get; set; }
            public string? ContentType { get; set; }
            public long FileSize { get; set; }
            public string? Description { get; set; }
        }
}
