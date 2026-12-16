
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using NhatTanHRM.Models;

namespace NhatTanHRM.Models.ViewModels
{
    public class EmployeeContractViewModel
    {
        // THÔNG TIN HỢP ĐỒNG
        public EmployeeContract Contract { get; set; } = new();

        // FILE HỢP ĐỒNG
        public IFormFile? ContractFile { get; set; }

        // DANH SÁCH NHÂN VIÊN
        public List<SelectListItem> Employees { get; set; }
            = new();

        // DANH SÁCH LOẠI HỢP ĐỒNG
        public List<SelectListItem> ContractTypes { get; set; }
            = new();
    }
}
