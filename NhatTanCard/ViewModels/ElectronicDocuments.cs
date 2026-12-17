using System.ComponentModel.DataAnnotations;
using NhatTanCard.Models;

namespace NhatTanCard.ViewModels;

public record ElectronicLineInput(int ProductId, long Quantity, decimal Nominal, decimal? Rate, decimal? Cost = null);
public class ElectronicDocumentInput
{
    public bool PostedEdit { get; set; }
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public int PartnerId { get; set; }
    public bool Outgoing { get; set; }
    public Guid RequestKey { get; set; } = Guid.NewGuid();
    public DateOnly Date { get; set; } = Services.Ledger.Today;
    public string? Version { get; set; }
    [StringLength(100)] public string? Reference { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    public string Rows { get; set; } = "[]";
}
public class ElectronicFilter
{
    public int? Company { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? Partner { get; set; }
    public int? Product { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public bool Outgoing { get; set; }
}
public record ElectronicDocumentRow(int Id, string Number, DateOnly Date, int CompanyId, string Company, string Partner,
    string Products, decimal Nominal, decimal Amount, ElectronicDocumentStatus Status);
public class ElectronicList
{
    public ElectronicFilter Filter { get; set; } = new();
    public List<ElectronicDocumentRow> Rows { get; set; } = [];
    public List<ElectronicPartner> Partners { get; set; } = [];
    public List<ElectronicProduct> Products { get; set; } = [];
    public bool More { get; set; }
    public bool Create { get; set; }
    public bool Export { get; set; }
    public decimal Nominal { get; set; }
    public decimal Amount { get; set; }
    public decimal Discount => Nominal - Amount;
}
public record ElectronicPreview(decimal Nominal, decimal Discount, decimal Amount, decimal Balance, decimal Expected,
    List<ElectronicPreviewLine> Lines);
public record ElectronicPreviewLine(int ProductId, long Quantity, decimal Nominal, decimal Rate, decimal Amount);
public record ElectronicHistoryRow(DateOnly Date, string Number, string Type, decimal Delta, int? DocumentId, int? FundId,
    string Note, bool Voided, decimal Balance = 0);
public record ElectronicHistory(int CompanyId, string Partner, bool Outgoing, decimal Balance, bool AllowDebt,
    List<ElectronicHistoryRow> Rows, DateOnly From, DateOnly To, int Page, bool More);
