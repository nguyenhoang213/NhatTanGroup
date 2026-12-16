using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public sealed class WorkRequestAttachment
{
    public long Id { get; set; }
    public int WorkRequestId { get; set; }
    public WorkRequest WorkRequest { get; set; } = null!;
    [MaxLength(255)] public string FileName { get; set; } = "";
    [MaxLength(500)] public string StoragePath { get; set; } = "";
    [MaxLength(100)] public string ContentType { get; set; } = "";
    public long FileSize { get; set; }
    [MaxLength(450)] public string UploadedByUserId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
