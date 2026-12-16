using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum WorkAcceptanceState : byte { NotRequired=0, Pending=1, Accepted=2, Declined=3 }
public enum WorkOperationalKind : byte { Extension=1, Transfer=2, Reopen=3, Cancel=4 }
public enum WorkOperationalStatus : byte { Pending=0, Approved=1, Rejected=2, Withdrawn=3 }

public sealed class WorkTaskOperationalRequest
{
    public long Id { get; set; }
    public int WorkTaskId { get; set; }
    public WorkTask Task { get; set; } = null!;
    public WorkOperationalKind Kind { get; set; }
    public WorkOperationalStatus Status { get; set; }
    public int RequestedByEmployeeId { get; set; }
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;
    [Required,MaxLength(1000)] public string Reason { get; set; } = "";
    public DateTime? OriginalDueAt { get; set; }
    public DateTime? ProposedDueAt { get; set; }
    public int OriginalAssigneeEmployeeId { get; set; }
    public int? ProposedAssigneeEmployeeId { get; set; }
    public WorkTaskStatus OriginalStatus { get; set; }
    public int? DecidedByEmployeeId { get; set; }
    public DateTime? DecidedAtUtc { get; set; }
    [MaxLength(1000)] public string? DecisionNote { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
