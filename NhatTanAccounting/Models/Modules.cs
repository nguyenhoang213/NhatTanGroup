namespace NhatTanAccounting.Models;
public record ModuleDefinition(string Key, string Name, string Icon, params (string Key, string Name)[] Operations);
public static class Modules
{
    public static readonly ModuleDefinition[] All = [
        new("Cash", "Tiền mặt", "◈", ("Receipt", "Phiếu thu"), ("Payment", "Phiếu chi"), ("CashTransfer", "Chuyển quỹ"), ("CashCount", "Kiểm kê quỹ")),
        new("Bank", "Ngân hàng", "▤", ("BankReceipt", "Thu ngân hàng"), ("BankPayment", "Chi ngân hàng"), ("BankTransfer", "Chuyển khoản")),
        new("Purchases", "Mua hàng", "↙", ("Purchase", "Mua hàng, dịch vụ"), ("PurchaseReturn", "Trả hàng / giảm giá mua")),
        new("Sales", "Bán hàng", "↗", ("Sale", "Bán hàng, dịch vụ"), ("SaleReturn", "Trả hàng / giảm giá bán")),
        new("Debt", "Công nợ", "⇄", ("Offset", "Bù trừ công nợ")),
        new("Inventory", "Kho hàng", "▦", ("StockIn", "Nhập kho"), ("StockOut", "Xuất kho"), ("StockTransfer", "Chuyển kho"), ("StockAdjust", "Điều chỉnh kiểm kê")),
        new("Advances", "Tạm ứng", "↪", ("Advance", "Tạm ứng nhân viên"), ("AdvanceSettlement", "Quyết toán tạm ứng")),
        new("Payroll", "Tiền lương", "♧", ("PayrollAccrual", "Hạch toán lương"), ("PayrollPayment", "Thanh toán lương")),
        new("Assets", "Tài sản cố định", "▣", ("AssetIncrease", "Ghi tăng tài sản"), ("Depreciation", "Khấu hao"), ("AssetDisposal", "Thanh lý / ghi giảm"), ("AssetTransfer", "Điều chuyển tài sản")),
        new("Tools", "Công cụ dụng cụ", "⚒", ("ToolIncrease", "Ghi nhận công cụ"), ("ToolAllocation", "Phân bổ chi phí"), ("ToolDecrease", "Ghi giảm / điều chuyển")),
        new("General", "Kế toán tổng hợp", "≡", ("Journal", "Chứng từ nghiệp vụ khác"), ("Opening", "Số dư đầu kỳ"), ("Allocation", "Phân bổ chi phí"), ("Closing", "Kết chuyển / kết quả kinh doanh"))
    ];
    public static ModuleDefinition Get(string key) => All.SingleOrDefault(x => x.Key == key) ?? throw new InvalidOperationException("Phân hệ không hợp lệ.");
    public static readonly Dictionary<string,string> Catalogs = new() { ["Department"]="Phòng ban", ["Customer"]="Khách hàng", ["Supplier"]="Nhà cung cấp", ["Employee"]="Nhân viên", ["IncomeExpense"]="Khoản mục thu chi", ["CostItem"]="Khoản mục chi phí", ["Item"]="Hàng hóa, dịch vụ", ["Warehouse"]="Kho hàng", ["Bank"]="Tài khoản ngân hàng", ["CashFund"]="Quỹ tiền mặt", ["Unit"]="Đơn vị tính" };
    public static readonly string[] Actions = ["View","Create","Edit","Delete","Approve","Post","Unpost","Export","Lock"];
}
