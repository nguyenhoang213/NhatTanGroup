using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models.ViewModels
{
    public class RenewContractViewModel
    {
        [BindNever]
        [ValidateNever]
        public EmployeeContract Contract { get; set; } = null!;

        [Required]
        public DateTime? PreviousEndDate { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập ngày hết hạn mới.")]
        [DataType(DataType.Date)]
        public DateTime? NewEndDate { get; set; }
    }
}
