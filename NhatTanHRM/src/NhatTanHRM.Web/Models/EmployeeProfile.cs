
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models
{
    public class EmployeeProfile : IValidatableObject
    {
        [Key]
        public int EmployeeProfileID { get; set; }

        [Required]
        public int EmployeeID { get; set; }

        // CCCD / CMND
        [RegularExpression(@"^(?:\d{9}|\d{12})$",
            ErrorMessage = "CCCD/CMND phải gồm đúng 9 hoặc 12 chữ số.")]
        public string? IdentityNumber { get; set; }

        // Ngày cấp
        public DateTime? IdentityIssueDate { get; set; }

        // Nơi cấp
        [StringLength(100)]
        public string? IdentityIssuePlace { get; set; }

        // Thông tin nhân thân
        [StringLength(50)]
        public string? Nationality { get; set; }

        [StringLength(50)]
        public string? Ethnicity { get; set; }

        [StringLength(50)]
        public string? Religion { get; set; }

        [StringLength(30)]
        public string? MaritalStatus { get; set; }

        // Địa chỉ thường trú
        [StringLength(10)]
        public string? PermanentProvinceCode { get; set; }

        [StringLength(10)]
        public string? PermanentWardCode { get; set; }

        [StringLength(255)]
        public string? PermanentAddressDetail { get; set; }

        // Địa chỉ tạm trú
        [StringLength(10)]
        public string? TemporaryProvinceCode { get; set; }

        [StringLength(10)]
        public string? TemporaryWardCode { get; set; }

        [StringLength(255)]
        public string? TemporaryAddressDetail { get; set; }

        // Ảnh đại diện
        [StringLength(255)]
        public string? AvatarPath { get; set; }

        [ForeignKey(nameof(EmployeeID))]
        [ValidateNever]
        public virtual Employee Employee { get; set; } = null!;

        [ValidateNever] public string? PermanentAddressSnapshot { get; set; }
        [ValidateNever] public string? TemporaryAddressSnapshot { get; set; }
        [Timestamp, ValidateNever] public byte[] AddressRowVersion { get; set; } = [];
        [NotMapped] public AddressInput PermanentAddressInput { get; set; } = new();
        [NotMapped] public AddressInput TemporaryAddressInput { get; set; } = new();
        [NotMapped] public string PermanentFullAddress => AdministrativeAddressSnapshot.Read(PermanentAddressSnapshot)?.FullAddress ?? PermanentAddressDetail ?? "";
        [NotMapped] public string TemporaryFullAddress => AdministrativeAddressSnapshot.Read(TemporaryAddressSnapshot)?.FullAddress ?? TemporaryAddressDetail ?? "";

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (IdentityIssueDate.HasValue)
            {
                if (IdentityIssueDate.Value.Year < 1900 ||
                    IdentityIssueDate.Value.Date > DateTime.Today)
                {
                    yield return new ValidationResult(
                        "Ngày cấp CCCD/CMND phải từ năm 1900 đến ngày hiện tại.",
                        new[] { nameof(IdentityIssueDate) });
                }
            }
        }
    }
}
