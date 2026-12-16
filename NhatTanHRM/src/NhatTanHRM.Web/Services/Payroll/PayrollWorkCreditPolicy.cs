namespace NhatTanHRM.Services.Payroll;

public enum PayrollShortfallPolicy { Proportional, SubtractMissingDays, FixedMonthly, Custom }
public enum PayrollExcessPolicy { AllPaidDays, CapBaseSalary, SeparateExcess, Custom }
public sealed record PayrollWorkCreditPolicy(PayrollShortfallPolicy Shortfall, PayrollExcessPolicy Excess,
    decimal? ExcessFactor = null, string? FixedSalaryCondition = null,
    string? CustomBaseFormula = null, string? CustomExcessFormula = null, bool CustomOverlapReviewed = false);

/// <summary>Builds one base-salary expression so shortfall/excess rules cannot compete for the same output.</summary>
public static class PayrollWorkCreditPolicyCompiler
{
    public static IReadOnlyList<PayrollCalculationComponent> Compile(PayrollWorkCreditPolicy policy, PayrollFormulaEngine engine)
    {
        if (!Enum.IsDefined(policy.Shortfall) || !Enum.IsDefined(policy.Excess)) throw new PayrollFormulaException("Chính sách công không hợp lệ.");
        string missing = policy.Shortfall switch
        {
            PayrollShortfallPolicy.Proportional => "DON_GIA_CONG*CONG_HUONG_LUONG",
            PayrollShortfallPolicy.SubtractMissingDays => "LUONG_THANG-CONG_THIEU*DON_GIA_CONG",
            PayrollShortfallPolicy.FixedMonthly when !string.IsNullOrWhiteSpace(policy.FixedSalaryCondition) =>
                $"IF({policy.FixedSalaryCondition},LUONG_THANG,DON_GIA_CONG*CONG_HUONG_LUONG)",
            PayrollShortfallPolicy.Custom when !string.IsNullOrWhiteSpace(policy.CustomBaseFormula) => policy.CustomBaseFormula,
            _ => throw new PayrollFormulaException("Thiếu điều kiện lương cố định hoặc công thức công thiếu.")
        };
        var excess = policy.Excess switch
        {
            PayrollExcessPolicy.AllPaidDays => "DON_GIA_CONG*CONG_HUONG_LUONG",
            PayrollExcessPolicy.CapBaseSalary or PayrollExcessPolicy.SeparateExcess => "DON_GIA_CONG*MIN(CONG_HUONG_LUONG,CONG_YEU_CAU)",
            PayrollExcessPolicy.Custom when !string.IsNullOrWhiteSpace(policy.CustomBaseFormula) => policy.CustomBaseFormula,
            _ => throw new PayrollFormulaException("Thiếu công thức công vượt.")
        };
        var separate = "0";
        if (policy.Excess == PayrollExcessPolicy.SeparateExcess)
        {
            if (policy.ExcessFactor is null or < 0) throw new PayrollFormulaException("Phải thiết lập hệ số công vượt không âm.");
            PayrollFormulaEngine.Checked(policy.ExcessFactor.Value);
            separate = "CONG_VUOT*DON_GIA_CONG*HE_SO_CONG_VUOT";
        }
        else if (policy.Excess == PayrollExcessPolicy.Custom)
        {
            if (!policy.CustomOverlapReviewed) throw new PayrollFormulaException("Công thức tùy chỉnh cần HCNS xác nhận không tính trùng công vượt trước khi sử dụng.");
            separate = policy.CustomExcessFormula ?? "0";
        }
        var baseFormula = $"IF(CONG_HUONG_LUONG<CONG_YEU_CAU,{missing},{excess})";
        _ = engine.Compile(baseFormula); _ = engine.Compile(separate);
        List<PayrollCalculationComponent> result = [
            new("LUONG_THEO_CONG", PayrollValueGroup.Income, PayrollValueSource.Formula, baseFormula, RoundingDigits: 0),
            new("TIEN_CONG_VUOT", PayrollValueGroup.Income, PayrollValueSource.Formula, separate, RoundingDigits: 0)
        ];
        if (policy.Excess == PayrollExcessPolicy.SeparateExcess)
            result.Add(new("HE_SO_CONG_VUOT", PayrollValueGroup.Intermediate, PayrollValueSource.Fixed, DefaultValue: policy.ExcessFactor));
        return result;
    }
}
