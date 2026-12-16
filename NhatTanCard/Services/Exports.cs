using System.Globalization;
using ClosedXML.Excel;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace NhatTanCard.Services;

public record ExportRow(string[] Cells, bool Heading = false);
public record ExportTable(string Title, string[] Headings, List<ExportRow> Rows, string[]? Details = null);

public partial class Exports
{
    public const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public byte[] Excel(ExportTable table)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("NhatTanCard");
        var row = 1;
        sheet.Cell(row++, 1).Value = table.Title;
        sheet.Row(1).Style.Font.SetBold().Font.SetFontSize(16);
        foreach (var detail in table.Details ?? [])
        {
            sheet.Range(row, 1, row, table.Headings.Length).Merge();
            sheet.Cell(row++, 1).Value = detail;
        }
        Write(sheet, row++, table.Headings, true);
        var numericColumns = table.Headings.Select((heading, index) => (heading, index))
            .Where(x => x.heading is "STT" or "Mệnh giá" or "Số lượng" or "CK (%)" or "Thành tiền" or
                "Tổng nhập" or "Tổng xuất" or "Tồn kho" or "Tổng mệnh giá" or "Giá vốn tồn")
            .Select(x => x.index).ToHashSet();
        foreach (var entry in table.Rows) Write(sheet, row++, entry.Cells, entry.Heading, numericColumns);
        sheet.Columns(1, table.Headings.Length).AdjustToContents(16, 55);
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.PageOrientation = table.Headings.Length > 8 ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
        sheet.PageSetup.FitToPages(1, 0);
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    private static void Write(IXLWorksheet sheet, int row, string[] cells, bool heading, HashSet<int>? numeric = null)
    {
        for (var i = 0; i < cells.Length; i++)
        {
            var cell = sheet.Cell(row, i + 1);
            if (numeric?.Contains(i) == true && decimal.TryParse(cells[i], NumberStyles.Number,
                CultureInfo.GetCultureInfo("vi-VN"), out var amount) && Math.Abs(amount) < 10_000_000_000_000m)
            {
                cell.Value = amount;
                cell.Style.NumberFormat.Format = "#,##0.####";
            }
            else cell.Value = cells[i];
        }
        if (heading) sheet.Range(row, 1, row, cells.Length).Style.Font.SetBold();
    }

    private static readonly object FontLock = new();
    private static void EnsurePdfFonts()
    {
        lock (FontLock) GlobalFontSettings.FontResolver ??= new LocalFont();
    }

    public byte[] Pdf(ExportTable table)
    {
        EnsurePdfFonts();
        using var doc = new PdfDocument();
        doc.Info.Title = table.Title;
        var landscape = table.Headings.Length > 8;
        var font = new XFont("Card", 9);
        var bold = new XFont("Card", 9, XFontStyleEx.Bold);
        var title = new XFont("Card", 17, XFontStyleEx.Bold);
        XGraphics gfx = null!;
        double y = 0, pageWidth = 0, pageHeight = 0, cellWidth = 0;
        void Page()
        {
            gfx?.Dispose();
            var page = doc.AddPage();
            page.Size = PdfSharp.PageSize.A4;
            if (landscape) page.Orientation = PdfSharp.PageOrientation.Landscape;
            gfx = XGraphics.FromPdfPage(page);
            pageWidth = page.Width.Point;
            pageHeight = page.Height.Point;
            cellWidth = (pageWidth - 64) / table.Headings.Length;
            y = 40;
            gfx.DrawString(table.Title, title, XBrushes.Black, new XPoint(32, y));
            y += 18;
        }
        void Row(string[] cells, bool heading)
        {
            var textFont = heading ? bold : font;
            var wrapped = cells.Select(c => Wrap(c, gfx, textFont, cellWidth - 8)).ToArray();
            var height = Math.Max(24, wrapped.Max(x => x.Count) * 12 + 10);
            if (y + height > pageHeight - 35)
            {
                Page();
                Row(table.Headings, true);
            }
            for (var i = 0; i < cells.Length; i++)
            {
                var x = 32 + i * cellWidth;
                gfx.DrawRectangle(XPens.LightGray, x, y, cellWidth, height);
                for (var j = 0; j < wrapped[i].Count; j++)
                    gfx.DrawString(wrapped[i][j], textFont, XBrushes.Black, new XPoint(x + 4, y + 13 + j * 12));
            }
            y += height;
        }
        Page();
        foreach (var detail in table.Details ?? [])
            foreach (var text in Wrap(detail, gfx, font, pageWidth - 64))
            {
                gfx.DrawString(text, font, XBrushes.Black, new XPoint(32, y + 8));
                y += 15;
            }
        y += 8;
        Row(table.Headings, true);
        foreach (var entry in table.Rows) Row(entry.Cells, entry.Heading);
        gfx.Dispose();
        using var output = new MemoryStream();
        doc.Save(output, false);
        return output.ToArray();
    }

    private static List<string> Wrap(string value, XGraphics gfx, XFont font, double width)
    {
        var lines = new List<string>();
        var buffer = "";
        foreach (var character in value)
        {
            if (buffer.Length > 0 && (character == '\n' || gfx.MeasureString(buffer + character, font).Width > width))
            {
                lines.Add(buffer);
                buffer = "";
            }
            if (character is not ('\r' or '\n')) buffer += character;
        }
        lines.Add(buffer);
        return lines;
    }

    private sealed class LocalFont : IFontResolver
    {
        public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic) =>
            new((familyName.Equals("Card Serif", StringComparison.OrdinalIgnoreCase) ? "serif-" : "") + (bold ? "bold" : "regular"));
        public byte[] GetFont(string faceName)
        {
            var bold = faceName.EndsWith("bold", StringComparison.Ordinal);
            var serif = faceName.StartsWith("serif-", StringComparison.Ordinal);
            var windows = serif ? (bold ? "timesbd.ttf" : "times.ttf") : (bold ? "arialbd.ttf" : "arial.ttf");
            var path = OperatingSystem.IsWindows()
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), windows)
                : $"/usr/share/fonts/truetype/dejavu/DejaVu{(serif ? "Serif" : "Sans")}{(bold ? "-Bold" : "")}.ttf";
            return File.ReadAllBytes(path);
        }
    }
}


