using NhatTanCard.Models;
using NhatTanCard.Services;

namespace NhatTanCard.ViewModels;

public class BusinessFilter
{
    public int? Company { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string Type { get; set; } = "all";
    public string? Focus { get; set; }
    public int? Supplier { get; set; }
    public int? Customer { get; set; }
    public int? Carrier { get; set; }
    public string? Product { get; set; }
}
public record BusinessFact(DateOnly Date, int CompanyId, string Company, string Type, string ProductKey, string Product,
    int? CarrierId, string Carrier, decimal InNominal, decimal OutNominal, decimal Purchases, decimal Revenue, decimal Cost,
    decimal Projected = 0, decimal Closed = 0, bool CostKnown = true, decimal EarnedCommission = 0, decimal CustomerCommission = 0)
{
    public decimal Gross => Revenue - Cost;
    public decimal Commission => Projected + Closed;
    public decimal AfterCommission => Gross + EarnedCommission - CustomerCommission - Commission;
}
public record BusinessStock(int CompanyId, string Company, string Type, string ProductKey, string Product, long? Quantity, decimal Nominal, decimal Value);
public class BusinessReport
{
    public BusinessFilter Filter { get; set; } = new();
    public List<Company> Companies { get; set; } = [];
    public List<Partner> Partners { get; set; } = [];
    public List<Carrier> Carriers { get; set; } = [];
    public List<(string Key, string Name)> Products { get; set; } = [];
    public List<BusinessFact> Facts { get; set; } = [];
    public List<BusinessStock> Stock { get; set; } = [];
    public List<ElectronicBalance> Balances { get; set; } = [];
    public List<Chart> Charts { get; set; } = [];
    public bool Cost { get; set; }
    public bool Profit { get; set; }
    public bool Commissions { get; set; }
    public bool Export { get; set; }
    public bool CommissionAllocationIncomplete { get; set; }
    public bool PaymentStatistics { get; set; }
    public decimal Paid { get; set; }
    public decimal Remaining { get; set; }
    public bool CostIncomplete { get; set; }
}
