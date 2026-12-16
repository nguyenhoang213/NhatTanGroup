using ClosedXML.Excel;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace NhatTanCard.Services;

public partial class Exports
{
    public byte[] Excel(HandoverDocument document)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Biên bản bàn giao");
        sheet.ShowGridLines = false;
        sheet.Style.Font.SetFontName("Times New Roman").Font.SetFontSize(12);
        sheet.Style.Alignment.SetVertical(XLAlignmentVerticalValues.Center);
        sheet.RowHeight = 15.75;
        double[] widths = [16.7, 33.7, 12.6, 13.7, 20.7, 20.7, 15.1];
        for (var index = 0; index < widths.Length; index++) sheet.Column(index + 1).Width = widths[index];

        IXLRange Cell(int first, int last, int column, int right, XLCellValue value, bool center = true, bool border = false)
        {
            var range = sheet.Range(first, column, last, right);
            if (first != last || column != right) range.Merge();
            range.FirstCell().Value = value;
            range.Style.Alignment.SetHorizontal(center ? XLAlignmentHorizontalValues.Center : XLAlignmentHorizontalValues.Left);
            range.Style.Alignment.SetWrapText();
            if (border) range.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
            return range;
        }

        Cell(1, 1, 1, 7, HandoverDocument.Title).Style.Font.SetBold();
        Cell(2, 2, 1, 7, document.DateLine);
        var row = 4;
        foreach (var (label, value) in document.Details)
        {
            Cell(row, row, 1, 1, label + ":", false);
            Cell(row, row, 2, 7, value, false);
            sheet.Row(row).Height = 15.75 * Math.Max(1, (value.Length + 100) / 101);
            row++;
        }
        Cell(row, row, 1, 7, HandoverDocument.Introduction, false);
        var header = ++row;
        foreach (var column in new[] { 1, 2, 3, 4, 5, 7 })
            Cell(row, row, column, column == 5 ? 6 : column,
                HandoverDocument.Headings[column - 1], border: true).Style.Font.SetBold();
        sheet.Row(row++).Height = 31.5;

        foreach (var group in document.Groups)
        {
            var end = row + group.Ranges.Count - 1;
            Cell(row, end, 1, 1, group.Number, border: true);
            Cell(row, end, 2, 2, group.Item, center: false, border: true);
            Cell(row, end, 3, 3, HandoverDocument.Unit, border: true);
            Cell(row, end, 4, 4, group.Quantity, border: true).Style.NumberFormat.SetFormat("#,##0");
            Cell(row, end, 7, 7, HandoverDocument.Condition, border: true);
            foreach (var range in group.Ranges)
            {
                Cell(row, row, 5, 5, range.Start, border: true).Style.NumberFormat.SetFormat("@");
                Cell(row, row, 6, 6, range.End, border: true).Style.NumberFormat.SetFormat("@");
                sheet.Row(row++).Height = 15.75 * Math.Max(1, (Math.Max(range.Start.Length, range.End.Length) + 17) / 18);
            }
        }
        Cell(row, row, 1, 3, "Tổng cộng", border: true).Style.Font.SetBold();
        var total = Cell(row, row, 4, 4, document.TotalQuantity, border: true);
        total.Style.NumberFormat.SetFormat("#,##0");
        total.Style.Font.SetBold();
        for (var column = 5; column <= 7; column++) Cell(row, row, column, column, "", border: true);
        row += 2;
        Cell(row, row, 2, 2, "Bên giao");
        Cell(row, row, 6, 6, "Bên nhận");
        row++;
        Cell(row, row, 2, 2, HandoverDocument.SignatureNote);
        Cell(row, row, 6, 6, HandoverDocument.SignatureNote);
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.Margins.Left = sheet.PageSetup.Margins.Right = 0.7;
        sheet.PageSetup.Margins.Top = sheet.PageSetup.Margins.Bottom = 0.75;
        sheet.PageSetup.SetRowsToRepeatAtTop(header, header);
        sheet.PageSetup.PrintAreas.Add($"A1:G{row + 4}");
        sheet.PageSetup.FitToPages(1, 0);
        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }

    public byte[] Pdf(HandoverDocument document)
    {
        EnsurePdfFonts();
        using var pdf = new PdfDocument();
        pdf.Info.Title = HandoverDocument.Title;
        var regular = new XFont("Card Serif", 11);
        var bold = new XFont("Card Serif", 11, XFontStyleEx.Bold);
        var title = new XFont("Card Serif", 14, XFontStyleEx.Bold);
        var pen = new XPen(XColors.Black, 0.55);
        const double marginX = 50, marginY = 54, lineHeight = 13, headerHeight = 32;
        XGraphics graphics = null!;
        var edges = new double[8];
        double y = 0, bottom = 0;

        void Text(string value, XFont font, double x, double top, double width, double height, bool center)
        {
            var lines = Wrap(value, graphics, font, width);
            var lineTop = top + (height - lines.Count * lineHeight) / 2;
            foreach (var line in lines)
            {
                graphics.DrawString(line, font, XBrushes.Black, new XRect(x, lineTop, width, lineHeight),
                    center ? XStringFormats.Center : XStringFormats.CenterLeft);
                lineTop += lineHeight;
            }
        }

        void Cell(int column, int span, double top, double height, string value, XFont font, bool center = true)
        {
            var left = edges[column];
            var width = edges[column + span] - left;
            graphics.DrawRectangle(pen, left, top, width, height);
            Text(value, font, left + 4, top, width - 8, height, center);
        }

        void Page(bool first)
        {
            graphics?.Dispose();
            var page = pdf.AddPage();
            page.Size = PageSize.A4;
            page.Orientation = PageOrientation.Landscape;
            graphics = XGraphics.FromPdfPage(page);
            var width = page.Width.Point - marginX * 2;
            bottom = page.Height.Point - marginY;
            edges[0] = marginX;
            for (var i = 0; i < 7; i++) edges[i + 1] = edges[i] + width * HandoverDocument.ColumnWidths[i] / 100;
            y = marginY;
            if (first)
            {
                Text(HandoverDocument.Title, title, marginX, y, width, 18, true);
                y += 18;
                Text(document.DateLine, regular, marginX, y, width, 16, true);
                y += 27;
                foreach (var (label, value) in document.Details)
                {
                    var height = Math.Max(16, Wrap(value, graphics, regular, edges[7] - edges[1] - 4).Count * lineHeight + 3);
                    Text(label + ":", regular, marginX, y, edges[1] - marginX, height, false);
                    Text(value, regular, edges[1], y, edges[7] - edges[1] - 4, height, false);
                    y += height;
                }
                Text(HandoverDocument.Introduction, regular, marginX, y, width, 16, false);
                y += 19;
            }
            foreach (var column in new[] { 0, 1, 2, 3, 4, 6 })
                Cell(column, column == 4 ? 2 : 1, y, headerHeight, HandoverDocument.Headings[column], bold);
            y += headerHeight;
        }

        Page(true);
        foreach (var group in document.Groups)
        {
            var heights = group.Ranges.Select(range => Math.Max(18, Math.Max(
                Wrap(range.Start, graphics, regular, edges[5] - edges[4] - 8).Count,
                Wrap(range.End, graphics, regular, edges[6] - edges[5] - 8).Count) * lineHeight + 4)).ToArray();
            if (y + heights.Sum() > bottom && heights.Sum() <= bottom - marginY - headerHeight) Page(false);
            var first = 0;
            while (first < heights.Length)
            {
                if (y + heights[first] > bottom) Page(false);
                var height = 0d;
                var count = 0;
                while (first + count < heights.Length && y + height + heights[first + count] <= bottom)
                    height += heights[first + count++];
                Cell(0, 1, y, height, group.Number.ToString(), regular);
                Cell(1, 1, y, height, first == 0 ? group.Item : group.Item + " (tiếp)", regular, false);
                Cell(2, 1, y, height, HandoverDocument.Unit, regular);
                Cell(3, 1, y, height, first == 0 ? DocumentExport.N(group.Quantity) : "", regular);
                Cell(6, 1, y, height, HandoverDocument.Condition, regular);
                for (var i = first; i < first + count; i++)
                {
                    Cell(4, 1, y, heights[i], group.Ranges[i].Start, regular);
                    Cell(5, 1, y, heights[i], group.Ranges[i].End, regular);
                    y += heights[i];
                }
                first += count;
            }
        }
        if (y + 95 > bottom) Page(false);
        Cell(0, 3, y, 19, "Tổng cộng", bold);
        Cell(3, 1, y, 19, DocumentExport.N(document.TotalQuantity), bold);
        for (var i = 4; i < 7; i++) Cell(i, 1, y, 19, "", regular);
        y += 35;
        foreach (var (column, label) in new[] { (1, "Bên giao"), (5, "Bên nhận") })
        {
            var width = edges[column + 1] - edges[column];
            Text(label, regular, edges[column], y, width, 15, true);
            Text(HandoverDocument.SignatureNote, regular, edges[column], y + 15, width, 15, true);
        }
        graphics.Dispose();
        using var output = new MemoryStream();
        pdf.Save(output, false);
        return output.ToArray();
    }
}
