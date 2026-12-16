
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class EmployeeEmergencyContact
    {
        [Key]
        public int EmergencyContactID { get; set; }

        // Nhân viên sở hữu thông tin liên hệ
        [Required]
        public int EmployeeID { get; set; }

        // Thông tin người liên hệ
        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Relationship { get; set; } = string.Empty;

        [StringLength(20)]
        public string? PhoneNumber { get; set; }

        [Display(Name = "Ngày sinh")]
        [StringLength(10)]
        [NhatTanHRM.Models.Validation.PartialBirthDate]
        public string? DateOfBirth { get; set; }

        [StringLength(255)]
        public string? Address { get; set; }

        [StringLength(255)]
        public string? Note { get; set; }

        // Quan hệ với Employee
        [ValidateNever]
        public virtual Employee Employee { get; set; } = null!;
    }
}
