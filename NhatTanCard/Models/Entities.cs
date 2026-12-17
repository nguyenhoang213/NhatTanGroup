using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace NhatTanCard.Models;

public enum DocumentKind { Receipt = 1, Sale, TransferOut, TransferIn, CustomerReturn, SupplierReturn, Reversal }
[Flags] public enum PartnerKind { Supplier = 1, Customer = 2, Both = 3 }
[Flags] public enum PartnerCardScope { Paper = 1, Electronic = 2, Both = 3 }

public class Company
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [StringLength(30)] public string? TaxCode { get; set; }
    [StringLength(250)] public string? Address { get; set; }
    [StringLength(100)] public string? Representative { get; set; }
    [StringLength(100)] public string? Contact { get; set; }
}
public class Partner
{
    public int Id { get; set; }
    [Required, StringLength(150)] public string Name { get; set; } = "";
    [Required, StringLength(30)] public string Code { get; set; } = "";
    [StringLength(30)] public string? TaxCode { get; set; }
    [StringLength(250)] public string? Address { get; set; }
    [StringLength(100)] public string? Contact { get; set; }
    [StringLength(40)] public string? Phone { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    public PartnerKind Kind { get; set; }
    public PartnerCardScope CardScope { get; set; } = PartnerCardScope.Both;
}
public class Carrier
{
    public int Id { get; set; }
    [Required, StringLength(80)] public string Name { get; set; } = "";
    public bool Active { get; set; } = true;
    [Range(0, 9999)] public int SortOrder { get; set; } = 100;
}
public class Product
{
    public int Id { get; set; }
    public int CarrierId { get; set; }
    public Carrier Carrier { get; set; } = null!;
    public int Face { get; set; }
    [MaxLength(30)] public string? Code { get; set; }
    public long LowStock { get; set; }
    [MaxLength(150)] public string? Name { get; set; }
    public bool Active { get; set; } = true;
    public int? ScopeCompanyId { get; set; }
}
public class Discount
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int? PartnerId { get; set; }
    public int ProductId { get; set; }
    public bool Outgoing { get; set; }
    public decimal? BaseRate { get; set; }
    public decimal? Rate { get; set; }
}
public class CardUser : IdentityUser { }
public class Grant
{
    public string UserId { get; set; } = "";
    public int CompanyId { get; set; }
    public string Permission { get; set; } = "";
}
public class Document
{
    public int Id { get; set; }
    public DocumentKind Kind { get; set; }
    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public int? ToCompanyId { get; set; }
    public int? PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public DateOnly Date { get; set; }
    [MaxLength(50)] public string Number { get; set; } = "";
    [MaxLength(100)] public string? ExternalNumber { get; set; }
    [MaxLength(250)] public string? DeliveryAddress { get; set; }
    [MaxLength(250)] public string? Reason { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
    [MaxLength(150)] public string? AttachmentName { get; set; }
    public string? SaleDraft { get; set; }
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public int? OriginalId { get; set; }
    public Document? Original { get; set; }
    public int? LinkedId { get; set; }
    [MaxLength(150)] public string? Sender { get; set; }
    [MaxLength(250)] public string? SenderAddress { get; set; }
    [MaxLength(150)] public string? Receiver { get; set; }
    [MaxLength(250)] public string? ReceiverAddress { get; set; }
    [Timestamp] public byte[] Version { get; set; } = [];
    public List<DocumentLine> Lines { get; set; } = [];
    public DiscountReconciliation? DiscountReconciliation { get; set; }
}
public class DiscountReconciliation
{
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
}
public class Attachment
{
    public int DocumentId { get; set; }
    public byte[] Content { get; set; } = [];
}
public class DocumentLine
{
    public bool Superseded { get; set; }
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    [MaxLength(38)] public string Start { get; set; } = "";
    [MaxLength(38)] public string End { get; set; } = "";
    public decimal Rate { get; set; }
    public decimal? CompensationRate { get; set; }
    public decimal CommissionIncome { get; set; }
    public decimal CommissionExpense { get; set; }
    public long Quantity { get; set; }
    public int Face { get; set; }
    [MaxLength(80)] public string? CarrierName { get; set; }
    public bool RateOverride { get; set; }
    public decimal Amount { get; set; }
}
public class CardRange
{
    public int Id { get; set; }
    public int CarrierId { get; set; }
    public int ProductId { get; set; }
    public int Width { get; set; }
    [MaxLength(38)] public string Start { get; set; } = "";
    [MaxLength(38)] public string End { get; set; } = "";
    public long Quantity { get; set; }
    public int? OwnerId { get; set; }
    public int RootId { get; set; }
    public Document Root { get; set; } = null!;
    public int LastMovementId { get; set; }
    public int AcquisitionId { get; set; }
    public DateOnly Received { get; set; }
    public DateOnly AvailableFrom { get; set; }
    public decimal OriginalUnitCost { get; set; }
    public decimal UnitCost { get; set; }
    public decimal CommissionUnit { get; set; }
    public decimal OriginalCommissionUnit { get; set; }
}
public class Movement
{
    public bool Superseded { get; set; }
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int CarrierId { get; set; }
    public int Width { get; set; }
    [MaxLength(38)] public string Start { get; set; } = "";
    [MaxLength(38)] public string End { get; set; } = "";
    public long Quantity { get; set; }
    public int RootId { get; set; }
    public Document Root { get; set; } = null!;
    public int? FromId { get; set; }
    public int? ToId { get; set; }
    public int PriorAcquisitionId { get; set; }
    public DateOnly PriorReceived { get; set; }
    public decimal PriorUnitCost { get; set; }
    public decimal FromStockUnit { get; set; }
    public decimal ToStockUnit { get; set; }
    public decimal OriginalUnitCost { get; set; }
    public decimal Rate { get; set; }
    public int Face { get; set; }
    public decimal TransactionUnit { get; set; }
    public decimal CommissionUnit { get; set; }
    public decimal OriginalCommissionUnit { get; set; }
    public decimal CommissionExpenseUnit { get; set; }
    public int SaleSign { get; set; }
    public bool Internal { get; set; }
    public int? SalePartnerId { get; set; }
}
public class Audit
{
    public int Id { get; set; }
    public int? CompanyId { get; set; }
    [MaxLength(100)] public string Actor { get; set; } = "";
    [MaxLength(240)] public string Action { get; set; } = "";
    public DateTime At { get; set; } = DateTime.UtcNow;
}
public class CompanySetting
{
    public int CompanyId { get; set; }
    public long DefaultLowStock { get; set; } = 20;
}





