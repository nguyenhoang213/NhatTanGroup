using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class Department
    {
        [Key]
        public int DepartmentId { get; set; }
        [Required]
        [StringLength(20)]
        public string DepartmentCode { get; set; } = string.Empty;
        [Required]
        [StringLength(100)]
        public string DepartmentName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool isActive { get; set; } = true;
        public ICollection<DepartmentRequestReviewer> RequestReviewers { get; set; } = new List<DepartmentRequestReviewer>();
        public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();
    }

    public sealed class DepartmentRequestReviewer
    {
        public int DepartmentId { get; set; }
        public Department Department { get; set; } = null!;
        public int EmployeeId { get; set; }
        public Employee Employee { get; set; } = null!;
    }
}
