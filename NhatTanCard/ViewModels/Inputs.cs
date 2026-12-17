using System.ComponentModel.DataAnnotations;
using NhatTanCard.Models;

namespace NhatTanCard.ViewModels;

public class DocumentInput
{
    public bool PostedEdit { get; set; }
    public int Id { get; set; }
    public string? Version { get; set; }
    public DocumentKind Kind { get; set; }
    public int CompanyId { get; set; }
    public int? ToCompanyId { get; set; }
    public int? PartnerId { get; set; }
    public DateOnly Date { get; set; }
    [StringLength(50)] public string? Number { get; set; }
    [StringLength(100)] public string? ExternalNumber { get; set; }
    [StringLength(250)] public string? DeliveryAddress { get; set; }
    [StringLength(250)] public string? Reason { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
    public IFormFile? Attachment { get; set; }
    public int? OriginalId { get; set; }
    public bool ReconcileDiscountSeparately { get; set; }
    public string Rows { get; set; } = "[]";
    public string? SaleDraft { get; set; }
}
public record SaleDraftGroup(int ProductId, string? Rate, bool Manual, List<SaleDraftRange> Ranges, decimal? BaseRate = null);
public record SaleDraftRange(string? Start, string? End, string? Quantity, bool ByCount);
public record LineInput(int ProductId, string Start, string End, decimal? Rate, decimal? BaseRate = null);
public record DiscountInput(int ProductId, int? PartnerId, decimal? Rate, bool Remove, decimal? BaseRate = null);
public record Option(int Id, string Name);

