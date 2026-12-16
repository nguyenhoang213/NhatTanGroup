using System.ComponentModel.DataAnnotations;

namespace NhatTanHRM.Models;

public sealed class PayrollPayslip
{
    public long Id { get; set; }
    public long ResultId { get; set; }
    public PayrollEmployeeResult Result { get; set; } = null!;
    public DateTimeOffset ReleasedAt { get; set; }
    [MaxLength(450)] public string ReleasedBy { get; set; } = "";
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public bool IsSuperseded { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
public enum PayrollPaymentMethod { Cash, BankTransfer }
public enum PayrollPaymentStatus { Recorded, Failed, NeedsReconciliation }
public sealed class PayrollPayment
{
    public long Id { get; set; }
    public long? ReconcilesPaymentId { get; set; }
    public PayrollPayment? ReconcilesPayment { get; set; }
    public long ResultId { get; set; }
    public PayrollEmployeeResult Result { get; set; } = null!;
    public Guid RequestId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaidOn { get; set; }
    public PayrollPaymentMethod Method { get; set; }
    public PayrollPaymentStatus Status { get; set; }
    [MaxLength(100)] public string? TransactionCode { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(100)] public string? ReceiptFileName { get; set; }
    [MaxLength(255)] public string? ReceiptOriginalName { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
public sealed class PayrollPayslipInquiry
{
    public long Id { get; set; }
    public long PayslipId { get; set; }
    public PayrollPayslip Payslip { get; set; } = null!;
    public Guid RequestId { get; set; }
    [MaxLength(2000)] public string Question { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    [MaxLength(450)] public string CreatedBy { get; set; } = "";
    [MaxLength(2000)] public string? Response { get; set; }
    [MaxLength(450)] public string? RespondedBy { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }
    [Timestamp] public byte[] RowVersion { get; set; } = [];
}
