using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class SystemWorkCreateModel : WorkTaskCreateModel
{
    // No employee means that the assignment is issued by the system.
    [Range(1, int.MaxValue)] public int? IssuerEmployeeId { get; set; }
    [Required] public string WorkspaceVersion { get; set; } = "";
}
