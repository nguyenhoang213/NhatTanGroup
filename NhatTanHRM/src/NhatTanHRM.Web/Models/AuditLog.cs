
using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models
{
    public class AuditLog
    {
        [Key]
        public long AuditLogID { get; set; }

        // Nhân viên có dữ liệu được thay đổi
        public int? EmployeeID { get; set; }

        // Tài khoản thực hiện thao tác
        [StringLength(450)]
        public string? UserID { get; set; }

        [StringLength(150)]
        public string? UserName { get; set; }

        // Create, Update, Delete
        [Required]
        [StringLength(20)]
        public string Action { get; set; } = string.Empty;

        // Employee, EmployeeProfile, EmployeeEducation...
        [Required]
        [StringLength(100)]
        public string EntityName { get; set; } = string.Empty;

        // ID bản ghi được thay đổi
        [StringLength(100)]
        public string? EntityID { get; set; }

        // Dữ liệu trước và sau thay đổi (JSON)
        public string? OldValues { get; set; }

        public string? NewValues { get; set; }

        [StringLength(500)]
        public string? Description { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
