namespace NhatTanHRM.Services.Payroll;

public sealed record PayrollEffectiveConfiguration(long VersionId, int EmployeeId, long TemplateVersionId,
    DateOnly From, DateOnly? Until, decimal MonthlySalary, decimal RequiredDays,
    IReadOnlyDictionary<string, decimal> Parameters);
public sealed record PayrollEffectiveSegment(PayrollEffectiveConfiguration Configuration, DateOnly From, DateOnly Until);

/// <summary>Inclusive effective dates. Never infers a mid-month allocation policy.</summary>
public static class PayrollEffectiveConfigurationResolver
{
    public static IReadOnlyList<PayrollEffectiveSegment> Resolve(int employeeId, DateOnly month,
        IReadOnlyList<PayrollEffectiveConfiguration> configurations)
    {
        if (month.Day != 1 || month.Year > 9998) throw new PayrollFormulaException("Kỳ lương phải bắt đầu ngày 1 của tháng dương lịch.");
        var end = month.AddMonths(1).AddDays(-1);
        var versions = configurations.Where(c => c.EmployeeId == employeeId).OrderBy(c => c.From).ToArray();
        PayrollEffectiveConfiguration? previous = null;
        var ids = new HashSet<long>();
        foreach (var current in versions)
        {
            if (current.VersionId <= 0 || !ids.Add(current.VersionId) || current.TemplateVersionId <= 0 ||
                current.MonthlySalary < 0 || current.RequiredDays <= 0 || current.Until < current.From)
                throw new PayrollFormulaException("Phiên bản cấu hình lương không hợp lệ.");
            PayrollFormulaEngine.Checked(current.MonthlySalary); PayrollFormulaEngine.Checked(current.RequiredDays);
            if (previous is not null && (previous.Until is null || previous.Until >= current.From))
                throw new PayrollFormulaException("Các phiên bản cấu hình lương có hiệu lực chồng lấn.");
            previous = current;
        }
        var segments = versions.Where(c => c.From <= end && (c.Until is null || c.Until >= month))
            .Select(c => new PayrollEffectiveSegment(c, c.From < month ? month : c.From,
                c.Until is { } until && until < end ? until : end)).ToArray();
        return segments;
    }

    public static PayrollEffectiveConfiguration RequireFullMonth(int employeeId, DateOnly month,
        IReadOnlyList<PayrollEffectiveConfiguration> configurations)
    {
        var segments = Resolve(employeeId, month, configurations);
        if (segments.Count != 1 || segments[0].From != month || segments[0].Until != month.AddMonths(1).AddDays(-1))
            throw new PayrollFormulaException("Thiếu cấu hình đủ tháng hoặc có thay đổi giữa tháng. HCNS cần xác nhận chính sách phân bổ trước khi tính/chốt lương.");
        return segments[0].Configuration;
    }
}
