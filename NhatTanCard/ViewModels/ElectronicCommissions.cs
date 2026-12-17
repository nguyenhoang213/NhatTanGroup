using System.ComponentModel.DataAnnotations;
using NhatTanCard.Models;

namespace NhatTanCard.ViewModels;

public record CommissionTier(decimal Threshold, decimal Rate);
public record CommissionSource(int Id, int CompanyId, int CustomerId, int ProductId, int? CarrierId, DateOnly Date,
    decimal Nominal, decimal Revenue, string Number, string Product);
public record CommissionContribution(int TradeId, int PolicyId, DateOnly Date, string Number, string Product,
    decimal Nominal, decimal Revenue, decimal Commission, decimal Adjustment = 0);
public record CommissionCalculation(decimal Nominal, decimal Revenue, decimal Automatic, List<CommissionContribution> Lines);
public class CommissionPolicyInput
{
    public int Id { get; set; }
    public string Version { get; set; } = "";
    public int[] ProductIds { get; set; } = [];
    public int CompanyId { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    public int? CustomerId { get; set; }
    public int? ProductId { get; set; }
    public int? CarrierId { get; set; }
    public DateOnly From { get; set; }
    public DateOnly? To { get; set; }
    public CommissionBasis Basis { get; set; } = CommissionBasis.Revenue;
    public CommissionMode Mode { get; set; } = CommissionMode.Fixed;
    public CommissionPeriod Period { get; set; } = CommissionPeriod.Monthly;
    public decimal Rate { get; set; }
    public bool Progressive { get; set; }
    public string Tiers { get; set; } = "[]";
}
public record CommissionFinanceFact(int CompanyId, int CustomerId, int? TradeId, DateOnly Date, decimal Projected, decimal Closed);
public record CommissionFinance(List<CommissionFinanceFact> Rows, decimal Paid, decimal Remaining);
public record CommissionSummary(int CompanyId, string Company, int CustomerId, string Customer,
    decimal Nominal, decimal Revenue, decimal Automatic, decimal Adjustment, decimal Paid, int? SettlementId,
    bool Overlap, List<CommissionContribution> Lines, bool Partial = false, int[]? PeriodIds = null)
{
    public decimal Total => Automatic + Adjustment;
    public decimal Remaining => Math.Max(Total - Paid, 0);
    public string Status => !SettlementId.HasValue ? Overlap ? "Có kỳ đã chốt" : "Chưa chốt" : Paid == 0 ? "Đã chốt" : Paid < Total ? "Chi trả một phần" : "Đã chi trả";
}
public class CommissionPage
{
    public int? Company { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public string Tab { get; set; } = "summary";
    public List<Company> Companies { get; set; } = [];
    public List<ElectronicPartner> Customers { get; set; } = [];
    public List<ElectronicProduct> Products { get; set; } = [];
    public List<Carrier> Carriers { get; set; } = [];
    public List<CommissionPolicy> Policies { get; set; } = [];
    public List<CommissionSummary> Rows { get; set; } = [];
    public List<CommissionPayment> Payments { get; set; } = [];
    public List<CommissionAdjustment> PendingAdjustments { get; set; } = [];
    public int[] PolicyCompanies { get; set; } = [];
    public int[] AdjustCompanies { get; set; } = [];
    public int[] CloseCompanies { get; set; } = [];
    public int[] PayCompanies { get; set; } = [];
}
