using NhatTanCard.Models;
namespace NhatTanCard.ViewModels;

public class StatisticsFilter
{
    public int? Company { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string Type { get; set; } = "paper";
    public bool Outgoing { get; set; }
    public int? Partner { get; set; }
    public int? Product { get; set; }
}
public record StatisticsFact(DateOnly Date, int CompanyId, string Company, int PartnerId, string Partner,
    int ProductId, string Product, decimal Rate, long Quantity, decimal Nominal, decimal Amount, int Face = 0, decimal Commission = 0);
public class PartnerStatistics
{
    public StatisticsFilter Filter { get; set; } = new();
    public List<StatisticsFact> Facts { get; set; } = [];
    public List<(int Id, string Name)> Partners { get; set; } = [];
    public List<(int Id, string Name)> Products { get; set; } = [];
    public bool Money { get; set; }
    public bool Export { get; set; }
}
