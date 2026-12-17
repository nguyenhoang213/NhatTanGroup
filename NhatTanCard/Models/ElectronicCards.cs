using System.ComponentModel.DataAnnotations;

namespace NhatTanCard.Models;

public enum ElectronicProductKind { TopupPrepaid = 1, TopupPostpaid = 2, Pincode = 3 }
public enum ElectronicFundKind { Opening = 1, Deposit = 2, Refund = 3, Adjustment = 4, Commission = 5 }
public enum ElectronicDocumentStatus { Draft = 0, Posted = 1, Voided = 2 }

public class ElectronicPartner
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    [Required, StringLength(30)] public string Code { get; set; } = "";
    [Required, StringLength(150)] public string Name { get; set; } = "";
    public PartnerKind Kind { get; set; }
    public bool Active { get; set; } = true;
    public int? SharedPartnerId { get; set; }
    public Partner? SharedPartner { get; set; }
    public bool AllowDebt { get; set; }
}

public class ElectronicProduct
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    [Required, StringLength(80)] public string Carrier { get; set; } = "";
    public ElectronicProductKind Kind { get; set; }
    public int Face { get; set; }
    public bool Active { get; set; } = true;
    public int? CarrierId { get; set; }
    public Carrier? Network { get; set; }
    [MaxLength(30)] public string? Code { get; set; }
    [MaxLength(150)] public string? Name { get; set; }
    public Guid CatalogKey { get; set; } = Guid.NewGuid();
    public int? ScopeCompanyId { get; set; }
    public bool TrackStock { get; set; } = true;
    public string Label
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Name)) return $"{Carrier} · {Kind switch { ElectronicProductKind.TopupPrepaid => "Topup - Trả trước", ElectronicProductKind.TopupPostpaid => "Topup - Trả sau", _ => "Pincode" }}{(Face > 0 ? " · " + Face.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " đ" : "")}";
            var label = string.IsNullOrWhiteSpace(Code) ? Name : Code + " · " + Name;
            var suffix = Kind == ElectronicProductKind.TopupPrepaid ? "Trả trước" : Kind == ElectronicProductKind.TopupPostpaid ? "Trả sau" : null;
            return suffix != null && !label.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? label + " - " + suffix : label;
        }
    }
}

public class ElectronicRate
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int PartnerId { get; set; }
    public ElectronicPartner Partner { get; set; } = null!;
    public int ProductId { get; set; }
    public ElectronicProduct Product { get; set; } = null!;
    public bool Outgoing { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool Active { get; set; } = true;
    public decimal Rate { get; set; }
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class ElectronicTrade
{
    public bool Superseded { get; set; }
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public Guid RequestKey { get; set; }
    public int DocumentId { get; set; }
    public ElectronicDocument Document { get; set; } = null!;
    public bool Posted { get; set; } = true;
    public bool RateOverride { get; set; }
    public bool CostKnown { get; set; } = true;
    public DateOnly Date { get; set; }
    public bool Outgoing { get; set; }
    public int PartnerId { get; set; }
    public ElectronicPartner Partner { get; set; } = null!;
    public int ProductId { get; set; }
    public ElectronicProduct Product { get; set; } = null!;
    public long Quantity { get; set; }
    public decimal Nominal { get; set; }
    public decimal BuyRate { get; set; }
    public decimal SellRate { get; set; }
    public decimal Cost { get; set; }
    public decimal Revenue { get; set; }
    [MaxLength(100)] public string Reference { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    public bool Voided { get; set; }
    [MaxLength(500)] public string? VoidReason { get; set; }
    [MaxLength(100)] public string? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
}

public class ElectronicDocument
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public int? PartnerId { get; set; }
    public ElectronicPartner? Partner { get; set; }
    [MaxLength(150000)] public string? DraftRows { get; set; }
    public Guid? DirectGroupKey { get; set; }
    public bool Outgoing { get; set; }
    public Guid RequestKey { get; set; }
    [MaxLength(50)] public string Number { get; set; } = "";
    public DateOnly Date { get; set; }
    [MaxLength(100)] public string Reference { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    public ElectronicDocumentStatus Status { get; set; }
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    [MaxLength(100)] public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
    public DateTime? PostedAt { get; set; }
    [MaxLength(500)] public string? VoidReason { get; set; }
    [MaxLength(100)] public string? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
    public List<ElectronicTrade> Lines { get; set; } = [];
}

public class ElectronicDocumentChange
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public ElectronicDocument Document { get; set; } = null!;
    public int CompanyId { get; set; }
    [MaxLength(100)] public string Actor { get; set; } = "";
    public DateTime At { get; set; }
    [MaxLength(30)] public string Action { get; set; } = "";
    public string? Before { get; set; }
    public string After { get; set; } = "";
}

public class ElectronicAllocation
{
    public int Id { get; set; }
    public int PurchaseId { get; set; }
    public ElectronicTrade Purchase { get; set; } = null!;
    public int SaleId { get; set; }
    public ElectronicTrade Sale { get; set; } = null!;
    public long Quantity { get; set; }
    public decimal Cost { get; set; }
}

public class ElectronicReturn
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public Guid RequestKey { get; set; }
    public int OriginalId { get; set; }
    public ElectronicTrade Original { get; set; } = null!;
    public DateOnly Date { get; set; }
    public long Quantity { get; set; }
    public decimal Nominal { get; set; }
    public decimal Amount { get; set; }
    public decimal Cost { get; set; }
    [MaxLength(500)] public string Reason { get; set; } = "";
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool Voided { get; set; }
    [MaxLength(100)] public string? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    [MaxLength(500)] public string? VoidReason { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
}

public class ElectronicAllocationReturn
{
    public int Id { get; set; }
    public int AllocationId { get; set; }
    public ElectronicAllocation Allocation { get; set; } = null!;
    public int ReturnId { get; set; }
    public ElectronicReturn Return { get; set; } = null!;
    public long Quantity { get; set; }
    public decimal Cost { get; set; }
}

public class ElectronicFund
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public Guid RequestKey { get; set; }
    public int PartnerId { get; set; }
    public ElectronicPartner Partner { get; set; } = null!;
    public bool Outgoing { get; set; }
    public ElectronicFundKind Kind { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    [MaxLength(100)] public string Reference { get; set; } = "";
    [MaxLength(500)] public string Note { get; set; } = "";
    public bool Voided { get; set; }
    [MaxLength(500)] public string? VoidReason { get; set; }
    [MaxLength(100)] public string? VoidedBy { get; set; }
    public DateTime? VoidedAt { get; set; }
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
}
