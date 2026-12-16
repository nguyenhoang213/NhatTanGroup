using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public sealed class CompanyDocumentFolder
{
    public int Id { get; set; }
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(1000)] public string? Description { get; set; }
    public int? BranchId { get; set; }
    public Branch? Branch { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int? OwnerEmployeeId { get; set; }
    public Employee? OwnerEmployee { get; set; }
    [MaxLength(450)] public string CreatedByUserId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsArchived { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public ICollection<CompanyDocument> Documents { get; set; } = [];
}

public sealed class CompanyDocument
{
    public int Id { get; set; }
    public int FolderId { get; set; }
    public CompanyDocumentFolder Folder { get; set; } = null!;
    [Required, MaxLength(240)] public string Title { get; set; } = "";
    [MaxLength(80)] public string? DocumentCode { get; set; }
    [MaxLength(4000)] public string? Description { get; set; }
    public DateOnly? IssuedOn { get; set; }
    [MaxLength(450)] public string CreatedByUserId { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public bool IsArchived { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
    public ICollection<CompanyDocumentVersion> Versions { get; set; } = [];
}

public sealed class CompanyDocumentVersion
{
    public long Id { get; set; }
    public int DocumentId { get; set; }
    public CompanyDocument Document { get; set; } = null!;
    public int Number { get; set; }
    [Required, MaxLength(255)] public string FileName { get; set; } = "";
    [Required, MaxLength(40)] public string StoredName { get; set; } = "";
    [MaxLength(150)] public string ContentType { get; set; } = "application/octet-stream";
    public long Length { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
    [MaxLength(450)] public string UploadedByUserId { get; set; } = "";
    public DateTimeOffset UploadedAt { get; set; }
}
