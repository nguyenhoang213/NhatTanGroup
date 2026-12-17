namespace NhatTanCard.ViewModels;

public record ElectronicAdjustmentRow(int Id, int DocumentId, bool Returned, DateOnly Date, string Number,
    string Company, string Partner, string Products, decimal Nominal, decimal Amount, string Reason, bool Voided, bool Outgoing);
public class ElectronicAdjustments
{
    public ElectronicFilter Filter { get; set; } = new();
    public string Kind { get; set; } = "all";
    public List<ElectronicAdjustmentRow> Rows { get; set; } = [];
    public List<NhatTanCard.Models.ElectronicPartner> Partners { get; set; } = [];
    public List<NhatTanCard.Models.ElectronicProduct> Products { get; set; } = [];
    public bool More { get; set; }
}
