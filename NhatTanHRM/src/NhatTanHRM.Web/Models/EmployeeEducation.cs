
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class EmployeeEducation
    {
        [Key]
        public int EducationID { get; set; }

        // Nhân viên sở hữu hồ sơ học vấn
        [Required]
        public int EmployeeID { get; set; }

        // Thông tin học vấn
        [Required]
        [StringLength(100)]
        public string SchoolName { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Major { get; set; }

        [StringLength(100)]
        public string? Degree { get; set; }

        [StringLength(100)]
        public string? EducationLevel { get; set; }

        public DateTime? StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        [StringLength(255)]
        public string? Description { get; set; }

        // Quan hệ với Employee
        [ValidateNever]
        public virtual Employee Employee { get; set; } = null!;
    }
}
