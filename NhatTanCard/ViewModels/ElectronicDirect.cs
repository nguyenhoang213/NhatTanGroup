using System.ComponentModel.DataAnnotations;

namespace NhatTanCard.ViewModels;

public class ElectronicDirectInput
{
    public bool PostedEdit { get; set; }
    public int PurchaseId { get; set; }
    public int SaleId { get; set; }
    public Guid RequestKey { get; set; } = Guid.NewGuid();
    public string? PurchaseVersion { get; set; }
    public string? SaleVersion { get; set; }
    public int CompanyId { get; set; }
    public int SupplierId { get; set; }
    public int CustomerId { get; set; }
    public DateOnly Date { get; set; } = Services.Ledger.Today;
    public decimal? DefaultBuyRate { get; set; }
    [StringLength(100)] public string? Reference { get; set; }
    [StringLength(500)] public string? Note { get; set; }
    public string Rows { get; set; } = "[]";
}

public record ElectronicDirectLine(int ProductId, long Quantity, decimal Nominal, decimal? BuyRate, decimal? SellRate = null);
public record ElectronicDirectPreview(decimal Nominal, decimal Purchase, decimal Sale, decimal? Profit, decimal? Commission, decimal? Net,
    decimal SupplierAfter, decimal CustomerAfter);
