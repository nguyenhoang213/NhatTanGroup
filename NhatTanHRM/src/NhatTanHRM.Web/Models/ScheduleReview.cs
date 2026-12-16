using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum ScheduleReviewStatus : byte { Draft = 1, Submitted = 2, Confirmed = 3, Published = 4, Rejected = 5 }

public sealed class ScheduleReview
{
    public long Id { get; set; }
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
    public ScheduleReviewStatus Status { get; set; } = ScheduleReviewStatus.Draft;
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    [MaxLength(450)] public string? PublishedBy { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<ScheduleReviewItem> Items { get; set; } = [];
}

// Only publication changes WorkSchedules. Drafts and confirmed proposals never affect attendance.
public sealed class ScheduleReviewItem
{
    public long Id { get; set; }
    public long ReviewId { get; set; }
    public ScheduleReview Review { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public long? OriginalScheduleId { get; set; }
    public string? BeforeJson { get; set; }
    public string? AfterJson { get; set; }
}
