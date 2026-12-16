using ClosedXML.Excel;
using System.Globalization;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Services;

public static class ScheduleExcel
{
    public static bool IsValid(ScheduleExcelView? view)
    {
        if (view is null || view.Start < new DateOnly(1900, 1, 8) ||
            view.End > new DateOnly(9998, 12, 24) || view.End < view.Start ||
            view.End.DayNumber - view.Start.DayNumber > 365 || view.Sections is not { Length: > 0 and <= 2 }) return false;
        var days = view.End.DayNumber - view.Start.DayNumber + 1;
        long cells = 0;
        foreach (var section in view.Sections)
        {
            if (section is null || section.Rows is null || section.Rows.Length > 10000) return false;
            cells += (long)section.Rows.Length * (days + 1);
            foreach (var row in section.Rows)
                if (row is null || row.Name is null || row.Name.Length > 300 || row.Code is null || row.Code.Length > 100 ||
                    row.Branch is null || row.Branch.Length > 300 || row.Days is null || row.Days.Length != days ||
                    row.Days.Any(text => text is null || text.Length > 32000)) return false;
        }
        return cells <= 300000;
    }

    public static byte[] Create(ScheduleExcelView view)
    {
        if (!IsValid(view)) throw new ArgumentException("Bảng lịch xuất không hợp lệ hoặc quá lớn.");
        using var book = new XLWorkbook();
        var days = view.End.DayNumber - view.Start.DayNumber + 1;
        for (var index = 0; index < view.Sections.Length; index++)
        {
            var section = view.Sections[index];
            var sheet = book.AddWorksheet(index == 0 ? "Lịch nhân viên" : "Lịch thử việc");
            sheet.Cell(1, 1).Value = index == 0 ? "LỊCH NHÂN VIÊN" : "LỊCH THỬ VIỆC";
            sheet.Range(1, 1, 1, days + 1).Merge().Style.Font.SetBold().Font.SetFontSize(16);
            sheet.Cell(2, 1).Value = "Từ " + view.Start.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) +
                " đến " + view.End.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            sheet.Range(2, 1, 2, days + 1).Merge();
            sheet.Cell(3, 1).Value = "Nhân viên";
            string[] weekdays = ["CN", "T2", "T3", "T4", "T5", "T6", "T7"];
            for (var day = 0; day < days; day++)
            {
                var date = view.Start.AddDays(day);
                sheet.Cell(3, day + 2).Value = weekdays[(int)date.DayOfWeek] + " " + date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }
            var header = sheet.Range(3, 1, 3, days + 1);
            header.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#dc2626");
            var line = 4;
            string? branch = null;
            foreach (var row in section.Rows)
            {
                if (view.GroupByBranch && branch != row.Branch)
                {
                    branch = row.Branch;
                    sheet.Cell(line, 1).Value = branch;
                    var group = sheet.Range(line, 1, line, days + 1).Merge();
                    group.Style.Font.Bold = true;
                    group.Style.Fill.BackgroundColor = XLColor.FromHtml("#e2e8f0");
                    line++;
                }
                sheet.Cell(line, 1).Value = row.Name + "\n" + row.Code;
                for (var day = 0; day < days; day++) sheet.Cell(line, day + 2).Value = row.Days[day];
                line++;
            }
            sheet.Columns(1, days + 1).Width = 28;
            sheet.Column(1).Width = 34;
            var used = sheet.Range(1, 1, Math.Max(3, line - 1), days + 1);
            used.Style.Alignment.WrapText = true;
            used.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            for (var row = 4; row < line; row++)
                sheet.Row(row).Height = Math.Clamp(used.Row(row).Cells().Max(cell => cell.GetString().Count(c => c == '\n') + 1) * 16, 24, 300);
            sheet.SheetView.FreezeRows(3);
            sheet.SheetView.FreezeColumns(1);
            sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
            sheet.PageSetup.FitToPages(1, 0);
            sheet.PageSetup.SetRowsToRepeatAtTop(1, 3);
        }
        using var output = new MemoryStream();
        book.SaveAs(output);
        return output.ToArray();
    }
}
