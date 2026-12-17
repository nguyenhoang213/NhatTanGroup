using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

public partial class ReportsController
{
    public async Task<IActionResult> Business(BusinessFilter filter, string? month)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        try
        {
            if (!string.IsNullOrWhiteSpace(month))
            {
                if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var first)) throw new BusinessException("Tháng không hợp lệ.");
                filter.From = first; filter.To = first.AddMonths(1).AddDays(-1);
            }
            return View(await business.Read(filter));
        }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }

    public async Task<IActionResult> BusinessExcel(BusinessFilter filter)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        try
        {
            var model = await business.Read(filter);
            if (!model.Export) return Forbid();
            using var book = new XLWorkbook();
            var sheet = book.Worksheets.Add("Doanh số");
            var headers = new List<string> { "Ngày", "Công ty", "Loại", "Sản phẩm", "Mệnh giá nhập", "Mệnh giá xuất" };
            if (model.Cost) headers.Add("Tiền mua");
            headers.Add("Tiền bán");
            if (model.Cost) headers.Add("CK nhập");
            headers.Add("CK xuất");
            if (model.Cost) headers.Add("Giá vốn đã xuất");
            if (model.Profit) headers.Add("Lợi nhuận gộp");
            if (model.Cost) headers.Add("Hoa hồng được hưởng thẻ giấy");
            headers.Add("Hoa hồng trả khách thẻ giấy");
            if (model.Commissions) { headers.Add("Hoa hồng dự kiến"); headers.Add("Hoa hồng đã chốt"); }
            if (model.Profit && model.Commissions && !model.CommissionAllocationIncomplete) headers.Add("Lợi nhuận sau hoa hồng");
            for (var col = 0; col < headers.Count; col++) sheet.Cell(1, col + 1).Value = headers[col];
            var rows = model.Facts.GroupBy(x => new { x.Date, x.Company, x.Type, x.ProductKey, x.Product }).OrderBy(x => x.Key.Date).ThenBy(x => x.Key.Company);
            var row = 2;
            foreach (var group in rows)
            {
                sheet.Cell(row, 1).Value = group.Key.Date.ToDateTime(TimeOnly.MinValue); sheet.Cell(row, 2).Value = group.Key.Company;
                sheet.Cell(row, 3).Value = group.Key.Type == "paper" ? "Thẻ giấy" : group.Key.Type == "topup" ? "Topup" : group.Key.Type == "pincode" ? "Pincode" : "Điều chỉnh chung";
                sheet.Cell(row, 4).Value = group.Key.Product;
                var values = new List<decimal> { group.Sum(x => x.InNominal), group.Sum(x => x.OutNominal) };
                if (model.Cost) values.Add(group.Sum(x => x.Purchases));
                values.Add(group.Sum(x => x.Revenue));
                if (model.Cost) values.Add(group.Sum(x => x.InNominal - x.Purchases));
                values.Add(group.Sum(x => x.OutNominal - x.Revenue));
                if (model.Cost) values.Add(group.Sum(x => x.Cost));
                if (model.Profit) values.Add(group.Sum(x => x.Gross));
                if (model.Cost) values.Add(group.Sum(x => x.EarnedCommission));
                values.Add(group.Sum(x => x.CustomerCommission));
                if (model.Commissions) { values.Add(group.Sum(x => x.Projected)); values.Add(group.Sum(x => x.Closed)); }
                if (model.Profit && model.Commissions && !model.CommissionAllocationIncomplete) values.Add(group.Sum(x => x.AfterCommission));
                for (var i = 0; i < values.Count; i++) sheet.Cell(row, i + 5).Value = Money.Round(values[i]);
                row++;
            }
            if (row > 2) for (var col = 5; col <= headers.Count; col++) sheet.Cell(row, col).FormulaA1 = $"SUM({sheet.Cell(2, col).Address}:{sheet.Cell(row - 1, col).Address})";
            sheet.Cell(row, 4).Value = "Tổng"; sheet.Row(row).Style.Font.Bold = true;
            sheet.Column(1).Style.DateFormat.Format = "dd/MM/yyyy"; sheet.Columns(5, headers.Count).Style.NumberFormat.Format = "#,##0.00";
            var stocks = book.Worksheets.Add("Tồn và nguồn giá vốn");
            string[] stockHeaders = ["Công ty", "Loại", "Sản phẩm", "Số lượng", "Mệnh giá còn lại", "Giá trị còn lại"];
            for (var i = 0; i < stockHeaders.Length; i++) stocks.Cell(1, i + 1).Value = stockHeaders[i];
            var index = 2;
            foreach (var stock in model.Stock)
            {
                stocks.Cell(index, 1).Value = stock.Company; stocks.Cell(index, 2).Value = stock.Type; stocks.Cell(index, 3).Value = stock.Product;
                if (stock.Quantity.HasValue) stocks.Cell(index, 4).Value = stock.Quantity.Value;
                stocks.Cell(index, 5).Value = stock.Nominal; if (model.Cost) stocks.Cell(index, 6).Value = stock.Value; index++;
            }
            stocks.Columns(4, 6).Style.NumberFormat.Format = "#,##0.##";
            var balances = book.Worksheets.Add("Số dư đối tác");
            string[] balanceHeaders = ["Công ty", "Đối tác", "Loại số dư", "Đầu kỳ", "Tiền nạp", "Giao dịch", "Điều chỉnh/hoa hồng", "Cuối kỳ"];
            for (var i = 0; i < balanceHeaders.Length; i++) balances.Cell(1, i + 1).Value = balanceHeaders[i];
            index = 2;
            foreach (var balance in model.Balances)
            {
                balances.Cell(index, 1).Value = balance.Company; balances.Cell(index, 2).Value = balance.Partner;
                balances.Cell(index, 3).Value = balance.Outgoing ? "Khách hàng" : "Nhà cung cấp";
                balances.Cell(index, 4).Value = balance.Opening; balances.Cell(index, 5).Value = balance.Deposits;
                balances.Cell(index, 6).Value = balance.Usage; balances.Cell(index, 7).Value = balance.Adjustments;
                balances.Cell(index, 8).FormulaA1 = $"D{index}+E{index}-F{index}+G{index}"; index++;
            }
            balances.Columns(4, 8).Style.NumberFormat.Format = "#,##0.00";
            var summary = book.Worksheets.Add("Điều kiện báo cáo");
            summary.Cell(1, 1).Value = "Từ ngày"; summary.Cell(1, 2).Value = filter.From!.Value.ToDateTime(TimeOnly.MinValue);
            summary.Cell(2, 1).Value = "Đến ngày"; summary.Cell(2, 2).Value = filter.To!.Value.ToDateTime(TimeOnly.MinValue);
            summary.Range("B1:B2").Style.DateFormat.Format = "dd/MM/yyyy";
            summary.Cell(3, 1).Value = "Loại"; summary.Cell(3, 2).Value = filter.Type;
            summary.Cell(4, 1).Value = "Công ty"; summary.Cell(4, 2).Value = filter.Company?.ToString() ?? "Theo phạm vi quyền";
            summary.Cell(5, 1).Value = "Lưu ý"; summary.Cell(5, 2).Value = "Nhà cung cấp lọc nguồn nhập; khách hàng lọc phiếu xuất. Hoa hồng là chi phí phát sinh; chi trả không trừ thêm lợi nhuận.";
            if (model.PaymentStatistics) { summary.Cell(6, 1).Value = "Hoa hồng đã chi trong kỳ"; summary.Cell(6, 2).Value = model.Paid; summary.Cell(7, 1).Value = "Hoa hồng còn phải trả đến cuối kỳ"; summary.Cell(7, 2).Value = model.Remaining; }
            foreach (var worksheet in book.Worksheets) { worksheet.Row(1).Style.Font.Bold = true; worksheet.SheetView.FreezeRows(1); worksheet.Columns().AdjustToContents(10, 60); }
            using var stream = new MemoryStream(); book.SaveAs(stream);
            return File(stream.ToArray(), Exports.ExcelType, $"Bao-cao-{filter.From:yyyyMMdd}-{filter.To:yyyyMMdd}.xlsx");
        }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }
}
