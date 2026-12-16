using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace NhatTanHRM.Models;

public sealed class EmployeeSocialInsurance
{
    [Key] public int EmployeeSocialInsuranceId { get; set; }
    public int EmployeeId { get; set; }
    [ForeignKey(nameof(EmployeeId)), ValidateNever] public Employee Employee { get; set; } = null!;
    [StringLength(30), RegularExpression(@"^[0-9A-Za-z-]*$", ErrorMessage = "Mã bảo hiểm chỉ được chứa chữ, số và dấu gạch ngang.")] public string? SocialInsuranceNumber { get; set; }
    [StringLength(30), RegularExpression(@"^[0-9A-Za-z-]*$", ErrorMessage = "Mã bảo hiểm chỉ được chứa chữ, số và dấu gạch ngang.")] public string? HealthInsuranceNumber { get; set; }
    public DateTime? ParticipationDate { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal? InsuranceSalary { get; set; }
    [StringLength(20)] public string? HospitalCode { get; set; }
    [StringLength(500)] public string? Note { get; set; }
}
