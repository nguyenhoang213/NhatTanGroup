namespace NhatTanHRM.Services.Payroll;

public static class PayrollDisplay
{
    public static string Group(PayrollValueGroup value) => value switch
    { PayrollValueGroup.Input => "Dữ liệu đầu vào", PayrollValueGroup.Income => "Thu nhập", PayrollValueGroup.Deduction => "Khấu trừ", _ => "Biến trung gian" };
    public static string Source(PayrollValueSource value) => value switch
    { PayrollValueSource.Fixed => "Cố định trong mẫu", PayrollValueSource.Personal => "Thiết lập theo nhân viên", PayrollValueSource.Manual => "Nhập thủ công theo kỳ", PayrollValueSource.Attendance => "Chốt công", PayrollValueSource.System => "Hệ thống", _ => "Công thức" };
    public static string Shortfall(PayrollShortfallPolicy value) => value switch
    { PayrollShortfallPolicy.Proportional => "Tỷ lệ công", PayrollShortfallPolicy.SubtractMissingDays => "Lương tháng trừ công thiếu", PayrollShortfallPolicy.FixedMonthly => "Lương cố định có điều kiện", _ => "Công thức tùy chỉnh" };
    public static string Excess(PayrollExcessPolicy value) => value switch
    { PayrollExcessPolicy.AllPaidDays => "Tính toàn bộ công", PayrollExcessPolicy.CapBaseSalary => "Giới hạn lương theo công", PayrollExcessPolicy.SeparateExcess => "Tách tiền công vượt", _ => "Công thức tùy chỉnh" };
}
