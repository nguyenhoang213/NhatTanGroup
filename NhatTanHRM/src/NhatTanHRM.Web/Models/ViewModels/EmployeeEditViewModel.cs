
using NhatTanHRM.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models.ViewModels
{
    public class EmployeeEditViewModel
    {
        // THÔNG TIN NHÂN VIÊN
        public Employee Employee { get; set; } = new();

        // HỒ SƠ CÁ NHÂN
        public EmployeeProfile Profile { get; set; } = new();
        public EmployeeSocialInsurance SocialInsurance { get; set; } = new();

        // ẢNH ĐẠI DIỆN
        public IFormFile? Avatar { get; set; }
        public bool RemoveAvatar { get; set; }

        // HỌC VẤN
        public List<EmployeeEducation> Educations { get; set; }
            = new();

        // NGƯỜI LIÊN HỆ KHẨN CẤP
        public List<EmployeeEmergencyContact> EmergencyContacts { get; set; }
            = new();

        // TÀI KHOẢN NGÂN HÀNG
        public List<EmployeeBankAccount> BankAccounts { get; set; }
            = new();

        // TÀI LIỆU ĐÃ TỒN TẠI
        public List<EmployeeDocument> Documents { get; set; }
            = new();

        // TÀI LIỆU MỚI MUỐN TẢI LÊN
        public List<EmployeeDocumentUploadViewModel> NewDocuments { get; set; }
            = new();

        // DANH SÁCH CHI NHÁNH
        public IEnumerable<SelectListItem> Branches { get; set; }
            = new List<SelectListItem>();

        // DANH SÁCH PHÒNG BAN
        public IEnumerable<SelectListItem> Departments { get; set; }
            = new List<SelectListItem>();

        // DANH SÁCH CHỨC VỤ
        public IEnumerable<SelectListItem> Positions { get; set; }
            = new List<SelectListItem>();

    }

    // VIEWMODEL TẢI TÀI LIỆU MỚI
    public class EmployeeDocumentUploadViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập tên tài liệu.")]
        [StringLength(100)]
        public string DocumentName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn loại tài liệu.")]
        [StringLength(50)]
        public string DocumentType { get; set; } = string.Empty;

        public IFormFile? File { get; set; }

        [StringLength(255)]
        public string? Description { get; set; }
    }
}
