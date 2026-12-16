using System.Diagnostics;
using NhatTanHRM.Services.Payroll;
using NhatTanHRM.Services;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Tests.Payroll;

internal static class Suite
{
    public static async Task RunAsync(string[] args)
    {


var engine = new PayrollFormulaEngine();
var calculator = new PayrollCalculationService(engine);
var checks = 0;
void Equal(decimal expected, decimal actual, string name)
{
    if (actual != expected) throw new Exception($"{name}: expected {expected}, actual {actual}");
    checks++;
}
void Reject(Action action, string name)
{
    try { action(); } catch (PayrollFormulaException) { checks++; return; }
    throw new Exception("Expected rejection: " + name);
}
decimal Evaluate(string formula) => engine.Compile(formula).Evaluate(new Dictionary<string, decimal>());
Equal(14, Evaluate("2+3*4"), "precedence");
Equal(20, Evaluate("(2+3)*4"), "parentheses");
Equal(1, Evaluate("IF(AND(2>1,NOT(0)),1,1/0)"), "lazy IF");
Equal(1, Evaluate("OR(1,1/0)"), "lazy OR");
Equal(0, Evaluate("AND(0,1/0)"), "lazy AND");
Equal(3, Evaluate("SUM(MIN(2,3),MAX(-1,1))"), "aggregates");
Equal(-2, Evaluate("ROUND(-1.5)"), "round midpoint");
Equal(-2, Evaluate("ROUNDUP(-1.1)"), "round up negative");
Equal(-1, Evaluate("ROUNDDOWN(-1.9)"), "round down negative");
Equal(1.24m, Evaluate("ROUND(1.235,2)"), "decimal rounding");
Equal(7, Evaluate("ABS(-7)"), "abs");
Equal(20, Evaluate("LOOKUP(15,0,10,10,20,99)"), "lookup tier");
Equal(99, Evaluate("LOOKUP(-1,0,10,10,20,99)"), "lookup default");
foreach (var formula in new[] { "1/0", "1+", "File.ReadAllText(1)", "System(1)", "1;2", "IF(1,2)", "ROUND(1,1.5)", "LOOKUP(1,2,1,1,2,0)", "999999999999999999*999999999999999999", "MISSING+1", new string('(', 40) + "1" + new string(')', 40), string.Join("+", Enumerable.Repeat("1", 140)), new string('1', 2049) })
    Reject(() => Evaluate(formula), formula[..Math.Min(formula.Length, 40)]);

PayrollCalculationComponent[] Template(bool split) => [
    new("THUONG", PayrollValueGroup.Income, PayrollValueSource.Manual),
    new("PHU_CAP", PayrollValueGroup.Income, PayrollValueSource.Personal),
    new("KHAU_TRU", PayrollValueGroup.Deduction, PayrollValueSource.Manual),
    new("TIEN_CONG_VUOT", PayrollValueGroup.Income, PayrollValueSource.Formula, split ? "CONG_VUOT*DON_GIA_CONG*HE_SO" : "0", RoundingDigits: 0),
    new("LUONG_THEO_CONG", PayrollValueGroup.Income, PayrollValueSource.Formula,
        split ? "DON_GIA_CONG*MIN(CONG_HUONG_LUONG,CONG_YEU_CAU)" : "DON_GIA_CONG*CONG_HUONG_LUONG", RoundingDigits: 0),
    new("HE_SO", PayrollValueGroup.Intermediate, PayrollValueSource.Fixed, DefaultValue: 1)
];
PayrollCalculationResult Calculate(decimal salary, decimal required, decimal paid, decimal allowance, decimal bonus, decimal deduction, bool split = false) =>
    calculator.Calculate(salary, required, Template(split), new Dictionary<string, decimal> { ["CONG_HUONG_LUONG"] = paid },
        new Dictionary<string, decimal> { ["PHU_CAP"] = allowance }, new Dictionary<string, decimal> { ["THUONG"] = bonus, ["KHAU_TRU"] = deduction });
var a = Calculate(10_000_000, 26, 25, 500_000, 1_000_000, 630_000);
Equal(9_615_385, a.Values["LUONG_THEO_CONG"], "A salary");
Equal(11_115_385, a.Income, "A income"); Equal(630_000, a.Deductions, "A deductions"); Equal(10_485_385, a.Net, "A net");
var b = Calculate(10_000_000, 26, 28, 500_000, 1_000_000, 630_000, true);
Equal(10_000_000, b.Values["LUONG_THEO_CONG"], "B salary"); Equal(769_231, b.Values["TIEN_CONG_VUOT"], "B excess");
Equal(12_269_231, b.Income, "B income"); Equal(11_639_231, b.Net, "B net");
var c = Calculate(12_000_000, 24, 24, 0, 0, 1_000_000);
Equal(500_000, c.Values["DON_GIA_CONG"], "C rate"); Equal(11_000_000, c.Net, "C net");
Equal(a.Net, Calculate(10_000_000, 26, 25, 500_000, 1_000_000, 630_000).Net, "repeat calculation");
Equal(25, Calculate(10_000_000, 26, 25, 500_000, 2_000_000, 630_000).Values["CONG_HUONG_LUONG"], "bonus preserves attendance");
Equal(1_000_000, Calculate(10_000_000, 26, 24.5m, 500_000, 1_000_000, 630_000).Values["THUONG"], "attendance preserves bonus");
Reject(() => Calculate(1, 0, 0, 0, 0, 0), "zero days");
Reject(() => Calculate(1, -1, 0, 0, 0, 0), "negative days");
Reject(() => Calculate(1, 1, 1, 0, 0, -1), "negative deduction");
Reject(() => Calculate(1, 1, 1, 0, 0, 2), "negative net");
Reject(() => calculator.Calculate(1, 1, Template(false), new Dictionary<string, decimal>(), new Dictionary<string, decimal>(), new Dictionary<string, decimal>()), "missing attendance");
Reject(() => calculator.Calculate(1, 1, Template(false), new Dictionary<string, decimal> { ["CONG_HUONG_LUONG"] = 1 }, new Dictionary<string, decimal>(), new Dictionary<string, decimal>()), "missing manual");
Reject(() => calculator.ValidateTemplate([..Template(false), new("LOOP", PayrollValueGroup.Intermediate, PayrollValueSource.Formula, "LOOP+1")]), "self reference");
Reject(() => calculator.ValidateTemplate([..Template(false), new("X", PayrollValueGroup.Intermediate, PayrollValueSource.Formula, "Y"), new("Y", PayrollValueGroup.Intermediate, PayrollValueSource.Formula, "X")]), "cycle");
Reject(() => calculator.ValidateTemplate([..Template(false), new("X", PayrollValueGroup.Income, PayrollValueSource.Formula, "TONG_THU_NHAP")]), "aggregate recursion");
Reject(() => calculator.ValidateTemplate([..Template(false), new("X", PayrollValueGroup.Intermediate, PayrollValueSource.Formula, "UNKNOWN")]), "unknown variable");
Reject(() => calculator.ValidateTemplate([..Template(false), new("LUONG_THANG", PayrollValueGroup.Income, PayrollValueSource.Fixed, DefaultValue: 1)]), "protected salary");
Reject(() => calculator.ValidateTemplate([..Template(false), Template(false)[0]]), "duplicate variable");
var p = new AttendanceClosingPeriod { Id = 1, Month = new(2026, 11, 1), BranchId = 1, LatestVersion = 1, OfficialVersion = 1, Status = AttendanceClosingStatus.Closed };
var v = new AttendanceClosingVersion { Id = 2, PeriodId = 1, Number = 1, Status = AttendanceClosingStatus.Closed };
var summary = new AttendanceClosingSummary([new(new(2026, 11, 1), 1, 1, 0, 0, 0, 0, 1, 2, 0, 1, 0, 0, "")]);
var r = new AttendanceClosingResult { PeriodId = 1, VersionId = 2, EmployeeId = 3, SummaryJson = AttendanceClosingProjection.Write(summary) };
var approval = new ApprovalInstance { AttendanceClosingVersionId = 2, BranchId = 1, RequestTypeCode = ApprovalRequestTypes.AttendanceClosing, TotalSteps = 2, Status = ApprovalInstanceStatus.Approved,
    Steps = [new() { StepOrder = 1, Status = ApprovalStepStatus.Approved, ProcessedByUserId = "first" }, new() { StepOrder = 2, Status = ApprovalStepStatus.Approved, ProcessedByUserId = "second" }] };
Equal(1, PayrollAttendanceProjection.Official(p, v, r, approval, false).Values["CONG_HUONG_LUONG"], "official attendance");
Reject(() => PayrollAttendanceProjection.Official(p, v, r, approval, true), "pending refresh");
p.SourceChanged = true; Reject(() => PayrollAttendanceProjection.Official(p, v, r, approval, false), "source changed"); p.SourceChanged = false;
approval.Steps[0].Status = ApprovalStepStatus.Skipped;
Reject(() => PayrollAttendanceProjection.Official(p, v, r, approval, false), "skipped approval level"); approval.Steps[0].Status = ApprovalStepStatus.Approved;
r.SummaryJson = AttendanceClosingProjection.Write(new AttendanceClosingSummary([summary.Days[0] with { Total = null }]));
Reject(() => PayrollAttendanceProjection.Official(p, v, r, approval, false), "null credit");
var month = new DateOnly(2026, 11, 1);
PayrollEffectiveConfiguration config = new(1, 3, 1, month, null, 10_000_000, 26, new Dictionary<string, decimal>());
Equal(26, PayrollEffectiveConfigurationResolver.RequireFullMonth(3, month, [config]).RequiredDays, "effective full month");
Reject(() => PayrollEffectiveConfigurationResolver.RequireFullMonth(3, month, []), "missing configuration");
Reject(() => PayrollEffectiveConfigurationResolver.RequireFullMonth(3, month, [config with { From = month.AddDays(1) }]), "partial month");
Reject(() => PayrollEffectiveConfigurationResolver.Resolve(3, month, [config, config with { VersionId = 2, From = month.AddDays(15) }]), "overlap");
Reject(() => PayrollEffectiveConfigurationResolver.RequireFullMonth(3, month,
    [config with { Until = month.AddDays(14) }, config with { VersionId = 2, From = month.AddDays(15) }]), "midmonth policy missing");
foreach (var excess in new[] { PayrollExcessPolicy.AllPaidDays, PayrollExcessPolicy.CapBaseSalary, PayrollExcessPolicy.SeparateExcess })
{
    var policy = new PayrollWorkCreditPolicy(PayrollShortfallPolicy.Proportional, excess, ExcessFactor: 1);
    var policyComponents = PayrollWorkCreditPolicyCompiler.Compile(policy, engine);
    var output = calculator.Calculate(10_000_000, 26, policyComponents,
        new Dictionary<string, decimal> { ["CONG_HUONG_LUONG"] = 28 }, new Dictionary<string, decimal>(), new Dictionary<string, decimal>());
    Equal(excess == PayrollExcessPolicy.CapBaseSalary ? 10_000_000 : 10_769_231, output.Income, "excess policy " + excess);
}
Reject(() => PayrollWorkCreditPolicyCompiler.Compile(new(PayrollShortfallPolicy.FixedMonthly, PayrollExcessPolicy.CapBaseSalary), engine), "fixed salary without condition");
Reject(() => PayrollWorkCreditPolicyCompiler.Compile(new(PayrollShortfallPolicy.Proportional, PayrollExcessPolicy.SeparateExcess), engine), "missing excess factor");
Reject(() => PayrollWorkCreditPolicyCompiler.Compile(new(PayrollShortfallPolicy.Custom, PayrollExcessPolicy.Custom, CustomBaseFormula: "LUONG_THANG"), engine), "custom overlap unreviewed");
Reject(() => calculator.Calculate(1, 1,
    [..Template(false), new("GIO_LAM_VIEC", PayrollValueGroup.Input, PayrollValueSource.Attendance)],
    new Dictionary<string, decimal> { ["CONG_HUONG_LUONG"] = 1 },
    new Dictionary<string, decimal> { ["PHU_CAP"] = 0 }, new Dictionary<string, decimal> { ["THUONG"] = 0, ["KHAU_TRU"] = 0 }), "unsupported attendance variable");
var timer = Stopwatch.StartNew();
for (var i = 0; i < 1000; i++) Calculate(10_000_000, 26, 25, 500_000, 1_000_000, 630_000);
timer.Stop();
Console.WriteLine($"{checks} offline checks passed. 1000 pure calculations: {timer.Elapsed.TotalMilliseconds:F2} ms. No host or database accessed.");
await PayrollSetupChecks.Run();
PayrollPdfChecks.Run();

    }
}

