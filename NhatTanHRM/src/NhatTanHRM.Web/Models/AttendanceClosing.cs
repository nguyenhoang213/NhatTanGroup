using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum AttendanceClosingStatus : byte
{
    Draft = 0, PendingLevel1 = 1, PendingLevel2 = 2, Rejected = 3,
    Withdrawn = 4, Closed = 5, Reopened = 6
}

public enum AttendanceClosingConfirmationKind : byte { Employment = 1, Holiday = 2, Anomaly = 3, Adjustment = 4 }

public sealed class AttendanceClosingPeriod
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public DateOnly Month { get; set; }
    public AttendanceClosingStatus Status { get; set; }
    public int Revision { get; set; }
    public int LatestVersion { get; set; }
    public int? OfficialVersion { get; set; }
    public bool SourceChanged { get; set; }
    public bool Level1EditingLocked { get; set; }
    public DateTimeOffset? EditLockedAt { get; set; }
    [MaxLength(450)] public string? EditLockedBy { get; set; }
    public DateTimeOffset? CalculatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    [MaxLength(450)] public string? ClosedBy { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class AttendanceClosingVersion
{
    public long Id { get; set; }
    public long PeriodId { get; set; }
    public AttendanceClosingPeriod Period { get; set; } = null!;
    public int Number { get; set; }
    public AttendanceClosingStatus Status { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    [MaxLength(450)] public string SubmittedBy { get; set; } = "";
    public DateTimeOffset? ClosedAt { get; set; }
    [MaxLength(450)] public string? ClosedBy { get; set; }
    // Exact decimal values and all source evidence are serialized without rounding.
    public string ChecksJson { get; set; } = "[]";
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class AttendanceClosingResult
{
    public long Id { get; set; }
    public long PeriodId { get; set; }
    public AttendanceClosingPeriod Period { get; set; } = null!;
    public long? VersionId { get; set; }
    public AttendanceClosingVersion? Version { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    [MaxLength(20)] public string EmployeeCode { get; set; } = "";
    [MaxLength(150)] public string EmployeeName { get; set; } = "";
    public string ReportJson { get; set; } = "{}";
    public string SourceJson { get; set; } = "{}";
    public string SummaryJson { get; set; } = "{}";
    public string IssuesJson { get; set; } = "[]";
    public DateTimeOffset CalculatedAt { get; set; }
}

public sealed class AttendanceClosingConfirmation
{
    public long Id { get; set; }
    public long PeriodId { get; set; }
    public AttendanceClosingPeriod Period { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateOnly Day { get; set; }
    public AttendanceClosingConfirmationKind Kind { get; set; }
    public bool Eligible { get; set; }
    public decimal? Credit { get; set; }
    public string BasisJson { get; set; } = "{}";
    [MaxLength(500)] public string Reason { get; set; } = "";
    [MaxLength(450)] public string ActorUserId { get; set; } = "";
    public DateTimeOffset ConfirmedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

// Durable pending work. It survives restarts and is separate from immutable snapshots.
public sealed class AttendanceClosingRefresh
{
    public long Id { get; set; }
    public long PeriodId { get; set; }
    public AttendanceClosingPeriod Period { get; set; } = null!;
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public int Attempts { get; set; }
    [MaxLength(500)] public string? Error { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class AttendanceClosingSourceCursor
{
    [MaxLength(40)] public string Id { get; set; } = "attendance-events";
    public DateTimeOffset ReceivedAt { get; set; }
    public long EventId { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
