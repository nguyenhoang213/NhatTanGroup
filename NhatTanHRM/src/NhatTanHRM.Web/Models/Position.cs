using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class Position
    {
        [Key]
        public int PositionId { get; set; }
        [Required]
        [StringLength(20)]
        public string PositionCode { get; set; } = string.Empty;
        [Required]
        [StringLength(100)]
        public string PositionName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool isActive { get; set; } = true;
        public bool CanApproveAllDepartments { get; set; }
        public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();
    }
}
