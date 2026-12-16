using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace NhatTanWebsite.Domain;

public sealed class WebsiteUser : IdentityUser { public bool IsActive { get; set; } = true; }
public sealed class ContentItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(30)] public string Module { get; set; } = "pages";
    [MaxLength(2)] public string Language { get; set; } = "vi";
    public Guid TranslationKey { get; set; } = Guid.NewGuid();
    [MaxLength(180)] public string Slug { get; set; } = "";
    [MaxLength(180)] public string DraftSlug { get; set; } = "";
    [MaxLength(180)] public string? ScheduledSlug { get; set; }
    public string DraftJson { get; set; } = "{}";
    public string? PublishedJson { get; set; }
    public string? ScheduledJson { get; set; }
    public DateTimeOffset? PublishAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    [ConcurrencyCheck] public long Version { get; set; }
}
public sealed class ContentRevision
{
    public long Id { get; set; }
    public Guid ContentItemId { get; set; }
    public ContentItem ContentItem { get; set; } = null!;
    public string Json { get; set; } = "{}";
    [MaxLength(180)] public string Slug { get; set; } = "";
    public string Actor { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class ActivityLog
{
    public long Id { get; set; }
    public string Actor { get; set; } = "";
    public string Action { get; set; } = "";
    public string Target { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class MediaAsset
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(120)] public string Folder { get; set; } = "Chung";
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(300)] public string Alt { get; set; } = "";
    [MaxLength(1000)] public string Description { get; set; } = "";
    public string OriginalFile { get; set; } = "";
    public string WebFile { get; set; } = "";
    public string ThumbnailFile { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class Submission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? JobId { get; set; }
    [MaxLength(20)] public string Kind { get; set; } = "contact";
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    [Required, EmailAddress, MaxLength(250)] public string Email { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
    [Required, MaxLength(5000)] public string Message { get; set; } = "";
    public string? CvFile { get; set; }
    [MaxLength(30)] public string Status { get; set; } = "Mới";
    [MaxLength(2000)] public string Notes { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class RedirectRule
{
    public int Id { get; set; }
    [MaxLength(500)] public string Source { get; set; } = "";
    [MaxLength(500)] public string Destination { get; set; } = "";
}
