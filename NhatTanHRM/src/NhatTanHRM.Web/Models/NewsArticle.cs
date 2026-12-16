using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum NewsArticleStatus : byte { Draft = 1, Published = 2, Archived = 3 }
public sealed class NewsArticle
{
    public int Id { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(500)] public string? Summary { get; set; }
    [Required, MaxLength(50000)] public string Body { get; set; } = "";
    public bool AllEmployees { get; set; }
    public NewsArticleStatus Status { get; set; } = NewsArticleStatus.Draft;
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public List<NewsRecipient> Recipients { get; set; } = [];
    public List<NewsAttachment> Attachments { get; set; } = [];
}
public sealed class NewsRecipient
{
    public int ArticleId { get; set; }
    public NewsArticle Article { get; set; } = null!;
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
}
public sealed class NewsAttachment
{
    public long Id { get; set; }
    public int ArticleId { get; set; }
    public NewsArticle Article { get; set; } = null!;
    [MaxLength(255)] public string FileName { get; set; } = "";
    [MaxLength(64)] public string StorageName { get; set; } = "";
    [MaxLength(100)] public string ContentType { get; set; } = "";
    public long Length { get; set; }
}
