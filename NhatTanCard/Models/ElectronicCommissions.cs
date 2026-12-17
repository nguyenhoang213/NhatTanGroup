using System.ComponentModel.DataAnnotations;

namespace NhatTanCard.Models;

public enum CommissionBasis { Nominal = 1, Revenue = 2 }
public enum CommissionMode { Fixed = 1, Tiered = 2, Manual = 3 }
public enum CommissionPeriod { Monthly = 1, SelectedPeriod = 2 }
public enum CommissionPaymentMode { CustomerBalance = 1, Cash = 2, Bank = 3 }

public class CommissionPolicy
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    public int? CustomerId { get; set; }
    public ElectronicPartner? Customer { get; set; }
    public int? ProductId { get; set; }
    public ElectronicProduct? Product { get; set; }
    [MaxLength(4000)] public string ProductIdsJson { get; set; } = "[]";
    public int? CarrierId { get; set; }
    public Carrier? Carrier { get; set; }
    public DateOnly From { get; set; }
    public DateOnly? To { get; set; }
    public CommissionBasis Basis { get; set; }
    public CommissionMode Mode { get; set; }
    public CommissionPeriod Period { get; set; }
    public decimal Rate { get; set; }
    public bool Progressive { get; set; }
    public string Tiers { get; set; } = "[]";
    public bool Active { get; set; } = true;
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
}

public class CommissionSettlement
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int CustomerId { get; set; }
    public ElectronicPartner Customer { get; set; } = null!;
    public Guid RequestKey { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public decimal Nominal { get; set; }
    public decimal Revenue { get; set; }
    public decimal Automatic { get; set; }
    public decimal Adjustment { get; set; }
    public string PolicySnapshot { get; set; } = "[]";
    public string TransactionSnapshot { get; set; } = "[]";
    [MaxLength(100)] public string ClosedBy { get; set; } = "";
    public DateTime ClosedAt { get; set; }
    public int PaymentCount { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
}

public class CommissionAdjustment
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int CustomerId { get; set; }
    public ElectronicPartner Customer { get; set; } = null!;
    public Guid RequestKey { get; set; }
    public DateOnly Date { get; set; }
    public DateOnly? PeriodFrom { get; set; }
    public DateOnly? PeriodTo { get; set; }
    public decimal Amount { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    public int? SourceSettlementId { get; set; }
    public CommissionSettlement? SourceSettlement { get; set; }
    public int? AppliedSettlementId { get; set; }
    public CommissionSettlement? AppliedSettlement { get; set; }
    public string TransactionSnapshot { get; set; } = "[]";
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class CommissionPayment
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int SettlementId { get; set; }
    public CommissionSettlement Settlement { get; set; } = null!;
    public Guid RequestKey { get; set; }
    public DateOnly Date { get; set; }
    public CommissionPaymentMode Mode { get; set; }
    public decimal Amount { get; set; }
    public int? FundId { get; set; }
    public ElectronicFund? Fund { get; set; }
    [MaxLength(100)] public string Reference { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
