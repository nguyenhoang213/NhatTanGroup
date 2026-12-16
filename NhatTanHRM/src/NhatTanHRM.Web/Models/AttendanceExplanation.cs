
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum AttendanceExplanationType
{
    MissingCheckIn = 0,
    MissingCheckOut = 1,
    MissingBoth = 2,
    LateArrival = 3,
    EarlyDeparture = 4,
    DeviceError = 5,
    OtherBranch = 6,
    IncorrectAttendance = 7,
    Other = 8
}

public sealed class AttendanceExplanation
{
    [Key]
    public long Id { get; set; }

    // Liên kết với đơn từ chung
    public int WorkRequestId { get; set; }

    public WorkRequest WorkRequest { get; set; } = null!;

    // Lịch làm việc cần giải trình
    public long WorkScheduleId { get; set; }

    // Vị trí khung giờ trong ca, bắt đầu từ 0
    public int PeriodIndex { get; set; }

    // Ngày công
    public DateOnly WorkDate { get; set; }

    // Loại giải trình
    public AttendanceExplanationType Type { get; set; }

    // Lưu cấu hình khung giờ tại thời điểm gửi đơn
    public DateTime ExpectedStart { get; set; }

    public DateTime ExpectedEnd { get; set; }
    [MaxLength(64)] public string? ScheduleFingerprint { get; set; }

    // Giờ chấm công hệ thống ghi nhận khi gửi đơn
    public DateTimeOffset? OriginalCheckIn { get; set; }

    public DateTimeOffset? OriginalCheckOut { get; set; }

    // Giờ nhân viên đề nghị điều chỉnh
    public DateTimeOffset? RequestedCheckIn { get; set; }

    public DateTimeOffset? RequestedCheckOut { get; set; }

    // Giờ được người duyệt chấp nhận
    public DateTimeOffset? ApprovedCheckIn { get; set; }

    public DateTimeOffset? ApprovedCheckOut { get; set; }

    // Miễn tính đi muộn
    public bool ExcuseLateArrival { get; set; }

    // Miễn tính về sớm
    public bool ExcuseEarlyDeparture { get; set; }

    // Nội dung phản hồi của người duyệt
    [MaxLength(500)]
    public string? ReviewNote { get; set; }

    // Người duyệt
    [MaxLength(450)]
    public string? ReviewedByUserId { get; set; }

    // Thời điểm duyệt
    public DateTimeOffset? ReviewedAt { get; set; }

    // Thời điểm tạo
    public DateTimeOffset CreatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    // Kiểm soát cập nhật đồng thời
    [Timestamp]
    public byte[] Version { get; set; } = [];
}
