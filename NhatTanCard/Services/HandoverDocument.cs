using NhatTanCard.Models;

namespace NhatTanCard.Services;

public sealed record HandoverRange(string Start, string End);
public sealed record HandoverGroup(int Number, string Item, long Quantity, IReadOnlyList<HandoverRange> Ranges);

public sealed record HandoverDocument(DateOnly Date, IReadOnlyList<(string Label, string Value)> Details,
    IReadOnlyList<HandoverGroup> Groups)
{
    public const string Title = "BIÊN BẢN BÀN GIAO HÀNG HÓA";
    public const string Introduction = "Hai bên cùng thống nhất bàn giao số lượng hàng hóa như sau:";
    public const string Unit = "Thẻ";
    public const string Condition = "Hàng mới";
    public const string SignatureNote = "(Ký, họ tên)";
    public static IReadOnlyList<string> Headings { get; } =
        ["STT", "Tên, nhãn hiệu, quy cách,\nphẩm chất, SP, HH", "Đơn vị", "Số lượng", "Sêri", "", "Trạng thái"];
    public static IReadOnlyList<int> ColumnWidths { get; } = [12, 25, 9, 10, 16, 16, 12];
    public string DateLine => $"Ngày {Date.Day} tháng {Date.Month} năm {Date.Year}";
    public long TotalQuantity => Groups.Sum(x => x.Quantity);

    public static string? ReceivingAddress(Document document) =>
        document.DeliveryAddress ?? (document.ConfirmedAt == null ? document.Company.Address : document.SenderAddress);

    public static HandoverDocument From(Document document)
    {
        var reason = $"Căn cứ PX số {document.Number} ngày {document.Date:d/M/yyyy}";
        if (!string.IsNullOrWhiteSpace(document.Reason)) reason += $" – {document.Reason}";

        (string Label, string Value)[] details =
        [
            ("Bên giao", document.Sender ?? ""),
            ("Địa chỉ", document.SenderAddress ?? ""),
            ("Lý do xuất", reason),
            ("Bên nhận", document.Receiver ?? ""),
            ("Địa chỉ nhận hàng", ReceivingAddress(document) ?? "")
        ];
        var groups = document.Lines.GroupBy(line => (line.CarrierName, line.Face))
            .OrderBy(group => group.Key.CarrierName).ThenBy(group => group.Key.Face)
            .Select((group, index) => new HandoverGroup(index + 1,
                $"Thẻ {group.Key.CarrierName} MG {DocumentExport.N(group.Key.Face)} đ",
                group.Sum(line => line.Quantity),
                group.OrderBy(line => line.Start, StringComparer.Ordinal)
                    .Select(line => new HandoverRange(line.Start, line.End)).ToList()))
            .ToList();
        return new(document.Date, details, groups);
    }
}
