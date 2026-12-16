using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NhatTanHRM.Models;

// A reservation is durable even when the terminal is offline or a write fails.
// A device ID can never be silently reassigned to a different employee.
public sealed class AttendanceDeviceEmployeeMapping
{
    public long Id { get; set; }
    public int DeviceId { get; set; }
    public int EmployeeId { get; set; }
    [MaxLength(80)] public string DeviceEmployeeCode { get; set; } = "";
    public int NumericId { get; set; }
    [MaxLength(32)] public string IdentityName { get; set; } = "";
    [MaxLength(100)] public string? AcceptedLegacyName { get; set; }
    public bool FromLegacyMapping { get; set; }
    [MaxLength(32)] public string State { get; set; } = "Reserved";
    [MaxLength(500)] public string Message { get; set; } = "Đã giữ ID, chưa xác nhận trên máy.";
    public DateTimeOffset EffectiveFrom { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ReservedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? VerifiedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class EmployeeBiometricTemplate
{
    public long Id { get; set; }
    public int EmployeeId { get; set; }
    // Slot 0 is a face record; slots 1..10 use the explicit finger convention.
    [Range(0,10)] public int FingerSlot { get; set; }
    [MaxLength(24)] public string DataFormat { get; set; } = "Fingerprint";
    public int SourceDeviceId { get; set; }
    [MaxLength(240)] public string CompatibilityKey { get; set; } = "";
    [JsonIgnore] public byte[] EncryptedTemplate { get; set; } = [];
    public int TemplateBytes { get; set; }
    public int? Quality { get; set; }
    public int Revision { get; set; } = 1;
    public bool IsDeleted { get; set; }
    public bool DeletionRequested { get; set; }
    public DateTimeOffset RegisteredAt { get; set; }
    [MaxLength(450)] public string RegisteredBy { get; set; } = "";
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class BiometricDeviceSync
{
    public long Id { get; set; }
    public long TemplateId { get; set; }
    public EmployeeBiometricTemplate Fingerprint { get; set; } = null!;
    public int DeviceId { get; set; }
    [MaxLength(80)] public string DeviceEmployeeCode { get; set; } = "";
    public int Revision { get; set; }
    [MaxLength(40)] public string State { get; set; } = "Pending";
    public DateTimeOffset? VerifiedAt { get; set; }
    [MaxLength(500)] public string Message { get; set; } = "Chờ đồng bộ.";
    [JsonIgnore] public byte[]? EncryptedVerifiedTemplate { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class BiometricOperation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ClientRequestId { get; set; }
    [MaxLength(450)] public string ActorUserId { get; set; } = "";
    public int EmployeeId { get; set; }
    public int DeviceId { get; set; }
    public long? CardId {get;set;}
    [MaxLength(80)] public string DeviceEmployeeCode { get; set; } = "";
    [MaxLength(24)] public string Kind { get; set; } = "";
    public int FingerSlot { get; set; }
    public Guid? CaptureOperationId { get; set; }
    public Guid? ParentOperationId { get; set; }
    public bool AutoDispatch { get; set; }
    public bool DeleteAll { get; set; }
    public bool NativeMutationStarted { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; } = DateTimeOffset.UtcNow;
    public int? LeaseDeviceId { get; set; }
    public bool ConfirmOverwrite { get; set; }
    public int ExpectedRevision { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
    [MaxLength(48)] public string State { get; set; } = "Queued";
    [MaxLength(500)] public string Message { get; set; } = "Đang chờ Worker.";
    public int? Quality { get; set; }
    public int TemplateBytes { get; set; }
    [MaxLength(240)] public string CompatibilityKey { get; set; } = "";
    [JsonIgnore] public byte[]? PendingEncryptedTemplate { get; set; }
    // Metadata-only inventory/import progress. Never contains template/image bytes.
    [JsonIgnore] public string? ResultJson { get; set; }
    public bool CancelRequested { get; set; }
    [MaxLength(24)] public string DataFormat { get; set; } = "Fingerprint";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; } = DateTimeOffset.UtcNow.AddMinutes(10);
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid? WorkerInstanceId { get; set; }
    public long? DeviceGeneration { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class BiometricDeviceCapability
{
    public int DeviceId { get; set; }
    public bool CaptureSupported { get; set; }
    public bool EnrollmentSupported { get; set; }
    public bool DeleteSupported { get; set; }
    public bool OverwriteSupported { get; set; }
    public bool FaceCaptureSupported { get; set; }
    public bool FaceEnrollmentSupported { get; set; }
    public bool FaceDeleteSupported { get; set; }
    public bool FaceModelSupported { get; set; }
    [MaxLength(16)] public string EnrollmentMode { get; set; } = "";
    public bool Online { get; set; }
    public int FingerMin { get; set; } = 1;
    public int FingerMax { get; set; }
    [MaxLength(80)] public string Model { get; set; } = "";
    [MaxLength(80)] public string Firmware { get; set; } = "";
    [MaxLength(240)] public string CompatibilityKey { get; set; } = "";
    [MaxLength(500)] public string Message { get; set; } = "Chưa kiểm tra khả năng hỗ trợ.";
    public DateTimeOffset CheckedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}

public sealed class BiometricAudit
{
    public long Id { get; set; }
    public Guid OperationId { get; set; }
    public int EmployeeId { get; set; }
    public int DeviceId { get; set; }
    public int FingerSlot { get; set; }
    [MaxLength(450)] public string ActorUserId { get; set; } = "";
    [MaxLength(24)] public string Action { get; set; } = "";
    [MaxLength(48)] public string State { get; set; } = "";
    [MaxLength(500)] public string Message { get; set; } = "";
    public DateTimeOffset At { get; set; } = DateTimeOffset.UtcNow;
}
