using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NhatTanHRM.Models;

public sealed class AttendanceDevice
{
    public int Id { get; set; }
    [MaxLength(32)] public string Code { get; set; } = "";
    [MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(80)] public string? Model { get; set; }
    [MaxLength(80)] public string? SerialNumber { get; set; }
    [MaxLength(32)] public string? MacAddress { get; set; }
    [MaxLength(45)] public string? IpAddress { get; set; }
    public int? BranchId { get; set; }
    public Branch? Branch { get; set; }
    public bool IsRegistered { get; set; } = true;
    [MaxLength(256)] public string? IsupDeviceId { get; set; }
    [MaxLength(2000)] public string? IsupKeyCiphertext { get; set; }
    [MaxLength(80)] public string? FirmwareVersion { get; set; }
    public bool IsupOnline { get; set; }
    public DateTimeOffset? IsupOnlineAt { get; set; }
    public DateTimeOffset? IsupOfflineAt { get; set; }
    public DateTimeOffset? IsupLastSeenAt { get; set; }
    public bool IsActive { get; set; } = true;
    public int SilenceMinutes { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    public DateTimeOffset? LastContactAt { get; set; }
    [NotMapped] public DateTimeOffset? LastSeenAt { get => LastContactAt; set => LastContactAt = value; }
    public DateTimeOffset? LastEventAt { get; set; }
    public DateTimeOffset? HistorySyncedUntil { get; set; }
    public DateTimeOffset? LastHeartbeatAt { get; set; }
    public int? ObservedIntervalSeconds { get; set; }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class AttendanceEmployeeMapping
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    [MaxLength(80)] public string DeviceEmployeeCode { get; set; } = "";
    public DateTimeOffset EffectiveFrom { get; set; }
    public DateTimeOffset? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    [Timestamp] public byte[] Version { get; set; } = [];
}

public enum AttendanceEventKind { Unclassified, Punch, Heartbeat, Other }
public enum AttendanceEventStatus { Unclassified, Unmapped, Mapped, Recorded, Rejected }

public sealed class AttendanceEvent
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public AttendanceDevice Device { get; set; } = null!;
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    [MaxLength(80)] public string? DeviceEmployeeCode { get; set; }
    [MaxLength(120)] public string? SourceEventId { get; set; }
    [MaxLength(64)] public string PayloadHash { get; set; } = "";
    public string? RawPayload { get; set; }
    [MaxLength(64)] public string DeduplicationKey { get; set; } = "";
    public DateTimeOffset? OccurredAt { get; set; }
    [NotMapped] public DateTimeOffset? EventTime { get => OccurredAt; set => OccurredAt = value; }
    public DateTimeOffset ReceivedAt { get; set; }
    [MaxLength(40)] public string? Method { get; set; }
    [MaxLength(200)] public string? ErrorReason { get; set; }
    public AttendanceEventKind Kind { get; set; }
    public AttendanceEventStatus Status { get; set; }
}

public sealed class AttendanceEventResolution
{
    public long Id { get; set; }
    public long EventId { get; set; }
    public AttendanceEvent Event { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    [MaxLength(450)] public string ActorId { get; set; } = "";
    [MaxLength(500)] public string Reason { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}
