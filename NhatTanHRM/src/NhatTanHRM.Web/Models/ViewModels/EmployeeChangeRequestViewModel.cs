
using NhatTanHRM.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Http;

namespace NhatTanHRM.Models.ViewModels
{
    public class EmployeeChangeRequestViewModel
    {
        // Thông tin nhân viên
        public Employee Employee { get; set; } = new();

        // Hồ sơ cá nhân
        public EmployeeProfile Profile { get; set; } = new();

        // Ảnh đại diện mới
        public IFormFile? Avatar { get; set; }

        // Danh sách học vấn
        public List<EmployeeEducation> Educations { get; set; } = new();

        // Danh sách người thân
        public List<EmployeeEmergencyContact> EmergencyContacts { get; set; } = new();

        // Danh sách tài khoản ngân hàng
        public List<EmployeeBankAccount> BankAccounts { get; set; } = new();

        // Tài liệu hiện có
        public List<EmployeeDocument> Documents { get; set; } = new();

        // Tài liệu nhân viên muốn bổ sung
        public List<EmployeeDocumentUploadViewModel> NewDocuments { get; set; } = new();

        // Danh sách dữ liệu cho dropdown
        public IEnumerable<SelectListItem> Branches { get; set; } = new List<SelectListItem>();

        public IEnumerable<SelectListItem> Departments { get; set; } = new List<SelectListItem>();

        public IEnumerable<SelectListItem> Positions { get; set; } = new List<SelectListItem>();



    }
}
