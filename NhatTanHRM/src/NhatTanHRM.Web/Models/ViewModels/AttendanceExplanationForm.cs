using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace NhatTanHRM.Models.ViewModels;

public sealed class AttendanceExplanationForm
{
    [Range(1, long.MaxValue)]
    public long WorkScheduleId { get; set; }

    [Range(0, int.MaxValue)]
    public int PeriodIndex { get; set; }

    public DateOnly WorkDate { get; set; }

    [Display(Name = "Loại giải trình")]
    [EnumDataType(typeof(AttendanceExplanationType))]
    public AttendanceExplanationType Type { get; set; }

    [Display(Name = "Giờ vào đề nghị")]
    public DateTime? RequestedCheckIn { get; set; }

    [Display(Name = "Giờ ra đề nghị")]
    public DateTime? RequestedCheckOut { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập lý do giải trình.")]
    [StringLength(500)]
    [Display(Name = "Lý do giải trình")]
    public string Reason { get; set; } = string.Empty;

    [Display(Name = "Minh chứng đính kèm")]
    public List<IFormFile> Attachments { get; set; } = new();

}

public sealed class AttendanceExplanationDecisionForm
{
    [Range(1, int.MaxValue)]
    public int Id { get; set; }

    [Required]
    public string ActionName { get; set; } = string.Empty;

    [Display(Name = "Giờ vào được duyệt")]
    public DateTime? ApprovedCheckIn { get; set; }

    [Display(Name = "Giờ ra được duyệt")]
    public DateTime? ApprovedCheckOut { get; set; }

    public bool ExcuseLateArrival { get; set; }

    public bool ExcuseEarlyDeparture { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }
}
