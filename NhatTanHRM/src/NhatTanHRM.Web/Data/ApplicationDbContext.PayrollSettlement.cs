using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<PayrollPayslip> PayrollPayslips => Set<PayrollPayslip>();
    public DbSet<PayrollPayment> PayrollPayments => Set<PayrollPayment>();
    public DbSet<PayrollPayslipInquiry> PayrollPayslipInquiries => Set<PayrollPayslipInquiry>();
    private static void ConfigurePayrollSettlement(ModelBuilder builder)
    {
        builder.Entity<PayrollPayslip>(e=>
        {
            e.HasOne(p=>p.Result).WithMany().HasForeignKey(p=>p.ResultId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p=>p.ResultId).IsUnique();e.Property(p=>p.RowVersion).IsRowVersion();
        });
        builder.Entity<PayrollPayment>(e=>
        {
            e.HasOne(p=>p.Result).WithMany().HasForeignKey(p=>p.ResultId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p=>p.RequestId).IsUnique();e.HasIndex(p=>new{p.ResultId,p.TransactionCode}).IsUnique().HasFilter("[TransactionCode] IS NOT NULL AND [Status]=0");
            e.HasOne(p=>p.ReconcilesPayment).WithMany().HasForeignKey(p=>p.ReconcilesPaymentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p=>p.ReconcilesPaymentId).IsUnique().HasFilter("[ReconcilesPaymentId] IS NOT NULL");
            e.Property(p=>p.Amount).HasPrecision(38,18);e.Property(p=>p.RowVersion).IsRowVersion();
            e.ToTable(t=>t.HasCheckConstraint("CK_PayrollPayment_Amount","[Amount]>0 AND [Status] BETWEEN 0 AND 2 AND [Method] IN (0,1)"));
        });
        builder.Entity<PayrollPayslipInquiry>(e=>
        {
            e.HasOne(p=>p.Payslip).WithMany().HasForeignKey(p=>p.PayslipId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p=>new{p.PayslipId,p.RequestId}).IsUnique();e.Property(p=>p.RowVersion).IsRowVersion();
        });
    }
    private void ValidatePayrollPayments()
    {
        foreach(var entry in ChangeTracker.Entries<PayrollPayment>().Where(e=>e.State is EntityState.Modified or EntityState.Deleted))
        {
            if(entry.State==EntityState.Deleted || entry.Properties.Any(p=>p.IsModified && p.Metadata.Name is not (nameof(PayrollPayment.ReceiptFileName) or nameof(PayrollPayment.ReceiptOriginalName))))
                throw new InvalidOperationException("Không được sửa/xóa giao dịch lương; bảo toàn lịch sử đối soát.");
            if(entry.OriginalValues.GetValue<string?>(nameof(PayrollPayment.ReceiptFileName)) is not null)
                throw new InvalidOperationException("Không được ghi đè chứng từ thanh toán đã lưu.");
        }
    }
}
