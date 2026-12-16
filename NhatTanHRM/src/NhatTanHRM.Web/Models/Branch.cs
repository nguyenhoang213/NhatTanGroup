using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public enum BranchWorkScope : byte { Department = 1, Branch = 2 }
    public class Branch
    {
        [Key]
        public int BranchId { get; set; }

        [Required]
        [StringLength(20)]
        public string BranchCode { get; set; } = string.Empty;
        [Required]
        [StringLength(100)]
        public string BranchName { get; set; } = string.Empty;
        [Display(Name = "Số thứ tự")]
        [Range(1, int.MaxValue, ErrorMessage = "Số thứ tự phải là số nguyên lớn hơn 0.")]
        public int SortOrder { get; set; }
        public string? Address { get; set; }
        public string? PhoneNumber { get; set; }
        public bool isActive { get; set; } = true;
        public BranchWorkScope WorkScope { get; set; } = BranchWorkScope.Branch;
        public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();
    }
}
