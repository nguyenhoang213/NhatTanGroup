using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

// Presentation only: never changes stored proposals, approval values or historical snapshots.
public sealed class EmployeeChangeDisplay(AdministrativeAddressService addresses)
{
    public const string Empty = "Chưa có thông tin";
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LastName"] = "Họ và tên đệm", ["FirstName"] = "Tên", ["Gender"] = "Giới tính",
        ["DateOfBirth"] = "Ngày sinh", ["Email"] = "Email", ["PhoneNumber"] = "Số điện thoại",
        ["IdentityNumber"] = "Số CCCD/CMND", ["IdentityIssueDate"] = "Ngày cấp CCCD/CMND",
        ["IdentityIssuePlace"] = "Nơi cấp CCCD/CMND", ["Nationality"] = "Quốc tịch",
        ["Ethnicity"] = "Dân tộc", ["Religion"] = "Tôn giáo", ["MaritalStatus"] = "Tình trạng hôn nhân",
        ["PermanentProvinceCode"] = "Tỉnh/thành thường trú", ["PermanentWardCode"] = "Phường/xã thường trú",
        ["PermanentAddressDetail"] = "Địa chỉ thường trú chi tiết", ["PermanentAddressSnapshot"] = "Địa chỉ thường trú đã xác nhận",
        ["TemporaryProvinceCode"] = "Tỉnh/thành tạm trú", ["TemporaryWardCode"] = "Phường/xã tạm trú",
        ["TemporaryAddressDetail"] = "Địa chỉ tạm trú chi tiết", ["TemporaryAddressSnapshot"] = "Địa chỉ tạm trú đã xác nhận",
        ["AvatarPath"] = "Ảnh đại diện", ["Educations"] = "Thông tin học vấn",
        ["EmergencyContacts"] = "Người liên hệ khẩn cấp", ["BankAccounts"] = "Tài khoản ngân hàng",
        ["SchoolName"] = "Trường học", ["Major"] = "Chuyên ngành", ["Degree"] = "Bằng cấp",
        ["EducationLevel"] = "Trình độ học vấn", ["StartDate"] = "Ngày bắt đầu", ["EndDate"] = "Ngày kết thúc",
        ["Description"] = "Mô tả", ["FullName"] = "Họ và tên", ["Relationship"] = "Mối quan hệ",
        ["Address"] = "Địa chỉ", ["Note"] = "Ghi chú", ["BankName"] = "Ngân hàng",
        ["AccountNumber"] = "Số tài khoản", ["AccountHolder"] = "Chủ tài khoản", ["BranchName"] = "Chi nhánh ngân hàng",
        ["IsPrimary"] = "Tài khoản chính", ["IsActive"] = "Đang hoạt động", ["DocumentName"] = "Tên tài liệu",
        ["DocumentType"] = "Loại tài liệu", ["FileName"] = "Tên tệp", ["FileSize"] = "Dung lượng"
    };
    private static readonly HashSet<string> InternalFields = new(StringComparer.OrdinalIgnoreCase)
    { "Id", "EmployeeId", "EducationId", "EmergencyContactId", "BankAccountId", "DocumentId", "StoredFileName", "FilePath", "ContentType", "RowVersion" };
    private static string Property(string? key) => (key ?? "").StartsWith("Profile.", StringComparison.Ordinal)
        ? key![8..] : (key ?? "").StartsWith("Employee.", StringComparison.Ordinal) ? key![9..] : key ?? "";

    public string FieldName(string? key)
    {
        var property = Property(key);
        if (Names.TryGetValue(property, out var name)) return name;
        var family = property.Split('.')[0];
        return family switch
        {
            "Education" => "Thông tin học vấn", "EmergencyContact" => "Người liên hệ khẩn cấp",
            "BankAccount" => "Tài khoản ngân hàng", "Document" when property.EndsWith(".Add", StringComparison.Ordinal) => "Bổ sung tài liệu mới",
            "Document" => "Tài liệu", _ => "Thông tin bổ sung"
        };
    }

    public string Format(string? key, string? value, IEnumerable<EmployeeChangeRequestDetail>? details = null, bool proposed = false)
    {
        var property = Property(key);
        var text = Decode(value);
        if (text is null) return Empty;
        if (property.EndsWith("ProvinceCode", StringComparison.Ordinal) || property.EndsWith("WardCode", StringComparison.Ordinal))
        {
            var snapshotKey = property.StartsWith("Permanent", StringComparison.Ordinal) ? "PermanentAddressSnapshot" : "TemporaryAddressSnapshot";
            var detail = details?.FirstOrDefault(d => Property(d.FieldKey) == snapshotKey);
            var snapshot = AdministrativeAddressSnapshot.Read(Decode(proposed ? detail?.NewValue : detail?.OldValue));
            var province = property.EndsWith("ProvinceCode", StringComparison.Ordinal);
            if (snapshot is not null && text == (province ? snapshot.ProvinceCode : snapshot.WardCode) &&
                (province ? snapshot.ProvinceName : snapshot.WardName) is { Length: > 0 } savedName) return savedName;
            return (province ? addresses.Province(text)?.FullName ?? addresses.Province(text, true)?.FullName
                : addresses.Ward(text)?.FullName ?? addresses.Ward(text, true)?.FullName) ?? $"Chưa xác định địa danh (mã {text})";
        }
        return Render(property, text, 0);
    }

    private static string? Decode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim() == "null") return null;
        try
        {
            using var json = JsonDocument.Parse(value);
            return json.RootElement.ValueKind == JsonValueKind.String ? json.RootElement.GetString() : value;
        }
        catch (JsonException) { return value; }
    }

    private string Render(string property, string? text, int depth)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Trim() == "null") return Empty;
        if (depth > 8) return "Nội dung lồng nhiều cấp";
        try
        {
            using var json = JsonDocument.Parse(text);
            var root = json.RootElement;
            if (root.ValueKind == JsonValueKind.String) return Render(property, root.GetString(), depth + 1);
            if (root.ValueKind == JsonValueKind.Array)
            {
                var items = root.EnumerateArray().Select(item => Render(property, item.GetRawText(), depth + 1)).Where(s => s != Empty).ToArray();
                return items.Length == 0 ? Empty : string.Join("\n\n", items.Select((item, index) => $"Mục {index + 1}:\n{item}"));
            }
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (property.EndsWith("AddressSnapshot", StringComparison.Ordinal) && AdministrativeAddressSnapshot.Read(text) is { } snapshot)
                    return Address(snapshot);
                var lines = root.EnumerateObject().Where(p => !InternalFields.Contains(p.Name))
                    .Select(p => (Name: FieldName(p.Name), Value: Render(p.Name, p.Value.GetRawText(), depth + 1)))
                    .Where(p => p.Value != Empty).Select(p => $"{p.Name}: {p.Value}").ToArray();
                return lines.Length == 0 ? Empty : string.Join("\n", lines);
            }
        }
        catch (JsonException) { }
        if (property == "Gender" && bool.TryParse(text, out var male)) return male ? "Nam" : "Nữ";
        if (bool.TryParse(text, out var flag)) return flag ? "Có" : "Không";
        if ((property.EndsWith("Date", StringComparison.Ordinal) || property == "DateOfBirth") &&
            DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)) return date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (property == "FileSize" && long.TryParse(text, out var size)) return size >= 1024 * 1024
            ? (size / (1024m * 1024)).ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) + " MB"
            : size >= 1024 ? (size / 1024m).ToString("0.##", CultureInfo.GetCultureInfo("vi-VN")) + " KB" : size + " byte";
        return text;
    }

    private static string Address(AdministrativeAddressSnapshot snapshot)
    {
        var current = JoinAddress(snapshot.AddressDetail, snapshot.FullAddress, snapshot.Village?.Name, snapshot.WardName, snapshot.ProvinceName);
        var original = snapshot.OriginalAddress;
        if (original is null) return current;
        var previous = JoinAddress(original.AddressDetail, original.FullAddress, original.Village?.Name, original.WardName, original.DistrictName, original.ProvinceName);
        return previous == Empty || AddressKey(previous) == AddressKey(current) ? current : current + "\nĐịa chỉ trước chuyển đổi: " + previous;
    }

    private static string AddressKey(string value) => string.Join(",", value.Split(',').Select(UnitKey));
    private static string UnitKey(string value) => Regex.Replace(AdministrativeAddressService.Normalize(value).Trim(),
        @"^(thanh pho|tp\.?|tinh|phuong|xa|quan|huyen|thi tran|thi xa|thon|ban|ap)\s+", "");
    private static string JoinAddress(string? detail, string? fallback, params string?[] units)
    {
        var known = units.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).ToArray();
        if (known.Length == 0) return string.IsNullOrWhiteSpace(fallback) ? detail ?? Empty : fallback;
        var parts = (string.IsNullOrWhiteSpace(detail) ? fallback ?? "" : detail).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        while (parts.Count > 0 && known.Any(unit => UnitKey(unit) == UnitKey(parts[^1]))) parts.RemoveAt(parts.Count - 1);
        return string.Join(", ", parts.Concat(known));
    }
}
