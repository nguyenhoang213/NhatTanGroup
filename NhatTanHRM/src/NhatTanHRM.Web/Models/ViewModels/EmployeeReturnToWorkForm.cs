using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models.ViewModels;

public sealed class EmployeeReturnToWorkForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Thiếu phiên bản hồ sơ. Hãy tải lại trang.")]
    public string RowVersion { get; set; } = "";
    [StringLength(500, ErrorMessage = "Ghi chú không được vượt quá 500 ký tự.")]
    public string? Reason { get; set; }
    [ValidateNever]
    public Employee? Employee { get; set; }
}
