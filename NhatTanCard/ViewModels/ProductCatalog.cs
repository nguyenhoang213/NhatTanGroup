using System.ComponentModel.DataAnnotations;
using NhatTanCard.Models;

namespace NhatTanCard.ViewModels;

public class CatalogProductInput
{
    public string? Key { get; set; }
    public string Type { get; set; } = "paper";
    public int CarrierId { get; set; }
    [StringLength(30)] public string? Code { get; set; }
    [StringLength(150)] public string? Name { get; set; }
    public int? ScopeCompanyId { get; set; }
    public bool Active { get; set; } = true;
    public string? Face { get; set; }
    public long LowStock { get; set; }
    public int TopupKind { get; set; } = 1;
    public bool TrackStock { get; set; } = true;
}
public record CatalogProductRow(string Key, string Type, int CarrierId, string Carrier, string Code, string Name,
    int Face, long LowStock, bool Active, bool CarrierActive, int? ScopeCompanyId, string ScopeName, int TopupKind, bool TrackStock, bool CanEdit);
public class ProductCatalogPage
{
    public List<CatalogProductRow> Rows { get; set; } = [];
    public List<Carrier> Carriers { get; set; } = [];
    public List<Company> Companies { get; set; } = [];
    public string Type { get; set; } = "all";
    public int? Carrier { get; set; }
    public string Status { get; set; } = "all";
    public string? Search { get; set; }
    public int? Company { get; set; }
    public int PaperCount { get; set; }
    public int TopupCount { get; set; }
    public int PincodeCount { get; set; }
    public bool CanEditElectronic { get; set; }
}
