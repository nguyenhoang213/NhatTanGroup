using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class WorkTaskAcceptanceModel
{
    public int TaskId { get; set; }
    [Required] public string RowVersion { get; set; }="";
    public bool Accept { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
}
public sealed class WorkTaskOperationalModel
{
    public int TaskId { get; set; }
    [Required] public string RowVersion { get; set; }="";
    public WorkOperationalKind Kind { get; set; }
    [Required,StringLength(1000)] public string Reason { get; set; }="";
    public DateTime? ProposedDueAt { get; set; }
    public int? ProposedAssigneeEmployeeId { get; set; }
}
public sealed class WorkTaskDecisionModel
{
    public int TaskId { get; set; }
    public long Id { get; set; }
    [Required] public string RowVersion { get; set; }="";
    [Required] public string RequestVersion { get; set; }="";
    public bool Approve { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
}
