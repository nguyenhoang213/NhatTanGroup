
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class EmployeeDocument
    {
        [Key]
        public int DocumentID { get; set; }

        // Nhân viên sở hữu tài liệu
        [Required]
        public int EmployeeID { get; set; }

        // Thông tin tài liệu
        [Required]
        [StringLength(100)]
        public string DocumentName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string DocumentType { get; set; } = string.Empty;

        [Required]
        [StringLength(255)]
        public string FileName { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string FilePath { get; set; } = string.Empty;

        [StringLength(100)]
        public string? ContentType { get; set; }

        public long? FileSize { get; set; }

        public DateTime UploadDate { get; set; } = DateTime.Now;

        [StringLength(255)]
        public string? Description { get; set; }

        // Quan hệ với Employee
        [ValidateNever]
        public virtual Employee Employee { get; set; } = null!;
    }
}
