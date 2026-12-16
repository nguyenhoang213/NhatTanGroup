using System.ComponentModel.DataAnnotations;
namespace NhatTanHRM.Models;

public enum WorkNoticeKind : byte { Assigned=1, Workflow, Comment, Mention, DueSoon, Overdue }
public enum WorkNoticeMode : byte { Off=0, Inbox=1, InboxAndPush=2 }
public sealed class WorkNotificationPreference
{
    [MaxLength(450)] public string UserId { get; set; } = "";
    public WorkNoticeKind Kind { get; set; }
    public WorkNoticeMode Mode { get; set; } = WorkNoticeMode.InboxAndPush;
    public int LeadMinutes { get; set; } = 60;
    public byte[] RowVersion { get; set; } = [];
}
public sealed class WorkWorkspaceDocument
{
    public int Id { get; set; }
    public int WorkspaceId { get; set; }
    public int UploadedByEmployeeId { get; set; }
    [MaxLength(255)] public string OriginalName { get; set; } = "";
    [MaxLength(80)] public string StoredName { get; set; } = "";
    public long Size { get; set; }
    public bool IsArchived { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public byte[] RowVersion { get; set; } = [];
}
public sealed class WorkReminderCursor
{
    public int Id { get; set; } = 1;
    public int LastTaskId { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
public sealed class WorkPreferenceAudit
{
    public long Id { get; set; }
    [MaxLength(450)] public string UserId { get; set; } = "";
    [MaxLength(4000)] public string BeforeJson { get; set; } = "";
    [MaxLength(4000)] public string AfterJson { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
