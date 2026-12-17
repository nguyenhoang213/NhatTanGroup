using System.Globalization;
using NhatTanCard.Models;

namespace NhatTanCard.Services;

public static class DocumentExport
{
    public static string N(decimal value) => value.ToString("#,0.##", CultureInfo.GetCultureInfo("vi-VN"));
    public static ExportTable Build(Document d, bool showCost)
    {
        var visible = d.Kind == DocumentKind.Sale || d.Kind == DocumentKind.CustomerReturn || showCost;
        var details = new[] { $"Số phiếu: {d.Number}   •   Ngày: {d.Date:dd/MM/yyyy}", $"Công ty: {d.Company.Name}",
            $"Đối tác: {d.Receiver ?? d.Partner?.Name}", $"Trạng thái: {(d.ConfirmedAt == null ? "Nháp" : "Đã xác nhận")}" };
        if (d.DiscountReconciliation != null)
            details = [.. details, "Hình thức chiết khấu: Đối soát riêng",
                $"Tiền thu theo mệnh giá: {N(d.Lines.Sum(x => x.Quantity * (decimal)x.Face))} ₫"];
        var rows = new List<ExportRow>();
        foreach (var line in d.Lines)
        {
            string[] cells = [line.CarrierName ?? "", N(line.Face), line.Start, line.End, N(line.Quantity)];
            var money = new List<string> { N(line.Rate), line.CompensationRate.HasValue ? N(line.CompensationRate.Value) : "", N(line.Amount) };
            if (showCost) money.Add(N(line.CommissionIncome));
            money.Add(N(line.CommissionExpense));
            rows.Add(new(visible ? [.. cells, .. money] : cells));
        }
        var totalMoney = new List<string> { "", "", N(d.Lines.Sum(x => x.Amount)) };
        if (showCost) totalMoney.Add(N(d.Lines.Sum(x => x.CommissionIncome)));
        totalMoney.Add(N(d.Lines.Sum(x => x.CommissionExpense)));
        rows.Add(new(visible ? ["Tổng cộng", "", "", "", N(d.Lines.Sum(x => x.Quantity)), .. totalMoney]
            : ["Tổng cộng", "", "", "", N(d.Lines.Sum(x => x.Quantity))], true));
        string[] headings = ["Nhà mạng", "Mệnh giá", "Sêri đầu", "Sêri cuối", "Số lượng"];
        var financialHeaders = new List<string> { "CK thật (%)", "CK bù (%)", "Tiền hàng" };
        if (showCost) financialHeaders.Add("Hoa hồng hưởng");
        financialHeaders.Add("Hoa hồng trả khách");
        return new(Ledger.Title(d.Kind).ToUpperInvariant(), visible ? [.. headings, .. financialHeaders] : headings, rows, details);
    }
}

