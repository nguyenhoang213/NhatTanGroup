using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using NhatTanHRM.Services;

namespace NhatTanHRM.Models.ViewModels;

public sealed class CandidateProbationForm : IValidatableObject
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Thiếu phiên bản hồ sơ. Hãy tải lại trang."), StringLength(100)] public string RowVersion { get; set; } = "";
    [Required(ErrorMessage = "Nhập họ và tên đệm."), StringLength(50)] public string LastName { get; set; } = "";
    [Required(ErrorMessage = "Nhập tên nhân viên."), StringLength(50)] public string FirstName { get; set; } = "";
    [Required(ErrorMessage = "Chọn giới tính.")] public bool? Gender { get; set; }
    [Required(ErrorMessage = "Chọn chi nhánh.")] public int? BranchId { get; set; }
    [Required(ErrorMessage = "Chọn phòng ban.")] public int? DepartmentId { get; set; }
    [Required(ErrorMessage = "Chọn chức vụ.")] public int? PositionId { get; set; }
    [Required(ErrorMessage = "Chọn ngày bắt đầu thử việc."), DataType(DataType.Date)] public DateOnly? StartsOn { get; set; }
    [DataType(DataType.Date)] public DateOnly? ExpectedEnd { get; set; }
    [ValidateNever] public CandidateApplicant? Candidate { get; set; }
    [ValidateNever] public IReadOnlyList<SelectListItem> Branches { get; set; } = [];
    [ValidateNever] public IReadOnlyList<SelectListItem> Departments { get; set; } = [];
    [ValidateNever] public IReadOnlyList<SelectListItem> Positions { get; set; } = [];
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (StartsOn is { Year: < 1900 or > 9998 }) yield return new("Ngày bắt đầu không hợp lệ.", [nameof(StartsOn)]);
        if (ExpectedEnd is { Year: < 1900 or > 9998 } || ExpectedEnd < StartsOn)
            yield return new("Ngày kết thúc dự kiến không được trước ngày bắt đầu.", [nameof(ExpectedEnd)]);
    }
}

public sealed class ConfirmOfficialForm : IValidatableObject
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Thiếu phiên bản nhân viên. Hãy tải lại trang."), StringLength(100)] public string RowVersion { get; set; } = "";
    [Required(ErrorMessage = "Chọn ngày chính thức."), DataType(DataType.Date)] public DateOnly? OfficialFrom { get; set; }
    [Required(ErrorMessage = "Nhập ghi chú xác nhận."), StringLength(500)] public string Reason { get; set; } = "";
    [ValidateNever] public Employee? Employee { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (OfficialFrom is { Year: < 1900 or > 9998 } || OfficialFrom > CandidateProbationService.Today)
            yield return new("Ngày chính thức không được sau ngày hiện tại.", [nameof(OfficialFrom)]);
    }
}
