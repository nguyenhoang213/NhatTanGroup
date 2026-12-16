using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class AttendancePunchEditModel
{
    [Range(1, long.MaxValue)] public long Id { get; set; }
    [Range(1, int.MaxValue)] public int EmployeeId { get; set; }
    [Required] public DateTimeOffset? OriginalTime { get; set; }
    [Required(ErrorMessage = "Nhập thời điểm chấm công.")]
    public DateTime? LocalTime { get; set; }
}
