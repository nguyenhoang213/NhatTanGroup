using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace NhatTanAccounting.Models;

public class AppUser : IdentityUser { public string DisplayName { get; set; } = ""; public bool Active { get; set; } = true; }
public class Company
{
    public int Id { get; set; }
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(30)] public string TaxCode { get; set; } = "";
    [MaxLength(500)] public string Address { get; set; } = "";
    public bool ApprovalRequired { get; set; } = true;
    public string InventoryMethod { get; set; } = "MovingAverage";
    public string AccountingRegime { get; set; } = "Nội bộ";
    public byte[] RowVersion { get; set; } = [];
}
public class Branch
{
    public int Id { get; set; } public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [Required, MaxLength(200)] public string Name { get; set; } = "";
}
public class AccountingPeriod
{
    public int Id { get; set; } public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    public DateOnly Start { get; set; } public DateOnly End { get; set; } public bool Locked { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
public class Account
{
    public int Id { get; set; } public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    [Required, MaxLength(30)] public string Code { get; set; } = "";
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    public int? ParentId { get; set; } public Account? Parent { get; set; }
    public bool Active { get; set; } = true; public bool RequiresParty { get; set; }
    public string Category { get; set; } = "Asset";
}
public class CatalogItem
{
    public int Id { get; set; } public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    public int? BranchId { get; set; } public Branch? Branch { get; set; }
    [Required, MaxLength(30)] public string Kind { get; set; } = "Customer";
    [Required, MaxLength(50)] public string Code { get; set; } = "";
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(500)] public string Details { get; set; } = "";
    public bool Active { get; set; } = true;
    public byte[] RowVersion { get; set; } = [];
}
public enum DocumentStatus { Draft, Pending, Approved, Posted }
public class Document
{
    public long Id { get; set; } public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    public int BranchId { get; set; } public Branch Branch { get; set; } = null!;
    [MaxLength(30)] public string Number { get; set; } = "";
    [MaxLength(30)] public string Module { get; set; } = "General";
    [MaxLength(40)] public string Operation { get; set; } = "Journal";
    public DateOnly DocumentDate { get; set; } public DateOnly PostingDate { get; set; }
    public DateOnly? DueDate { get; set; } public int? PartyId { get; set; } public CatalogItem? Party { get; set; }
    [MaxLength(1000)] public string Description { get; set; } = "";
    public DocumentStatus Status { get; set; }
    public int? CounterpartyCompanyId { get; set; } public Company? CounterpartyCompany { get; set; }
    [MaxLength(100)] public string? InternalReference { get; set; }
    public long? ReversesId { get; set; } public Document? Reverses { get; set; }
    public string CreatedBy { get; set; } = ""; public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
    public List<DocumentLine> Lines { get; set; } = [];
    public List<Attachment> Attachments { get; set; } = [];
}
public class DocumentLine
{
    public long Id { get; set; } public long DocumentId { get; set; } public Document Document { get; set; } = null!;
    public int Position { get; set; } public string Description { get; set; } = "";
    public int DebitAccountId { get; set; } public Account DebitAccount { get; set; } = null!;
    public int CreditAccountId { get; set; } public Account CreditAccount { get; set; } = null!;
    public decimal Amount { get; set; } public int BranchId { get; set; } public Branch Branch { get; set; } = null!;
    public int? CostItemId { get; set; } public CatalogItem? CostItem { get; set; }
    public int? ItemId { get; set; } public CatalogItem? Item { get; set; }
    public int? WarehouseId { get; set; } public CatalogItem? Warehouse { get; set; }
    public decimal Quantity { get; set; }
    public int? DebitFundId { get; set; } public int? CreditFundId { get; set; } public int? DepartmentId { get; set; }
    public int? AssetId { get; set; } public Asset? Asset { get; set; }
    public long? SettlesDocumentId { get; set; } public Document? SettlesDocument { get; set; }
}
public class LedgerEntry
{
    public bool IsDebit { get; set; }
    public long Id { get; set; } public long DocumentId { get; set; } public Document Document { get; set; } = null!;
    public long DocumentLineId { get; set; } public DocumentLine DocumentLine { get; set; } = null!;
    public int CompanyId { get; set; } public int BranchId { get; set; } public int AccountId { get; set; } public Account Account { get; set; } = null!;
    public int? PartyId { get; set; } public int? CostItemId { get; set; }
    public int? FinancialAccountId { get; set; } public int? DepartmentId { get; set; }
    public int? AssetId { get; set; }
    public DateOnly Date { get; set; } public decimal Debit { get; set; } public decimal Credit { get; set; }
}
public class StockMovement
{
    public long Id { get; set; } public long DocumentId { get; set; } public Document Document { get; set; } = null!;
    public long DocumentLineId { get; set; } public DocumentLine DocumentLine { get; set; } = null!;
    public int CompanyId { get; set; } public int BranchId { get; set; } public int ItemId { get; set; } public int WarehouseId { get; set; }
    public decimal Quantity { get; set; } public decimal Value { get; set; } public DateOnly Date { get; set; }
}
public class AccessGrant
{
    public int Id { get; set; } public string RoleId { get; set; } = ""; public IdentityRole Role { get; set; } = null!;
    public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    public int? BranchId { get; set; } public Branch? Branch { get; set; }
    [MaxLength(30)] public string Module { get; set; } = "*";
    [MaxLength(30)] public string Action { get; set; } = "View";
}
public class AuditLog
{
    public long Id { get; set; } public DateTime At { get; set; } = DateTime.UtcNow;
    public string UserId { get; set; } = ""; public int? CompanyId { get; set; } public int? BranchId { get; set; }
    public string Action { get; set; } = ""; public string Entity { get; set; } = "";
    public string EntityId { get; set; } = ""; public string Detail { get; set; } = "";
}
public class Attachment
{
    public long Id { get; set; } public long DocumentId { get; set; } public Document Document { get; set; } = null!;
    public string FileName { get; set; } = ""; public byte[] Content { get; set; } = [];
}
public class Budget
{
    public int Id { get; set; } public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    public int? BranchId { get; set; } public Branch? Branch { get; set; } public int CostItemId { get; set; } public CatalogItem CostItem { get; set; } = null!;
    public DateOnly Start { get; set; } public DateOnly End { get; set; } public decimal Amount { get; set; }
}
public class Asset
{
    public int Id { get; set; } public int CompanyId { get; set; } public Company Company { get; set; } = null!;
    public int BranchId { get; set; } public Branch Branch { get; set; } = null!;
    public string Code { get; set; } = ""; public string Name { get; set; } = ""; public bool IsTool { get; set; }
    public DateOnly Start { get; set; } public decimal Cost { get; set; } public decimal Residual { get; set; } public int Months { get; set; }
    public int ExpenseAccountId { get; set; } public Account ExpenseAccount { get; set; } = null!;
    public int AccumulatedAccountId { get; set; } public Account AccumulatedAccount { get; set; } = null!;
    public bool Active { get; set; } = true;
}
public class AssetAllocation
{
    public int Id { get; set; } public int AssetId { get; set; } public Asset Asset { get; set; } = null!;
    public DateOnly Month { get; set; } public long DocumentId { get; set; } public Document Document { get; set; } = null!;
}
public class BankStatement
{
    public long Id { get; set; } public int CompanyId { get; set; } public int BranchId { get; set; } public int BankId { get; set; }
    [MaxLength(150)] public string Reference { get; set; } = ""; public DateOnly Date { get; set; } public decimal Amount { get; set; }
    public string Description { get; set; } = ""; public long? MatchedDocumentId { get; set; } public Document? MatchedDocument { get; set; }
}
public class IntegrationConfig
{
    public int Id { get; set; } public int CompanyId { get; set; } public string Provider { get; set; } = "HRM";
    public bool Enabled { get; set; } public string Endpoint { get; set; } = ""; public string SecretKeyName { get; set; } = "";
}
public class IntegrationMapping
{
    public int Id { get; set; } public int CompanyId { get; set; } public string Provider { get; set; } = "";
    public string Kind { get; set; } = ""; public string SourceCode { get; set; } = ""; public int LocalId { get; set; }
}
public class SyncReceipt
{
    public long Id { get; set; } public int CompanyId { get; set; } public string Provider { get; set; } = "";
    [MaxLength(150)] public string SourceReference { get; set; } = ""; public long DocumentId { get; set; } public Document Document { get; set; } = null!;
}
public class SyncLog
{
    public long Id { get; set; } public int CompanyId { get; set; } public DateTime At { get; set; } = DateTime.UtcNow;
    public string Provider { get; set; } = ""; public string SourceReference { get; set; } = "";
    public bool Success { get; set; } public string Message { get; set; } = "";
}
public class DefaultPosting
{
    public int Id { get; set; } public int CompanyId { get; set; } public string Operation { get; set; } = "";
    public int DebitAccountId { get; set; } public int CreditAccountId { get; set; }
}
