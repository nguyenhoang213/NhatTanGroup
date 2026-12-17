using System.ComponentModel.DataAnnotations;
using NhatTanCard.Models;

namespace NhatTanCard.ViewModels;

public class ElectronicTradeInput
{
    public int Company { get; set; }
    public Guid RequestKey { get; set; }
    public DateOnly Date { get; set; }
    public bool Outgoing { get; set; }
    public int PartnerId { get; set; }
    public int ProductId { get; set; }
    public long Quantity { get; set; }
    public decimal Nominal { get; set; }
    public decimal? Rate { get; set; }
    [StringLength(100)] public string? Reference { get; set; }
    [StringLength(500)] public string? Note { get; set; }
}

public class ElectronicFundInput
{
    public int Company { get; set; }
    public Guid RequestKey { get; set; }
    public int PartnerId { get; set; }
    public bool Outgoing { get; set; }
    public ElectronicFundKind Kind { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    [StringLength(100)] public string? Reference { get; set; }
    [StringLength(500)] public string? Note { get; set; }
}

public class ElectronicPage
{
    public int Company { get; set; }
    public string Month { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public bool Edit { get; set; }
    public bool Export { get; set; }
    public List<Company> Companies { get; set; } = [];
    public List<ElectronicPartner> Partners { get; set; } = [];
    public List<ElectronicProduct> Products { get; set; } = [];
    public List<ElectronicRate> Rates { get; set; } = [];
    public List<ElectronicTrade> Trades { get; set; } = [];
    public List<ElectronicFund> Funds { get; set; } = [];
    public List<ElectronicBalanceEvent> BalanceEvents { get; set; } = [];
    public int Page { get; set; }
    public bool More { get; set; }
    public bool Outgoing { get; set; }
    public ElectronicReport Report { get; set; } = new();
    public List<Partner> SharedPartners { get; set; } = [];
    public List<Carrier> Carriers { get; set; } = [];
    public bool Adjust { get; set; }
    public int? SelectedPartner { get; set; }
    public List<ElectronicBalance> CurrentBalances { get; set; } = [];
}

public record ElectronicBalanceEvent(DateOnly Date, int CompanyId, int PartnerId, string Partner, string Number,
    string Kind, decimal Amount, string Reference, string Note, bool Voided, int? DocumentId, ElectronicFund? Fund = null)
{
    public decimal BalanceBefore { get; init; }
    public decimal BalanceAfter { get; init; }
    public decimal EffectiveAmount => Voided ? 0 : Amount;
}

public record ElectronicBalance(int PartnerId, string Partner, bool Outgoing, decimal Opening, decimal Deposits, decimal Usage, decimal Adjustments = 0, int CompanyId = 0, string Company = "")
{
    public decimal Closing => Opening + Deposits + Adjustments - Usage;
}
public record ElectronicSummary(DateOnly Date, int ProductId, string Product, ElectronicProductKind Kind,
    long InQuantity, long OutQuantity, decimal InNominal, decimal OutNominal, decimal Purchases, decimal Cost, decimal Revenue)
{
    public decimal Margin => Revenue - Cost;
}
public class ElectronicReport
{
    public List<ElectronicBalance> Balances { get; set; } = [];
    public List<ElectronicSummary> Rows { get; set; } = [];
    public decimal Nominal => Rows.Sum(x => x.OutNominal);
    public decimal Purchases => Rows.Sum(x => x.Purchases);
    public decimal Cost => Rows.Sum(x => x.Cost);
    public decimal Revenue => Rows.Sum(x => x.Revenue);
    public decimal Margin => Revenue - Cost;
    public List<ElectronicStock> Stock { get; set; } = [];
}
public record ElectronicStock(int ProductId, string Product, ElectronicProductKind Kind, long Quantity, decimal Nominal, decimal Cost);
