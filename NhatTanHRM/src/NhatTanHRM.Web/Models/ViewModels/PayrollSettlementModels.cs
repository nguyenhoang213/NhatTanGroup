using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace NhatTanHRM.Models.ViewModels;

public sealed class PayrollPaymentForm
{
    public long ResultId { get; set; }
    public long? ReconcilesPaymentId { get; set; }
    public Guid RequestId { get; set; }
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public PayrollPaymentMethod Method { get; set; }
    public PayrollPaymentStatus Status { get; set; }
    [MaxLength(100)] public string? TransactionCode { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
}
public sealed class PayrollPayslipInquiryForm
{
    public long PayslipId { get; set; }
    public Guid RequestId { get; set; }
    [Required,MaxLength(2000)] public string Question { get; set; } = "";
}
public sealed class PayrollPayslipIdentityForm { public long Id { get; set; } }
public sealed class PayrollInquiryResponseForm
{
    public long Id { get; set; }
    [Required,MaxLength(2000)] public string Response { get; set; } = "";
    [Required,MaxLength(100)] public string RowVersion { get; set; } = "";
}
public sealed record PayrollPaymentRow(PayrollEmployeeResult Result,decimal Paid,IReadOnlyList<PayrollPayment> Payments)
{
    public decimal Remaining=>Result.Net-Paid;
    public string Status=>Remaining<0 || Payments.Any(p=>p.Status==PayrollPaymentStatus.NeedsReconciliation && Payments.All(n=>n.ReconcilesPaymentId!=p.Id))?"Cần đối soát":Paid>=Result.Net?"Đã thanh toán":Paid>0?"Thanh toán một phần":Payments.Any(p=>p.Status==PayrollPaymentStatus.Failed && Payments.All(n=>n.ReconcilesPaymentId!=p.Id))?"Thanh toán lỗi":"Chưa thanh toán";
}
public sealed record PayrollPaymentPage(DateOnly Month,IReadOnlyList<PayrollPaymentRow> Rows);
public sealed record PayrollMyPayslips(int Year,IReadOnlyList<PayrollPayslip> Payslips);
public sealed record PayrollPayslipDetail(PayrollPayslip Payslip,decimal Paid,IReadOnlyList<PayrollPayslipInquiry> Inquiries);
