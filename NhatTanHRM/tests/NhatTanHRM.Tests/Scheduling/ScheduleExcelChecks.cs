using ClosedXML.Excel;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.Scheduling;

internal static class ScheduleExcelChecks
{
    public static void Run(Action<string, bool> check)
    {
        var start = new DateOnly(2026, 12, 1);
        var view = new ScheduleExcelView(start, start.AddDays(1), true,
        [new("Lịch nhân viên", [new("=1+1", "NV01", "Cơ sở A",
            ["Điều động · Cơ sở B · 19:00–24:00 · Bản nháp", "00:00–07:00\nNghỉ phép · Cả ngày"])]),
         new("Lịch thử việc", [new("Nhân viên thử việc", "NV02", "Cơ sở B", ["", "Nghỉ"])])]);
        using var book = new XLWorkbook(new MemoryStream(ScheduleExcel.Create(view)));
        var sheet = book.Worksheet(1);
        check("Excel lịch giữ thứ tự ngày, nhóm cơ sở, điều động, bản nháp và nghỉ phép",
            sheet.Cell(3, 2).GetString() == "T3 01/12/2026" &&
            sheet.Cell(3, 3).GetString() == "T4 02/12/2026" &&
            sheet.Cell(4, 1).GetString() == "Cơ sở A" &&
            sheet.Cell(5, 2).GetString() == view.Sections[0].Rows[0].Days[0] &&
            sheet.Cell(5, 3).GetString() == view.Sections[0].Rows[0].Days[1]);
        check("Excel lịch giữ tên bắt đầu bằng dấu bằng dưới dạng văn bản",
            sheet.Cell(5, 1).GetString() == "=1+1\nNV01" && !sheet.Cell(5, 1).HasFormula);
        check("Excel có bảng thử việc và giữ ô chưa xếp ca trống",
            book.Worksheet(2).Name == "Lịch thử việc" && book.Worksheet(2).Cell(5, 2).IsEmpty() &&
            book.Worksheet(2).Cell(5, 3).GetString() == "Nghỉ");
        check("Excel lịch từ chối ngày đảo ngược, quá 366 ngày và hàng thiếu ngày",
            !ScheduleExcel.IsValid(view with { End = start.AddDays(-1) }) &&
            !ScheduleExcel.IsValid(view with { End = start.AddDays(366) }) &&
            !ScheduleExcel.IsValid(view with { Sections = [new("", [new("A", "B", "C", [""])])] }));
        check("Xuất Excel lịch được đăng ký với quyền xem lịch",
            EndpointRegistryV2.Find("WorkSchedule", "ExportExcel", "POST") is {} endpoint &&
            EndpointRegistryV2.Template(endpoint) is { Module: "Schedules", Operation: "View" });
    }
}
