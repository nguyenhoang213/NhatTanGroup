using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class EmployeeChangeDisplayChecks
{
    public static void Run(Action<string, bool> check)
    {
        var catalog = new AdministrativeAddressService(Path.GetFullPath("src/NhatTanHRM.Web/Data/AdministrativeAddress"), NullLogger<AdministrativeAddressService>.Instance);
        var display = new EmployeeChangeDisplay(catalog);
        check("Profile comparison accepts both legacy and prefixed field names", display.FieldName("PermanentProvinceCode") == "Tỉnh/thành thường trú" && display.FieldName("Profile.PermanentProvinceCode") == display.FieldName("PermanentProvinceCode"));
        check("Employee names use the same labels on both comparison screens", display.FieldName("Employee.FirstName") == display.FieldName("FirstName") && display.FieldName("LastName") == "Họ và tên đệm");
        check("Missing values never expose JSON null", new string?[] { null, "", "null", "\"null\"" }.All(value => display.Format("Email", value) == EmployeeChangeDisplay.Empty));
        check("Gender is displayed as a Vietnamese value", display.Format("Gender", "true") == "Nam" && display.Format("Gender", "false") == "Nữ");
        check("Change dates are readable without ISO timestamp syntax", display.Format("IdentityIssueDate", "\"2026-12-13T00:00:00\"") == "13/12/2026");
        check("Province codes preserve leading zeros while resolving a name", display.Format("PermanentProvinceCode", "\"01\"") == catalog.Province("01")!.FullName && display.Format("PermanentProvinceCode", "01") == catalog.Province("01")!.FullName);
        check("Unknown address codes are explicitly identified", display.Format("PermanentWardCode", "\"99999\"").Contains("Chưa xác định địa danh"));
        var bank = JsonSerializer.Serialize(new { BankName = "Ngân hàng A", AccountNumber = "001234", IsPrimary = true, Note = (string?)null, BankAccountID = 17 });
        var rendered = display.Format("BankAccount.Add", bank);
        check("Bank comparisons show labels and retain the full account number", rendered.Contains("Ngân hàng: Ngân hàng A") && rendered.Contains("Số tài khoản: 001234") && rendered.Contains("Tài khoản chính: Có"));
        check("Collection comparison hides null fields and internal identifiers", !rendered.Contains("null") && !rendered.Contains("BankAccountID") && !rendered.Contains('{'));
        var education = JsonSerializer.Serialize(new[] { new { SchoolName = "Trường A", StartDate = new DateTime(2020, 9, 1), EndDate = (DateTime?)null } });
        var study = display.Format("Educations", education);
        check("Historical collection arrays are rendered as readable sections", study.Contains("Mục 1:") && study.Contains("Trường học: Trường A") && study.Contains("Ngày bắt đầu: 01/09/2020") && !study.Contains("null"));
        var snapshot = new AdministrativeAddressSnapshot("01", "Thành phố Hà Nội", "00454", "Xã Đông Anh",
            "Thôn Lực Canh, xã Đông Anh, Tp Hà Nội", "Thôn Lực Canh, xã Đông Anh, Tp Hà Nội, Thôn Lực Canh, Xã Đông Anh, Thành phố Hà Nội", "historical",
            Village: new(null, "Thôn Lực Canh", "00454", true, null));
        var saved = JsonSerializer.Serialize(snapshot.ToJson());
        var formatted = display.Format("Profile.PermanentAddressSnapshot", saved);
        check("Snapshot comparison does not repeat administrative suffixes", formatted == "Thôn Lực Canh, Xã Đông Anh, Thành phố Hà Nội");
        check("Display formatting never changes the saved address snapshot", JsonSerializer.Serialize(snapshot.ToJson()) == saved);
        var historical = snapshot with { ProvinceName = "Tên tỉnh tại thời điểm đề xuất" };
        var details = new[] { new EmployeeChangeRequestDetail { FieldKey = "Profile.PermanentAddressSnapshot", OldValue = JsonSerializer.Serialize(historical.ToJson()), NewValue = saved } };
        check("Location labels prefer the matching historical snapshot on each side", display.Format("PermanentProvinceCode", "\"01\"", details) == historical.ProvinceName && display.Format("PermanentProvinceCode", "\"01\"", details, true) == snapshot.ProvinceName);
        var converted = snapshot with { OriginalAddress = new("02", "Tỉnh cũ", "001", "Huyện cũ", "00001", "Xã cũ", "Số 1", "Số 1, Xã cũ, Huyện cũ, Tỉnh cũ") };
        check("Distinct addresses before conversion remain visible", display.Format("Profile.PermanentAddressSnapshot", JsonSerializer.Serialize(converted.ToJson())).Contains("Địa chỉ trước chuyển đổi: Số 1, Xã cũ, Huyện cũ, Tỉnh cũ"));
        var document = JsonSerializer.Serialize(new { DocumentName = "Bằng cấp", FileName = "bang.pdf", FilePath = "/private/secret.pdf", StoredFileName = "internal.pdf", FileSize = 2048 });
        var file = display.Format("Document.Add", document);
        check("Document comparison shows file labels and size without storage paths", file.Contains("Tên tệp: bang.pdf") && file.Contains("Dung lượng: 2 KB") && !file.Contains("private") && !file.Contains("internal.pdf"));
    }
}
