
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models
{
    public class EmployeeContract
    {
        [Key]
        public int ContractID { get; set; }

        // MÃ HỢP ĐỒNG
        [Required]
        [StringLength(50)]
        public string ContractCode { get; set; } = string.Empty;

        // NHÂN VIÊN
        [Required]
        public int EmployeeID { get; set; }

        [ValidateNever]
        public virtual Employee Employee { get; set; } = null!;

        // LOẠI HỢP ĐỒNG
        [Required]
        public int ContractTypeID { get; set; }

        [ValidateNever]
        public virtual ContractType ContractType { get; set; } = null!;

        // THỜI GIAN HỢP ĐỒNG
        public DateTime? SignedDate { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        // MỨC LƯƠNG THỎA THUẬN
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue)]
        public decimal BasicSalary { get; set; }

        // NGƯỜI ĐẠI DIỆN KÝ HỢP ĐỒNG
        [StringLength(100)]
        public string? SignedBy { get; set; }

        // TRẠNG THÁI HỢP ĐỒNG
        public ContractStatus Status { get; set; }
            = ContractStatus.Draft;

        // FILE HỢP ĐỒNG
        [StringLength(500)]
        public string? FilePath { get; set; }

        // THÔNG TIN CHẤM DỨT
        public DateTime? TerminationDate { get; set; }

        [StringLength(1000)]
        public string? TerminationReason { get; set; }

        // GHI CHÚ
        [StringLength(1000)]
        public string? Note { get; set; }

        // THỜI GIAN TẠO VÀ CẬP NHẬT
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }

        public bool CanTerminate(DateTime today)
        {
            return Status == ContractStatus.Active &&
                   StartDate.Date <= today.Date &&
                   (EndDate == null || EndDate.Value.Date >= today.Date);
        }

        public bool CanRenew(DateTime today)
        {
            return Status is ContractStatus.Active or ContractStatus.Expired &&
                   StartDate.Date <= today.Date &&
                   EndDate.HasValue &&
                   EndDate.Value.Date < DateTime.MaxValue.Date;
        }
    }

    public static class ContractStatusExtensions
    {
        public static string GetLabel(this ContractStatus status) => status switch
        {
            ContractStatus.Draft => "Bản nháp",
            ContractStatus.Pending => "Chờ hiệu lực",
            ContractStatus.Active => "Đang hiệu lực",
            ContractStatus.Expired => "Đã hết hạn",
            ContractStatus.Terminated => "Đã chấm dứt",
            ContractStatus.Cancelled => "Đã hủy",
            _ => "Không xác định"
        };
    }

    public enum ContractStatus
    {
        Draft = 0,
        Pending = 1,
        Active = 2,
        Expired = 3,
        Terminated = 4,
        Cancelled = 5
    }
}
