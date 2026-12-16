using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace NhatTanHRM.Models.ViewModels
{
    public class TerminateContractViewModel
    {
        [BindNever]
        public EmployeeContract? Contract { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập ngày chấm dứt.")]
        [DataType(DataType.Date)]
        public DateTime? TerminationDate { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập lý do chấm dứt.")]
        [StringLength(1000, ErrorMessage = "Lý do chấm dứt tối đa 1.000 ký tự.")]
        public string? TerminationReason { get; set; }
    }
}
