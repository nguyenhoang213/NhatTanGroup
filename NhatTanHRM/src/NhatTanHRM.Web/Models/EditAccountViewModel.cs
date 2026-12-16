
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class EditAccountViewModel
    {
        public string UserId { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập.")]
        [StringLength(50)]
        public string UserName { get; set; } = string.Empty;

        [EmailAddress(ErrorMessage = "Email không hợp lệ.")]
        public string? Email { get; set; }

        public int? EmployeeID { get; set; }

        public string EmployeeName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn vai trò.")]
        public string Role { get; set; } = "Employee";

        public bool IsActive { get; set; }

    }
}
