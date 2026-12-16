using System.Text.RegularExpressions;

namespace NhatTanHRM.Services.Payroll;

public enum PayrollValueGroup { Input, Income, Deduction, Intermediate }
public enum PayrollValueSource { Fixed, Personal, Manual, Attendance, System, Formula }
public sealed record PayrollCalculationComponent(string Code, PayrollValueGroup Group, PayrollValueSource Source,
    string? Formula = null, decimal? DefaultValue = null, bool Required = true, int? RoundingDigits = null);
public sealed record PayrollCalculationTrace(string Code, string Source, string? Formula,
    IReadOnlyDictionary<string, decimal> Inputs, decimal Unrounded, decimal Result);
public sealed record PayrollCalculationResult(IReadOnlyDictionary<string, decimal> Values,
    IReadOnlyList<PayrollCalculationTrace> Traces)
{
    public decimal Income => Values["TONG_THU_NHAP"];
    public decimal Deductions => Values["TONG_KHAU_TRU"];
    public decimal Net => Values["THUC_LINH"];
}

/// <summary>Pure backend calculation. Persistence, authorization and workflow belong to the application service.</summary>
public sealed partial class PayrollCalculationService(PayrollFormulaEngine formulas)
{
    public static readonly IReadOnlySet<string> SystemCodes = new HashSet<string>([
        "LUONG_THANG", "CONG_YEU_CAU", "DON_GIA_CONG", "CONG_KE_HOACH", "CONG_THUC_TE",
        "CONG_PHEP_HUONG_LUONG", "CONG_NGHI_KHONG_LUONG", "CONG_LE_HUONG_LUONG", "CONG_DIEU_CHINH",
        "CONG_HUONG_LUONG", "CONG_THIEU", "CONG_VUOT", "GIO_LAM_VIEC", "GIO_TANG_CA",
        "GIO_TANG_CA_NGAY_THUONG", "GIO_TANG_CA_NGAY_NGHI", "GIO_TANG_CA_NGAY_LE", "GIO_LAM_DEM",
        "GIO_TANG_CA_BAN_DEM", "LUONG_THEO_CONG", "TIEN_CONG_VUOT", "TONG_THU_NHAP", "TONG_KHAU_TRU", "THUC_LINH"
    ], StringComparer.Ordinal);
    private static readonly HashSet<string> Protected = new([
        "LUONG_THANG", "CONG_YEU_CAU", "DON_GIA_CONG", "CONG_THIEU", "CONG_VUOT", "TONG_THU_NHAP", "TONG_KHAU_TRU", "THUC_LINH"
    ], StringComparer.Ordinal);
    private static readonly HashSet<string> Totals = new(["TONG_THU_NHAP", "TONG_KHAU_TRU", "THUC_LINH"], StringComparer.Ordinal);

    [GeneratedRegex("^[A-Z][A-Z0-9_]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();

    public IReadOnlyList<string> ValidateTemplate(IReadOnlyList<PayrollCalculationComponent> components)
    {
        if (components.Count > 256) throw new PayrollFormulaException("Mẫu vượt quá 256 thành phần.");
        var codes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var component in components)
        {
            if (!CodePattern().IsMatch(component.Code) || !codes.Add(component.Code))
                throw new PayrollFormulaException($"Mã biến không hợp lệ hoặc trùng: {component.Code}.");
            if (!Enum.IsDefined(component.Group) || !Enum.IsDefined(component.Source))
                throw new PayrollFormulaException("Nhóm hoặc nguồn giá trị không hợp lệ.");
            if (Protected.Contains(component.Code)) throw new PayrollFormulaException($"Biến {component.Code} được hệ thống bảo vệ.");
            if (SystemCodes.Contains(component.Code) && component.Code is not ("LUONG_THEO_CONG" or "TIEN_CONG_VUOT") &&
                (component.Source != PayrollValueSource.Attendance || component.Group != PayrollValueGroup.Input))
                throw new PayrollFormulaException($"Biến nguồn {component.Code} chỉ được lấy từ Chốt công và thuộc nhóm đầu vào.");
            if (component.Code is "LUONG_THEO_CONG" or "TIEN_CONG_VUOT" &&
                (component.Source != PayrollValueSource.Formula || component.Group != PayrollValueGroup.Income))
                throw new PayrollFormulaException("Lương theo công và tiền công vượt phải là thu nhập tính theo công thức.");
            if (component.RoundingDigits is < 0 or > 12) throw new PayrollFormulaException("Số chữ số làm tròn không hợp lệ.");
            if (component.Source == PayrollValueSource.Formula && string.IsNullOrWhiteSpace(component.Formula))
                throw new PayrollFormulaException($"Thiếu công thức {component.Code}.");
            if (component.Source != PayrollValueSource.Formula && !string.IsNullOrWhiteSpace(component.Formula))
                throw new PayrollFormulaException($"Thành phần {component.Code} có công thức nhưng phương thức tính không phù hợp.");
            if (component.DefaultValue.HasValue) PayrollFormulaEngine.Checked(component.DefaultValue.Value);
            if (component.Source == PayrollValueSource.Fixed && component.Required && !component.DefaultValue.HasValue)
                throw new PayrollFormulaException($"Thiếu giá trị cố định {component.Code}.");
            if (component.Group == PayrollValueGroup.Deduction && component.DefaultValue < 0)
                throw new PayrollFormulaException($"Khấu trừ {component.Code} không được âm.");
        }
        if (!components.Any(c => c.Code == "LUONG_THEO_CONG")) throw new PayrollFormulaException("Mẫu phải có LUONG_THEO_CONG.");
        var known = codes.Union(SystemCodes).ToHashSet(StringComparer.Ordinal);
        var compiled = components.Where(c => c.Source == PayrollValueSource.Formula)
            .ToDictionary(c => c.Code, c => formulas.Compile(c.Formula!), StringComparer.Ordinal);
        foreach (var expression in compiled.Values.Where(e => e.Variables.Count == 0))
            _ = expression.Evaluate(new Dictionary<string, decimal>());
        foreach (var pair in compiled)
            foreach (var dependency in pair.Value.Variables)
            {
                if (!known.Contains(dependency)) throw new PayrollFormulaException($"Biến {dependency} trong {pair.Key} không tồn tại.");
                if (Totals.Contains(dependency)) throw new PayrollFormulaException($"{pair.Key} không được tham chiếu tổng hợp cuối kỳ {dependency}.");
            }
        var order = new List<string>(); var visiting = new HashSet<string>(); var done = new HashSet<string>();
        void Visit(string code)
        {
            if (done.Contains(code)) return;
            if (!visiting.Add(code)) throw new PayrollFormulaException($"Tham chiếu vòng tại {code}.");
            if (compiled.TryGetValue(code, out var expression))
                foreach (var dependency in expression.Variables.Where(codes.Contains)) Visit(dependency);
            visiting.Remove(code); done.Add(code); order.Add(code);
        }
        foreach (var component in components) Visit(component.Code);
        return order;
    }

    public PayrollCalculationResult Calculate(decimal monthlySalary, decimal requiredDays,
        IReadOnlyList<PayrollCalculationComponent> components,
        IReadOnlyDictionary<string, decimal> attendance,
        IReadOnlyDictionary<string, decimal> personal,
        IReadOnlyDictionary<string, decimal> manual, CancellationToken ct = default,int? totalRoundingDigits = null)
    {
        try { return CalculateCore(monthlySalary, requiredDays, components, attendance, personal, manual, ct,totalRoundingDigits); }
        catch (OverflowException) { throw new PayrollFormulaException("Giá trị tính toán vượt giới hạn decimal."); }
    }

    private PayrollCalculationResult CalculateCore(decimal monthlySalary, decimal requiredDays,
        IReadOnlyList<PayrollCalculationComponent> components, IReadOnlyDictionary<string, decimal> attendance,
        IReadOnlyDictionary<string, decimal> personal, IReadOnlyDictionary<string, decimal> manual, CancellationToken ct,int? totalRoundingDigits)
    {
        ct.ThrowIfCancellationRequested();
        if(totalRoundingDigits is <0 or >12)throw new PayrollFormulaException("Làm tròn tổng từ 0 đến 12 chữ số.");
        if (monthlySalary < 0 || requiredDays <= 0) throw new PayrollFormulaException("Lương tháng phải không âm và công yêu cầu phải lớn hơn 0.");
        PayrollFormulaEngine.Checked(monthlySalary); PayrollFormulaEngine.Checked(requiredDays);
        var order = ValidateTemplate(components); var byCode = components.ToDictionary(c => c.Code);
        foreach (var input in manual.Keys)
            if (!byCode.TryGetValue(input, out var component) || component.Source != PayrollValueSource.Manual)
                throw new PayrollFormulaException($"Không được nhập thủ công {input}.");
        var values = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var pair in attendance)
        {
            if (!SystemCodes.Contains(pair.Key) || Protected.Contains(pair.Key) || pair.Key is "LUONG_THEO_CONG" or "TIEN_CONG_VUOT")
                throw new PayrollFormulaException($"Nguồn Chốt công không được ghi biến {pair.Key}.");
            values.Add(pair.Key, PayrollFormulaEngine.Checked(pair.Value));
        }
        if (!values.TryGetValue("CONG_HUONG_LUONG", out var paid) || paid < 0)
            throw new PayrollFormulaException("Thiếu hoặc sai công hưởng lương từ Chốt công.");
        values["LUONG_THANG"] = monthlySalary; values["CONG_YEU_CAU"] = requiredDays;
        values["DON_GIA_CONG"] = PayrollFormulaEngine.Checked(monthlySalary / requiredDays);
        values["CONG_THIEU"] = Math.Max(0m, requiredDays - paid);
        values["CONG_VUOT"] = Math.Max(0m, paid - requiredDays);
        var traces = new List<PayrollCalculationTrace>();
        foreach (var code in order)
        {
            ct.ThrowIfCancellationRequested();
            var c = byCode[code]; decimal? raw = null;
            var inputs = new Dictionary<string, decimal>();
            if (c.Source == PayrollValueSource.Formula)
            {
                var compiled = formulas.Compile(c.Formula!);
                raw = compiled.Evaluate(values, ct);
                foreach (var variable in compiled.Variables)
                    if (values.TryGetValue(variable, out var input)) inputs.Add(variable, input);
            }
            else if (c.Source == PayrollValueSource.Fixed) raw = c.DefaultValue;
            else
            {
                var source = c.Source switch { PayrollValueSource.Personal => personal, PayrollValueSource.Manual => manual, _ => values };
                if (source.TryGetValue(code, out var input)) raw = input;
                // A missing manual entry is distinct from an explicit zero; no fallback for manual/attendance.
                else if (c.Source == PayrollValueSource.Personal) raw = c.DefaultValue;
            }
            if (!raw.HasValue)
            {
                if (c.Required) throw new PayrollFormulaException($"Chưa nhập hoặc chưa hỗ trợ dữ liệu {code}.");
                continue;
            }
            PayrollFormulaEngine.Checked(raw.Value);
            if (c.Group == PayrollValueGroup.Deduction && raw < 0) throw new PayrollFormulaException($"Khấu trừ {code} không được âm.");
            var result = c.RoundingDigits.HasValue ? decimal.Round(raw.Value, c.RoundingDigits.Value, MidpointRounding.AwayFromZero) : raw.Value;
            values[code] = result; traces.Add(new(code, c.Source.ToString(), c.Formula, inputs, raw.Value, result));
        }
        values["TONG_THU_NHAP"] = PayrollFormulaEngine.Checked(components.Where(c => c.Group == PayrollValueGroup.Income && values.ContainsKey(c.Code)).Sum(c => values[c.Code]));
        values["TONG_KHAU_TRU"] = PayrollFormulaEngine.Checked(components.Where(c => c.Group == PayrollValueGroup.Deduction && values.ContainsKey(c.Code)).Sum(c => values[c.Code]));
        if(totalRoundingDigits.HasValue)
        {
            values["TONG_THU_NHAP"]=decimal.Round(values["TONG_THU_NHAP"],totalRoundingDigits.Value,MidpointRounding.AwayFromZero);
            values["TONG_KHAU_TRU"]=decimal.Round(values["TONG_KHAU_TRU"],totalRoundingDigits.Value,MidpointRounding.AwayFromZero);
        }
        values["THUC_LINH"] = PayrollFormulaEngine.Checked(values["TONG_THU_NHAP"] - values["TONG_KHAU_TRU"]);
        if (values["THUC_LINH"] < 0) throw new PayrollFormulaException("Thực lĩnh âm, cần xử lý trước khi tiếp tục.");
        return new(values, traces);
    }
}
