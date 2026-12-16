
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models
{
    public class EmployeeChangeRequest
    {
        [Key]
        public int RequestID { get; set; }

        // Nhân viên gửi yêu cầu
        [Required]
        public int EmployeeID { get; set; }

        // Thời điểm gửi yêu cầu
        public DateTime RequestDate { get; set; } = DateTime.Now;

        // Pending, Approved, Rejected
        [Required]
        [StringLength(20)]
        public string Status { get; set; } = "Pending";

        // ID tài khoản Admin xử lý
        public string? ReviewedByUserId { get; set; }

        // Thời điểm xét duyệt
        public DateTime? ReviewDate { get; set; }

        // Ghi chú hoặc lý do từ chối
        [StringLength(1000)]
        public string? ReviewNote { get; set; }

        [ValidateNever]
        public virtual Employee Employee { get; set; } = null!;

        [ValidateNever]
        public virtual ICollection<EmployeeChangeRequestDetail> Details { get; set; }
            = new List<EmployeeChangeRequestDetail>();
    }
}
