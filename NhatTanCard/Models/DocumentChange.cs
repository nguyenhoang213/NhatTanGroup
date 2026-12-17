using System.ComponentModel.DataAnnotations;
namespace NhatTanCard.Models;

public class DocumentChange
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public int CompanyId { get; set; }
    [MaxLength(100)] public string Actor { get; set; } = "";
    public DateTime At { get; set; }
    public string Before { get; set; } = "";
    public string After { get; set; } = "";
}
