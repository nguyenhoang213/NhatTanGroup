using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels;

public sealed class WorkTaskDeadlineModel
{
    [Range(1, int.MaxValue)] public int Id { get; set; }
    [Required(ErrorMessage="Thiếu phiên bản công việc. Hãy tải lại danh sách.")] public string RowVersion { get; set; } = "";
    public DateTime? DueAt { get; set; }
}

public sealed class WorkTaskEditModel : WorkTaskCreateModel, IValidatableObject
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Thiếu phiên bản công việc. Hãy tải lại trước khi lưu.")] public string RowVersion { get; set; } = "";
    [MaxLength(100)] public string? WorkspaceVersion { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (WorkspaceId.HasValue && string.IsNullOrWhiteSpace(WorkspaceVersion))
            yield return new ValidationResult("Thiếu phiên bản không gian chung. Hãy tải lại biểu mẫu trước khi lưu.", [nameof(WorkspaceVersion)]);
    }
}
public sealed class WorkTaskBulkItem
{
    public int Id { get; set; }
    [Required] public string RowVersion { get; set; } = "";
}
public sealed class WorkTaskBulkModel
{
    [Required, MinLength(1), MaxLength(100)] public WorkTaskBulkItem[] Items { get; set; } = [];
    [Required] public string Operation { get; set; } = "";
    public WorkTaskPriority? Priority { get; set; }
    public int? PersonalGroupId { get; set; }
}
public sealed class WorkTaskContentModel
{
    public int TaskId { get; set; }
    public long Id { get; set; }
    [Required] public string RowVersion { get; set; } = "";
    [StringLength(4000)] public string? Content { get; set; }
    [Range(0,100000)] public int SortOrder { get; set; }
}
