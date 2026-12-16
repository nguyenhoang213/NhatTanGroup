
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models
{
    public enum EmploymentStage : byte { Existing = 0, Probation = 1, Official = 2 }

    public class Employee : IValidatableObject
    {
        [Key]
        public int EmployeeID { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã nhân viên.")]
        [StringLength(20, ErrorMessage = "Mã nhân viên không được vượt quá 20 ký tự.")]
        public string EmployeeCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên.")]
        [StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập họ.")]
        [StringLength(50)]
        public string LastName { get; set; } = string.Empty;

        public bool Gender { get; set; }

        public DateTime? DateOfBirth { get; set; }

        [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
        [StringLength(100)]
        public string? Email { get; set; }

        [StringLength(15)]
        [RegularExpression(@"^0\d{9}$",
            ErrorMessage = "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng 0.")]
        public string? PhoneNumber { get; set; }

        public DateTime? StartDate { get; set; }

        public bool isActive { get; set; } = true;
        public EmploymentStage EmploymentStage { get; set; }
        public DateOnly? ProbationStartDate { get; set; }
        public DateOnly? ProbationEndDate { get; set; }
        public DateOnly? OfficialFromDate { get; set; }
        [Timestamp, ValidateNever] public byte[] EmploymentStageVersion { get; set; } = [];

        public int? BranchID { get; set; }

        [ValidateNever]
        public virtual Branch Branch { get; set; } = null!;

        public int? DepartmentID { get; set; }

        [ValidateNever]
        public virtual Department Department { get; set; } = null!;

        public int? PositionID { get; set; }

        [ValidateNever]
        public virtual Position Position { get; set; } = null!;

        public virtual EmployeeProfile? Profile { get; set; }
        public virtual EmployeeSocialInsurance? SocialInsurance { get; set; }

        public virtual ICollection<EmployeeEducation> Educations { get; set; }
            = new List<EmployeeEducation>();

        public virtual ICollection<EmployeeEmergencyContact> EmergencyContacts { get; set; }
            = new List<EmployeeEmergencyContact>();

        public virtual ICollection<EmployeeBankAccount> BankAccounts { get; set; }
            = new List<EmployeeBankAccount>();

        public virtual ICollection<EmployeeDocument> Documents { get; set; }
            = new List<EmployeeDocument>();

        // DANH SÁCH HỢP ĐỒNG LAO ĐỘNG
        public virtual ICollection<EmployeeContract> Contracts
        { get; set; } = new List<EmployeeContract>();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (DateOfBirth.HasValue)
            {
                if (DateOfBirth.Value.Date > DateTime.Today)
                {
                    yield return new ValidationResult(
                        "Ngày sinh không được lớn hơn ngày hiện tại.",
                        new[] { nameof(DateOfBirth) });
                }

                if (DateOfBirth.Value.Year < 1900)
                {
                    yield return new ValidationResult(
                        "Ngày sinh không hợp lệ.",
                        new[] { nameof(DateOfBirth) });
                }
            }
        }
    }
}
