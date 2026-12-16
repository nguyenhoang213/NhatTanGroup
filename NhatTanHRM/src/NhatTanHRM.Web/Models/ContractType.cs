using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class ContractType
    {
        [Key]
        public int ContractTypeID { get; set; }

        [Required]
        [StringLength(20)]
        public string ContractTypeCode { get; set; }
            = string.Empty;

        [Required]
        [StringLength(100)]
        public string ContractTypeName { get; set; }
            = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        public bool isActive { get; set; } = true;

        public virtual ICollection<EmployeeContract> Contracts
        { get; set; } = new List<EmployeeContract>();
    }
}
