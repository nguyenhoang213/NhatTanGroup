using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services.Payroll;

public static class PayrollSalaryExcel
{
    public static readonly string[] Headers = ["EmployeeCode", "MonthlySalary", "RequiredDays", "TemplateCode", "TemplateVersion", "EffectiveFrom", "EffectiveUntil", "Reason", "Note"];
    public static byte[] Write(IReadOnlyList<PayrollSalaryExcelRow> rows, IReadOnlyList<string> parameters)
    {
        using var workbook = new XLWorkbook(); var sheet = workbook.AddWorksheet("ThietLapLuong");
        var headers = Headers.Concat(parameters.Select(p => "PARAM:" + p)).ToArray();
        for (var c = 0; c < headers.Length; c++) sheet.Cell(1, c + 1).Value = headers[c];
        var n = 2;
        foreach (var row in rows)
        {
            // Text preserves exact decimal values through Excel's 15-digit numeric storage limit.
            string[] cells = [row.EmployeeCode, row.MonthlySalary?.ToString(CultureInfo.InvariantCulture) ?? "", row.RequiredDays?.ToString(CultureInfo.InvariantCulture) ?? "",
                row.TemplateCode, row.TemplateVersion?.ToString(CultureInfo.InvariantCulture) ?? "", row.EffectiveFrom?.ToString("yyyy-MM-dd") ?? "",
                row.EffectiveUntil?.ToString("yyyy-MM-dd") ?? "", row.Reason, row.Note ?? ""];
            for (var c = 0; c < cells.Length; c++) sheet.Cell(n, c + 1).Value = cells[c];
            for (var c = 0; c < parameters.Count; c++)
                if (row.Parameters.TryGetValue(parameters[c], out var value)) sheet.Cell(n, Headers.Length + c + 1).Value = value.ToString(CultureInfo.InvariantCulture);
            n++;
        }
        sheet.Row(1).Style.Font.Bold = true; sheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#fee2e2");
        sheet.SheetView.FreezeRows(1); sheet.Columns().Width = 22; sheet.Column(1).Width = 18;
        var guide = workbook.AddWorksheet("HuongDan");
        string[] notes = ["Dùng mã nhân viên và mã mẫu; không đối chiếu bằng họ tên.", "Số tiền/công: không có phân cách hàng nghìn, dấu chấm cho phần thập phân.",
            "Ô trống không được hiểu là 0. Lương, công yêu cầu, mẫu, phiên bản, ngày hiệu lực và lý do là bắt buộc.",
            "Ngày hiệu lực yyyy-MM-dd. File chỉ chứa cấu hình lương, không nhập thưởng/khấu trừ kỳ lương.",
            "PARAM:MA_BIEN là tham số cá nhân của mẫu. Không nhập giá trị cho thành phần công thức/thủ công kỳ lương.",
            "Xuất dữ liệu không tạo phiên bản mới. Sửa ngày hiệu lực/lý do trước khi nhập lại.",
            "Xem trước và xác nhận trong ứng dụng mới lưu. Không dùng công thức Excel trong vùng nhập."];
        for (var i = 0; i < notes.Length; i++) guide.Cell(i + 1, 1).Value = notes[i]; guide.Column(1).Width = 120;
        using var stream = new MemoryStream(); workbook.SaveAs(stream); return stream.ToArray();
    }

    public static IReadOnlyList<PayrollSalaryExcelRow> Read(byte[] content)
    {
        if (content.Length > 5 * 1024 * 1024) throw new PayrollFormulaException("File vượt quá 5 MB.");
        try
        {
            using (var zip = new ZipArchive(new MemoryStream(content), ZipArchiveMode.Read))
                if (zip.Entries.Count > 2000 || zip.Entries.Sum(e => e.Length) > 40 * 1024 * 1024)
                    throw new PayrollFormulaException("File Excel vượt giới hạn dữ liệu giải nén.");
            using var workbook = new XLWorkbook(new MemoryStream(content));
            var sheet = workbook.Worksheets.First(); var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0; var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
            if (lastRow < 2 || lastRow > 501 || lastColumn > 265) throw new PayrollFormulaException("File cần từ 1 đến 500 dòng dữ liệu, tối đa 265 cột.");
            var headers = Enumerable.Range(1, lastColumn).Select(c => sheet.Cell(1, c).GetString().Trim()).ToArray();
            if (headers.Distinct(StringComparer.Ordinal).Count() != headers.Length || Headers.Any(h => !headers.Contains(h)) ||
                headers.Any(h => !Headers.Contains(h) && (!h.StartsWith("PARAM:", StringComparison.Ordinal) || !System.Text.RegularExpressions.Regex.IsMatch(h[6..], "^[A-Z][A-Z0-9_]{0,63}$"))))
                throw new PayrollFormulaException("Cấu trúc cột không đúng file mẫu hoặc mã tham số không hợp lệ.");
            var result = new List<PayrollSalaryExcelRow>(); var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var r = 2; r <= lastRow; r++)
            {
                var errors = new List<string>();
                string Cell(string name)
                {
                    var cell = sheet.Cell(r, Array.IndexOf(headers, name) + 1);
                    if (cell.HasFormula) { errors.Add($"Cột {name} không được dùng công thức Excel."); return ""; }
                    if (cell.DataType == XLDataType.DateTime) return cell.GetDateTime().ToString("yyyy-MM-dd");
                    return cell.GetString().Trim();
                }
                decimal? Number(string name, bool required = true)
                {
                    var value = Cell(name);
                    if (value == "") { if (required) errors.Add($"Thiếu {name}."); return null; }
                    if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
                    { errors.Add($"{name} phải là số thập phân không phân cách hàng nghìn."); return null; }
                    return number;
                }
                DateOnly? Date(string name, bool required)
                {
                    var value = Cell(name);
                    if (value == "") { if (required) errors.Add($"Thiếu {name}."); return null; }
                    if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) { errors.Add($"{name} dùng yyyy-MM-dd."); return null; }
                    return date;
                }
                var code = Cell("EmployeeCode"); if (code == "") errors.Add("Thiếu mã nhân viên.");
                if (!codes.Add(code)) errors.Add("Mã nhân viên trùng trong file.");
                var salary = Number("MonthlySalary"); var days = Number("RequiredDays");
                if (salary < 0 || days <= 0) errors.Add("Lương phải không âm và công yêu cầu phải lớn hơn 0.");
                var template = Cell("TemplateCode"); var version = Number("TemplateVersion");
                if (template == "" || version is null or < 1 or > int.MaxValue || decimal.Truncate(version.Value) != version) errors.Add("Mã mẫu hoặc phiên bản không hợp lệ.");
                var from = Date("EffectiveFrom", true); var until = Date("EffectiveUntil", false);
                var reason = Cell("Reason"); if (reason == "" || reason.Length > 500) errors.Add("Lý do bắt buộc, tối đa 500 ký tự.");
                var note = Cell("Note"); if (note.Length > 1000) errors.Add("Ghi chú vượt 1000 ký tự.");
                if (until < from) errors.Add("Ngày kết thúc trước ngày bắt đầu.");
                var parameters = new Dictionary<string, decimal>();
                foreach (var h in headers.Where(h => h.StartsWith("PARAM:", StringComparison.Ordinal)))
                    if (Number(h, false) is { } value) parameters.Add(h[6..], value);
                result.Add(new(r, code, salary, days, template, version is >= 1 and <= int.MaxValue ? (int)version : null, from, until, reason, note, parameters, errors));
            }
            return result;
        }
        catch (PayrollFormulaException) { throw; }
        catch (Exception e) when (e is InvalidDataException or ArgumentException or FormatException or System.Xml.XmlException || e.GetType().Namespace?.StartsWith("ClosedXML", StringComparison.Ordinal) == true || e.GetType().Namespace?.StartsWith("DocumentFormat.OpenXml", StringComparison.Ordinal) == true)
        { throw new PayrollFormulaException("Không đọc được file Excel .xlsx hợp lệ."); }
    }
}
