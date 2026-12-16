using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public enum CandidateStatus
{
    New,
    Screening,
    Interview,
    Offered,
    Hired,
    Rejected,
    Withdrawn
}

public sealed class CandidateApplicant
{
    public int Id { get; set; }
    [Required, StringLength(20)] public string CandidateCode { get; set; } = "";
    [Required, StringLength(150)] public string FullName { get; set; } = "";
    [EmailAddress, StringLength(100)] public string? Email { get; set; }
    [StringLength(15), RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng 0.")]
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    [Required, StringLength(100)] public string AppliedPosition { get; set; } = "";
    [StringLength(20)] public string? IdentityNumber { get; set; }
    public DateOnly? IdentityIssueDate { get; set; }
    [StringLength(100)] public string? IdentityIssuePlace { get; set; }
    [StringLength(500)] public string? Address { get; set; }
    [StringLength(10)] public string? ProvinceCode { get; set; }
    [StringLength(10)] public string? WardCode { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.Validation.ValidateNever] public string? AddressSnapshot { get; set; }
    [StringLength(100)] public string? EducationLevel { get; set; }
    [StringLength(150)] public string? SchoolName { get; set; }
    [StringLength(100)] public string? Major { get; set; }
    [StringLength(100)] public string? Degree { get; set; }
    [StringLength(100)] public string? Source { get; set; }
    public ICollection<CandidateApplicantBranch> Branches { get; set; } = new List<CandidateApplicantBranch>();
    public ICollection<CandidateEducation> Educations { get; set; } = new List<CandidateEducation>();
    [StringLength(100)] public string? ResumeFileName { get; set; }
    [StringLength(100)] public string? AvatarFileName { get; set; }
    public DateOnly AppliedOn { get; set; }
    public CandidateStatus Status { get; set; } = CandidateStatus.New;
    [StringLength(2000)] public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int? ConvertedEmployeeId { get; set; }
    public DateTimeOffset? ConvertedAt { get; set; }
    [StringLength(450)] public string? ConvertedBy { get; set; }
    [Timestamp, Microsoft.AspNetCore.Mvc.ModelBinding.Validation.ValidateNever] public byte[] RowVersion { get; set; } = [];
}

public sealed class CandidateApplicantBranch
{
    public int CandidateApplicantId { get; set; }
    public CandidateApplicant CandidateApplicant { get; set; } = null!;
    public int BranchId { get; set; }
    public Branch Branch { get; set; } = null!;
}

public sealed class CandidateEducation
{
    public int Id { get; set; }
    public int CandidateApplicantId { get; set; }
    public CandidateApplicant CandidateApplicant { get; set; } = null!;
    [Required, StringLength(150)] public string SchoolName { get; set; } = "";
    [StringLength(100)] public string? EducationLevel { get; set; }
    [StringLength(100)] public string? Degree { get; set; }
    [StringLength(100)] public string? Major { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    [StringLength(500)] public string? Description { get; set; }
}
