
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models
{
    public class EmployeeChangeRequestDetail
    {
        [Key]
        public int DetailID { get; set; }

        // Liên kết với yêu cầu chỉnh sửa
        [Required]
        public int RequestID { get; set; }

        // Ví dụ: Employee.PhoneNumber
        // hoặc Profile.IdentityNumber
        [Required]
        [StringLength(100)]
        public string FieldKey { get; set; } = string.Empty;

        // Giá trị trước khi thay đổi
        [StringLength(4000)]
        public string? OldValue { get; set; }

        // Giá trị nhân viên đề xuất
        [StringLength(4000)]
        public string? NewValue { get; set; }

        [ValidateNever]
        public virtual EmployeeChangeRequest Request { get; set; } = null!;
    }
}
