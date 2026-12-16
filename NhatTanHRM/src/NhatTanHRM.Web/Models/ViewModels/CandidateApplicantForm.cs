using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class CandidateApplicantForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập họ và tên ứng viên."), StringLength(150)]
    public string FullName { get; set; } = "";
    [EmailAddress(ErrorMessage = "Email không đúng định dạng."), StringLength(100)]
    public string? Email { get; set; }
    [StringLength(15), RegularExpression(@"^0\d{9}$", ErrorMessage = "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng 0.")]
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    [Required(ErrorMessage = "Nhập vị trí ứng tuyển."), StringLength(100)]
    public string AppliedPosition { get; set; } = "";
    [RegularExpression(@"^(?:\d{9}|\d{12})$", ErrorMessage = "CCCD/CMND phải gồm đúng 9 hoặc 12 chữ số.")]
    public string? IdentityNumber { get; set; }
    public DateOnly? IdentityIssueDate { get; set; }
    [StringLength(100)] public string? IdentityIssuePlace { get; set; }
    [StringLength(500)] public string? Address { get; set; }
    public AddressInput AddressInput { get; set; } = new();
    [Microsoft.AspNetCore.Mvc.ModelBinding.Validation.ValidateNever] public string? AddressSnapshot { get; set; }
    [StringLength(10)] public string? ProvinceCode { get; set; }
    [StringLength(10)] public string? WardCode { get; set; }
    [StringLength(100)] public string? EducationLevel { get; set; }
    [StringLength(150)] public string? SchoolName { get; set; }
    [StringLength(100)] public string? Major { get; set; }
    [StringLength(100)] public string? Degree { get; set; }
    public List<int> BranchIds { get; set; } = [];
    [StringLength(100)] public string? Source { get; set; }
    [Required(ErrorMessage = "Chọn ngày tiếp nhận hồ sơ.")]
    public DateOnly? AppliedOn { get; set; }
    [EnumDataType(typeof(CandidateStatus), ErrorMessage = "Trạng thái hồ sơ không hợp lệ.")]
    public CandidateStatus Status { get; set; } = CandidateStatus.New;
    [StringLength(2000)] public string? Notes { get; set; }
    public List<CandidateEducationForm> Educations { get; set; } = [];
    public IFormFile? Resume { get; set; }
    public IFormFile? Avatar { get; set; }
    public bool RemoveResume { get; set; }
    public bool RemoveAvatar { get; set; }
}

public sealed class CandidateEducationForm
{
    [Required(ErrorMessage = "Nhập tên trường.")]
    [StringLength(150)] public string SchoolName { get; set; } = "";
    [StringLength(100)] public string? EducationLevel { get; set; }
    [StringLength(100)] public string? Degree { get; set; }
    [StringLength(100)] public string? Major { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    [StringLength(500)] public string? Description { get; set; }
}
