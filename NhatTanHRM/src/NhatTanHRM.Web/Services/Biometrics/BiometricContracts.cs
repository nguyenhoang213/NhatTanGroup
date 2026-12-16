using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services.Biometrics;

public static class FingerSlots
{
    // ISAPI defines numeric slots 1..10, not anatomical names. This application's explicit convention
    // is used identically for capture fingerNo and enrollment fingerPrintID; never infer it from a picture.
    public static readonly string[] Names = ["Ngón cái tay trái", "Ngón trỏ tay trái", "Ngón giữa tay trái", "Ngón áp út tay trái", "Ngón út tay trái",
        "Ngón cái tay phải", "Ngón trỏ tay phải", "Ngón giữa tay phải", "Ngón áp út tay phải", "Ngón út tay phải"];
    public static string Name(int slot) => slot==0?"Khuôn mặt":slot is >= 1 and <= 10 ? Names[slot - 1] : "Không hợp lệ";
    public static string Permission(string kind) => kind switch
    {
        "InspectDeviceUser" or "ReplaceDeviceUser" => "Biometrics.Delete",
        "Probe" => "Biometrics.View", "Capture" or "Save" or "Pull" or "CardRead" or "Cancel" or "Discard" or "ConfirmStopped" => "Biometrics.Register",
        "Sync" or "SyncUser" or "BulkSync" or "ReadUsers" or "CardSync" or "ChangeEmptyUserId" or "ChangeUserId" or "AutoSyncSample" => "Biometrics.Sync", "UploadFace" => "Biometrics.Register", "Delete" or "CardDelete" or "ClearTestUsers" => "Biometrics.Delete", _ => throw new RequestRuleException("Thao tác không hợp lệ.")
    };
    public static bool InProgress(string state) => state is "Queued" or "Running" or "WaitingForFinger" or "Saving" or "Verifying";
}

public sealed class BiometricCommandForm
{
    [Range(1,int.MaxValue)] public int EmployeeId { get; set; }
    [Range(1,int.MaxValue)] public int DeviceId { get; set; }
    [Range(0,10)] public int FingerSlot { get; set; } = 1;
    public Guid ClientRequestId { get; set; }
    public Guid? CaptureOperationId { get; set; }
    public bool ConfirmOverwrite { get; set; }
    public bool ActivateAttendanceAccess { get; set; }
    public bool DeleteAll { get; set; }
    public int ExpectedRevision { get; set; }
    [Range(3,30)] public int TimeoutSeconds { get; set; } = 30;
}

public sealed record BiometricOperationView(Guid Id, string Kind, string State, string Message, int EmployeeId,
    int DeviceId, int FingerSlot, int? Quality, int TemplateBytes, bool Busy, DateTimeOffset UpdatedAt);
public sealed record FingerprintView(long Id, int FingerSlot, string FingerName, int SourceDeviceId, string SourceDevice,
    DateTimeOffset RegisteredAt, int Revision, int? Quality, object[] Devices);
public sealed record BiometricDeviceView(int Id, string Name, string DeviceId, string? Model, string? IpAddress,
    int? BranchId, string BranchName, bool Online, bool CaptureSupported, bool EnrollmentSupported, bool DeleteSupported,
    bool CapabilityFresh, int FingerMin, int FingerMax, string CompatibilityKey, string Message,
    bool FaceCaptureSupported=false,bool FaceEnrollmentSupported=false,bool FaceDeleteSupported=false)
{
    public string? EmployeeDeviceCode { get; init; }
    public string IdentityState { get; init; } = "Unassigned";
    public string LastSyncState { get; init; } = "";
    public string LastSyncMessage { get; init; } = "";
    public bool CanSync { get; init; }
    public string LastSyncKind { get; init; } = "";
    public int LastSyncFingerSlot { get; init; }
}

public sealed class FaceUploadForm
{
    [Range(1,int.MaxValue)] public int EmployeeId { get; set; }
    [Range(1,int.MaxValue)] public int DeviceId { get; set; }
    public Guid ClientRequestId { get; set; }
    public int ExpectedRevision { get; set; }
    public bool ConfirmOverwrite { get; set; }
    [Required] public IFormFile? Image { get; set; }
}

public sealed class BiometricTemplateProtector(IDataProtectionProvider provider)
{
    private IDataProtector Protector(int employeeId, int slot) => provider.CreateProtector("EmployeeBiometricTemplate.v1", employeeId.ToString(), slot.ToString());
    public byte[] Protect(int employeeId, int slot, byte[] bytes)
    {
        if (slot is < 0 or > 10 || bytes.Length<1 || bytes.Length>(slot==0?1024*1024:16384)) throw new RequestRuleException("Mẫu sinh trắc học không hợp lệ.");
        return Protector(employeeId, slot).Protect(bytes);
    }
    public byte[] Unprotect(int employeeId, int slot, byte[] cipher) => Protector(employeeId, slot).Unprotect(cipher);
}

// Only operation identifiers cross IPC. Fingerprint plaintext and ciphertext never enter a browser DTO.
public sealed record BiometricPipeRequest(Guid OperationId, string ActorUserId, DateTimeOffset IssuedAt, Guid Nonce);
public sealed record BiometricPipeReply(Guid Nonce, bool Accepted);
public interface IBiometricWorkerClient { Task<bool> Notify(Guid operationId, string actor, CancellationToken ct); }

public sealed class CapturedBiometricTemplate(byte[] template,int? quality,string format="Fingerprint"):IDisposable
{
    [System.Text.Json.Serialization.JsonIgnore] public byte[] Template { get; } = template;
    public int? Quality { get; } = quality;
    public string Format { get; } = format;
    public void Dispose() => CryptographicOperations.ZeroMemory(Template);
    public override string ToString() => "CapturedBiometricTemplate (sensitive data redacted)";
}
public interface IBiometricDeviceTransport
{
    void DeleteUserForReplacement(string id,long generation,string code,string expectedName,string expectedSerial)=>throw new RequestRuleException("Thiết bị chưa hỗ trợ thay toàn bộ nhân viên.");
    string ReadEmptyUserProfile(string id,long generation,string code,string expectedName)=>throw new RequestRuleException("Chưa hỗ trợ chuyển ID hồ sơ trống.");
    void CreateEmptyUserCopy(string id,long generation,string target,string profile)=>throw new RequestRuleException("Chưa hỗ trợ chuyển ID hồ sơ trống.");
    void DeleteEmptyUserCopy(string id,long generation,string source,string profile)=>throw new RequestRuleException("Chưa hỗ trợ chuyển ID hồ sơ trống.");
    void DeleteTestUser(string deviceId,long generation,string serial,string code)
        =>throw new RequestRuleException("Transport chưa hỗ trợ xóa người dùng máy test.");
    IDisposable? BeginOperation(CancellationToken ct)=>null;
    long Generation(string deviceId);
    BiometricDeviceCapability Probe(string deviceId, long generation);
    bool UserExists(string deviceId,long generation,string employeeCode);
    DeviceUser? ReadUser(string deviceId,long generation,string employeeCode)
        => throw new RequestRuleException("Transport chưa hỗ trợ xác minh chủ sở hữu ID trên máy.");
    IReadOnlyList<DeviceUser> ListUsers(string deviceId,long generation)
        => throw new RequestRuleException("Transport chưa hỗ trợ đọc đầy đủ ID trên máy; không cấp ID tự động.");
    void EnsureUser(string deviceId,long generation,string employeeCode,string name);
    void RenameUser(string deviceId,long generation,string employeeCode,string expectedName,string name)
        =>throw new RequestRuleException("Máy chưa xác nhận hỗ trợ đổi riêng họ tên; giữ nguyên hồ sơ trên máy.");
    string? RecognitionStatus(string deviceId,long generation,string employeeCode,int slot)=>null;
    void ActivateAttendanceAccess(string deviceId,long generation,string employeeCode,string expectedName)
        =>throw new RequestRuleException("Thiết bị chưa hỗ trợ kiểm tra/cấp quyền xác thực đầu đọc.");
    CapturedBiometricTemplate Capture(string deviceId,long generation,int fingerSlot,int timeoutSeconds,Action<int>? progress=null);
    (bool Exists,bool Matches) Inspect(string deviceId,long generation,string employeeCode,int slot,byte[]? expected);
    CapturedBiometricTemplate? Read(string deviceId,long generation,string employeeCode,int slot)
        =>throw new RequestRuleException("Transport chưa hỗ trợ lấy mẫu đã lưu trên máy.");
    IReadOnlyList<DeviceAttendanceCard> ReadCards(string deviceId,long generation,string employeeCode)
        =>throw new RequestRuleException("Thiết bị chưa hỗ trợ đọc thẻ qua ISUP.");
    DeviceAttendanceCard? ReadCard(string deviceId,long generation,string cardNumber)
        =>throw new RequestRuleException("Thiết bị chưa hỗ trợ xác minh chủ sở hữu thẻ.");
    void CreateCard(string deviceId,long generation,string employeeCode,string cardNumber)
        =>throw new RequestRuleException("Thiết bị chưa hỗ trợ tạo thẻ qua ISUP.");
    void DeleteCard(string deviceId,long generation,string employeeCode,string cardNumber)
        =>throw new RequestRuleException("Thiết bị chưa hỗ trợ xóa riêng thẻ qua ISUP.");
    void Write(string deviceId,long generation,string employeeCode,int slot,byte[] template,BiometricDeviceCapability capability);
    void Delete(string deviceId,long generation,string employeeCode,int slot,BiometricDeviceCapability capability);
}

public sealed record DeviceUser(string Code, string Name);

public sealed class DeviceFingerprintDuplicateException(string existingEmployeeCode):Exception(
    "Máy báo vân tay đã tồn tại ở ID "+existingEmployeeCode+"; cần đối chiếu chủ mẫu trước khi chuyển.")
{
    public string ExistingEmployeeCode {get;}=existingEmployeeCode;
}

public sealed class FaceImageVerificationUnavailableException() : Exception(
    "Máy đã có bản ghi khuôn mặt đúng ID nhưng chỉ trả dữ liệu mô hình, chưa trả ảnh JPEG để đối chiếu. Cần kiểm tra kết quả trên máy; không tự ghi đè.");
