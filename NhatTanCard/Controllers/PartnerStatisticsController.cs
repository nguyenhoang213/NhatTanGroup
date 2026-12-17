using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;
using NhatTanCard.Services;
using NhatTanCard.ViewModels;

namespace NhatTanCard.Controllers;

public partial class ReportsController
{
    private async Task<PartnerStatistics> ReadStatistics(StatisticsFilter f)
    {
        if (f.Type is not ("paper" or "pincode" or "topup")) throw new BusinessException("Loại sản phẩm không hợp lệ.");
        var from = f.From ?? new DateOnly(Ledger.Today.Year, Ledger.Today.Month, 1);
        var to = f.To ?? Ledger.Today;
        ElectronicCommissions.CheckPeriod(from, to);
        if (to.DayNumber - from.DayNumber > 366) throw new BusinessException("Thống kê theo ngày hỗ trợ khoảng thời gian tối đa một năm.");
        f.From = from; f.To = to;
        var scope = await access.Scope(f.Type == "paper" ? "report" : "electronic.view", f.Company);
        if (scope.Length == 0) throw new UnauthorizedAccessException();
        var m = new PartnerStatistics { Filter = f, Money = f.Outgoing || f.Type != "paper" || scope.All((await access.Companies("cost")).Contains),
            Export = f.Type == "paper" || scope.All((await access.Companies("electronic.export")).Contains) };
        var names = await db.Companies.AsNoTracking().Where(x => scope.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
        if (f.Type == "paper")
        {
            var flag = f.Outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
            m.Partners = (await db.Partners.AsNoTracking().Where(x => (x.Kind & flag) != 0 && (x.CardScope & PartnerCardScope.Paper) != 0).OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name }).ToListAsync()).Select(x => (x.Id, x.Name)).ToList();
            m.Products = (await db.Products.AsNoTracking().Include(x => x.Carrier).Where(x => x.ScopeCompanyId == null || scope.Contains(x.ScopeCompanyId.Value))
                .OrderBy(x => x.Carrier.Name).ThenBy(x => x.Face).ToListAsync()).Select(x => (x.Id, x.Name ?? x.Carrier.Name + " · " + DocumentExport.N(x.Face) + "đ")).ToList();
            if (f.Outgoing)
            {
                var q = analytics.Sales(scope, f.Company, from, to).Where(x => !x.Internal);
                if (f.Partner is > 0) q = q.Where(x => x.SalePartnerId == f.Partner);
                if (f.Product is > 0) q = q.Where(x => x.ProductId == f.Product);
                var rows = await q.Select(x => new { x.Document.Date, x.Document.CompanyId, PartnerId = x.SalePartnerId ?? 0, x.ProductId,
                    x.Product.Name, Carrier = x.Product.Carrier.Name, x.Face, x.Rate, Quantity = x.Quantity * x.SaleSign,
                    Amount = x.Quantity * x.TransactionUnit * x.SaleSign, Commission = x.Quantity * x.CommissionExpenseUnit * x.SaleSign }).ToListAsync();
                var partners = await db.Partners.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Name);
                m.Facts = rows.Select(x => new StatisticsFact(x.Date, x.CompanyId, names[x.CompanyId], x.PartnerId, partners.GetValueOrDefault(x.PartnerId, "—"),
                    x.ProductId, x.Name ?? x.Carrier + " · " + DocumentExport.N(x.Face) + "đ", x.Rate, x.Quantity, x.Quantity * (decimal)x.Face, x.Amount, x.Face, x.Commission)).ToList();
            }
            else
            {
                var q = db.Documents.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.ConfirmedAt != null && x.Date >= from && x.Date <= to &&
                    (x.Kind == DocumentKind.Receipt || x.Kind == DocumentKind.SupplierReturn || x.Kind == DocumentKind.Reversal &&
                    (x.Original!.Kind == DocumentKind.Receipt || x.Original.Kind == DocumentKind.SupplierReturn)));
                var rows = await q.Include(x => x.Partner).Include(x => x.Original).ThenInclude(x => x!.Partner)
                    .Include(x => x.Lines).ThenInclude(x => x.Product).ThenInclude(x => x.Carrier).ToListAsync();
                foreach (var d in rows)
                {
                    var partner = d.Kind == DocumentKind.Receipt ? d.Partner : d.Original?.Partner;
                    if (f.Partner is > 0 && partner?.Id != f.Partner) continue;
                    var sign = d.Kind == DocumentKind.SupplierReturn || d.Kind == DocumentKind.Reversal && d.Original?.Kind == DocumentKind.Receipt ? -1 : 1;
                    foreach (var x in d.Lines.Where(x => f.Product is not > 0 || x.ProductId == f.Product))
                        m.Facts.Add(new(d.Date, d.CompanyId, names[d.CompanyId], partner?.Id ?? 0, partner?.Name ?? "—", x.ProductId,
                            x.Product.Name ?? x.Product.Carrier.Name + " · " + DocumentExport.N(x.Face) + "đ", x.Rate, x.Quantity * sign, x.Quantity * (decimal)x.Face * sign, m.Money ? x.Amount * sign : 0, x.Face, m.Money ? x.CommissionIncome : 0));
                }
            }
        }
        else
        {
            var pin = f.Type == "pincode";
            var flag = f.Outgoing ? PartnerKind.Customer : PartnerKind.Supplier;
            m.Partners = (await db.ElectronicPartners.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && (x.Kind & flag) != 0).OrderBy(x => x.Name)
                .Select(x => new { x.Id, x.Name, x.CompanyId }).ToListAsync()).Select(x => (x.Id, x.Name + " · " + names[x.CompanyId])).ToList();
            m.Products = (await db.ElectronicProducts.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && (x.Kind == ElectronicProductKind.Pincode) == pin)
                .OrderBy(x => x.Carrier).ThenBy(x => x.Face).ToListAsync()).Select(x => (x.Id, x.Label + " · " + names[x.CompanyId])).ToList();
            var q = db.ElectronicTrades.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && x.Posted && !x.Voided && x.Outgoing == f.Outgoing &&
                x.Date >= from && x.Date <= to && (x.Product.Kind == ElectronicProductKind.Pincode) == pin);
            if (f.Partner is > 0) q = q.Where(x => x.PartnerId == f.Partner);
            if (f.Product is > 0) q = q.Where(x => x.ProductId == f.Product);
            var trades = await q.Include(x => x.Partner).Include(x => x.Product).ToListAsync();
            m.Facts = trades.Select(x => new StatisticsFact(x.Date, x.CompanyId, names[x.CompanyId], x.PartnerId, x.Partner.Name,
                x.ProductId, x.Product.Label, x.Outgoing ? x.SellRate : x.BuyRate, x.Quantity, x.Nominal, x.Outgoing ? x.Revenue : x.Cost, x.Product.Face)).ToList();
            if (f.Outgoing)
            {
                var returns = db.ElectronicReturns.AsNoTracking().Where(x => scope.Contains(x.CompanyId) && !x.Voided && x.Original.Posted && !x.Original.Voided &&
                    x.Date >= from && x.Date <= to && (x.Original.Product.Kind == ElectronicProductKind.Pincode) == pin);
                if (f.Partner is > 0) returns = returns.Where(x => x.Original.PartnerId == f.Partner);
                if (f.Product is > 0) returns = returns.Where(x => x.Original.ProductId == f.Product);
                m.Facts.AddRange((await returns.Include(x => x.Original).ThenInclude(x => x.Product).Include(x => x.Original).ThenInclude(x => x.Partner).ToListAsync())
                    .Select(x => new StatisticsFact(x.Date, x.CompanyId, names[x.CompanyId], x.Original.PartnerId, x.Original.Partner.Name,
                        x.Original.ProductId, x.Original.Product.Label, x.Original.SellRate, -x.Quantity, -x.Nominal, -x.Amount, x.Original.Product.Face)));
            }
        }
        return m;
    }

    public async Task<IActionResult> Statistics(StatisticsFilter filter)
    {
        if (!Request.Query.ContainsKey("type") && !await access.Any("report") && await access.Any("electronic.view")) filter.Type = "topup";
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        try { return View(await ReadStatistics(filter)); }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }

    public async Task<IActionResult> StatisticsExcel(StatisticsFilter filter)
    {
        if (!ModelState.IsValid) return BadRequest("Bộ lọc không hợp lệ.");
        try
        {
            var m = await ReadStatistics(filter);
            if (!m.Export) return Forbid();
            using var book = new XLWorkbook();
            var sheet = book.AddWorksheet(filter.Outgoing ? "Xuất theo khách hàng" : "Nhập theo NCC");
            string[] headers = ["Công ty", filter.Outgoing ? "Khách hàng" : "Nhà cung cấp", "Sản phẩm", "CK (%)", "Số lượng", "Tổng mệnh giá", "Tiền chiết khấu", "Thành tiền"];
            for (var c = 0; c < headers.Length; c++) sheet.Cell(1, c + 1).Value = headers[c];
            if (filter.Type == "paper" && m.Money) { sheet.Cell(1, 9).Value = filter.Outgoing ? "Hoa hồng trả khách" : "Hoa hồng nguồn nhập"; sheet.Cell(1, 10).Value = filter.Outgoing ? "Thực thu" : "Thực trả"; }
            var row = 2;
            var groups = m.Facts.GroupBy(x => new { x.CompanyId, x.Company, x.PartnerId, x.Partner, x.ProductId, x.Product, x.Rate })
                .OrderBy(x => x.Key.Company).ThenBy(x => x.Key.Partner).ThenBy(x => x.Min(r => r.Face)).ThenBy(x => x.Key.Product).ThenBy(x => x.Key.Rate).ToList();
            groups = groups.GroupBy(g => new { g.Key.CompanyId, g.Key.PartnerId }).SelectMany(g => g).ToList();
            foreach (var g in groups)
            {
                sheet.Cell(row, 1).Value = g.Key.Company; sheet.Cell(row, 2).Value = g.Key.Partner; sheet.Cell(row, 3).Value = g.Key.Product;
                if (m.Money) sheet.Cell(row, 4).Value = g.Key.Rate;
                if (filter.Type != "topup") sheet.Cell(row, 5).Value = g.Sum(x => x.Quantity);
                sheet.Cell(row, 6).Value = g.Sum(x => x.Nominal);
                if (m.Money) { sheet.Cell(row, 7).Value = g.Sum(x => x.Nominal - x.Amount); sheet.Cell(row, 8).Value = g.Sum(x => x.Amount); }
                if (filter.Type == "paper" && m.Money) { sheet.Cell(row, 9).Value = g.Sum(x => x.Commission); sheet.Cell(row, 10).Value = g.Sum(x => x.Amount - x.Commission); }
                row++;
            }
            void MergeParties(IXLWorksheet target, int firstRow)
            {
                foreach (var block in groups.GroupBy(g => new { g.Key.CompanyId, g.Key.PartnerId }))
                {
                    var lastRow = firstRow + block.Count() - 1;
                    for (var column = 1; column <= 2; column++)
                    {
                        if (lastRow > firstRow) target.Range(firstRow, column, lastRow, column).Merge();
                        target.Range(firstRow, column, lastRow, column).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
                    }
                    firstRow = lastRow + 1;
                }
            }
            MergeParties(sheet, 2);
            sheet.Cell(row, 1).Value = "Tổng cộng";
            foreach (var column in new[] { 5, 6, 7, 8 }) if ((m.Money || column < 7) && (filter.Type != "topup" || column != 5))
                sheet.Cell(row, column).FormulaA1 = row > 2 ? $"SUM({sheet.Cell(2, column).Address}:{sheet.Cell(row - 1, column).Address})" : "0";
            sheet.Range(row, 1, row, 8).Style.Font.Bold = true;
            if (filter.Type == "paper" && m.Money) foreach (var col in new[] { 9, 10 }) { sheet.Cell(row, col).FormulaA1 = row > 2 ? $"SUM({sheet.Cell(2, col).Address}:{sheet.Cell(row - 1, col).Address})" : "0"; sheet.Cell(row, col).Style.Font.Bold = true; }
            var daily = book.AddWorksheet("Theo ngày");
            daily.Cell(1, 1).Value = "Công ty"; daily.Cell(1, 2).Value = headers[1]; daily.Cell(1, 3).Value = "Sản phẩm"; daily.Cell(1, 4).Value = "CK (%)";
            var days = Enumerable.Range(0, filter.To!.Value.DayNumber - filter.From!.Value.DayNumber + 1).Select(i => filter.From.Value.AddDays(i)).ToArray();
            var width = m.Money ? 2 : 1;
            for (var i = 0; i < days.Length; i++)
            {
                daily.Cell(1, 5 + i * width).Value = days[i].ToDateTime(TimeOnly.MinValue); daily.Cell(1, 5 + i * width).Style.DateFormat.Format = "dd/MM/yyyy";
                if (m.Money) daily.Range(1, 5 + i * width, 1, 6 + i * width).Merge();
                daily.Cell(2, 5 + i * width).Value = "Mệnh giá"; if (m.Money) daily.Cell(2, 6 + i * width).Value = "Thành tiền";
            }
            row = 3;
            foreach (var g in groups)
            {
                daily.Cell(row, 1).Value = g.Key.Company; daily.Cell(row, 2).Value = g.Key.Partner; daily.Cell(row, 3).Value = g.Key.Product;
                if (m.Money) daily.Cell(row, 4).Value = g.Key.Rate;
                var byDate = g.GroupBy(x => x.Date).ToDictionary(x => x.Key);
                for (var i = 0; i < days.Length; i++) { daily.Cell(row, 5 + i * width).Value = byDate.GetValueOrDefault(days[i])?.Sum(x => x.Nominal) ?? 0; if (m.Money) daily.Cell(row, 6 + i * width).Value = byDate.GetValueOrDefault(days[i])?.Sum(x => x.Amount) ?? 0; }
                row++;
            }
            MergeParties(daily, 3);
            var conditions = book.AddWorksheet("Điều kiện"); conditions.Cell(1, 1).Value = "Từ ngày"; conditions.Cell(1, 2).Value = filter.From.Value.ToString("dd/MM/yyyy");
            conditions.Cell(2, 1).Value = "Đến ngày"; conditions.Cell(2, 2).Value = filter.To.Value.ToString("dd/MM/yyyy"); conditions.Cell(3, 1).Value = "Loại"; conditions.Cell(3, 2).Value = filter.Type;
            conditions.Cell(4, 1).Value = "Chiều"; conditions.Cell(4, 2).Value = filter.Outgoing ? "Xuất" : "Nhập";
            foreach (var s in new[] { sheet, daily })
            {
                s.Style.Font.FontSize = 11; s.Row(1).Style.Font.Bold = true;
                s.SheetView.FreezeRows(s == daily ? 2 : 1);
                var firstDataRow = s == daily ? 3 : 2;
                var lastDataRow = s.LastRowUsed()!.RowNumber();
                if (lastDataRow >= firstDataRow)
                    s.Range(firstDataRow, 4, lastDataRow, s.LastColumnUsed()!.ColumnNumber()).Style.NumberFormat.Format = "#,##0.####";
                if (s == daily) s.Range(1, 5, 1, s.LastColumnUsed()!.ColumnNumber()).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                s.Columns().AdjustToContents(12, 45);
                s.RangeUsed()!.Style.Border.OutsideBorder = XLBorderStyleValues.Thin; s.PageSetup.FitToPages(1, 0);
            }
            daily.SheetView.FreezeColumns(4); conditions.Columns().AdjustToContents();
            using var output = new MemoryStream(); book.SaveAs(output);
            return File(output.ToArray(), Exports.ExcelType, $"Thong-ke-{filter.Type}-{(filter.Outgoing ? "xuat" : "nhap")}-{filter.From:yyyyMMdd}-{filter.To:yyyyMMdd}.xlsx");
        }
        catch (BusinessException e) { return BadRequest(e.Message); }
    }
}
