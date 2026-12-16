using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class NewsArticleForm : IValidatableObject
{
    public int Id { get; set; }
    public string? RowVersion { get; set; }
    [Required(ErrorMessage = "Nhập tiêu đề bản tin."), StringLength(200, ErrorMessage = "Tiêu đề có tối đa 200 ký tự.")] public string Title { get; set; } = "";
    [StringLength(500, ErrorMessage = "Đoạn giới thiệu có tối đa 500 ký tự.")] public string? Summary { get; set; }
    [StringLength(50000, ErrorMessage = "Nội dung có tối đa 50.000 ký tự.")] public string? Body { get; set; }
    public bool AllEmployees { get; set; } = true;
    public int[] EmployeeIds { get; set; } = [];
    public List<IFormFile>? Files { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Id != 0 && string.IsNullOrWhiteSpace(RowVersion))
            yield return new ValidationResult("Thiếu phiên bản bản tin. Hãy tải lại trang trước khi sửa.", [nameof(RowVersion)]);
    }
}
