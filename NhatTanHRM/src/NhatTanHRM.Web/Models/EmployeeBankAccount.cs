
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class EmployeeBankAccount
    {
        [Key]
        public int BankAccountID { get; set; }

        // Nhân viên sở hữu tài khoản
        [Required]
        public int EmployeeID { get; set; }

        // Thông tin ngân hàng
        [Required]
        [StringLength(100)]
        public string BankName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string AccountNumber { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string AccountHolder { get; set; } = string.Empty;

        [StringLength(100)]
        public string? BranchName { get; set; }

        // Tài khoản nhận lương mặc định
        public bool IsPrimary { get; set; } = false;

        // Trạng thái tài khoản
        public bool IsActive { get; set; } = true;

        [StringLength(255)]
        public string? Note { get; set; }

        // Quan hệ với Employee
        [ValidateNever]
        public virtual Employee Employee { get; set; } = null!;
    }
}
