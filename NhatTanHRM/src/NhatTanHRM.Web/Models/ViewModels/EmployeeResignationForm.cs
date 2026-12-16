using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models.ViewModels;

public sealed class EmployeeResignationForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Thiếu phiên bản hồ sơ. Hãy tải lại trang."), StringLength(100)]
    public string RowVersion { get; set; } = "";
    [StringLength(450)] public string? AccountId { get; set; }
    [StringLength(100)] public string? AccountVersion { get; set; }
    [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự.")]
    public string? Reason { get; set; }
    [ValidateNever] public Employee? Employee { get; set; }
    [ValidateNever] public string? AccountName { get; set; }
}
