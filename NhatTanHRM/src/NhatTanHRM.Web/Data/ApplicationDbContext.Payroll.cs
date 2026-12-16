using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<PayrollComponent> PayrollComponents => Set<PayrollComponent>();
    public DbSet<PayrollTemplate> PayrollTemplates => Set<PayrollTemplate>();
    public DbSet<PayrollTemplateVersion> PayrollTemplateVersions => Set<PayrollTemplateVersion>();
    public DbSet<PayrollTemplateComponent> PayrollTemplateComponents => Set<PayrollTemplateComponent>();
    public DbSet<EmployeeSalaryVersion> EmployeeSalaryVersions => Set<EmployeeSalaryVersion>();
    public DbSet<EmployeeSalaryParameter> EmployeeSalaryParameters => Set<EmployeeSalaryParameter>();

    private static void ConfigurePayroll(ModelBuilder builder)
    {
        builder.Entity<PayrollComponent>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique(); e.Property(x => x.RowVersion).IsRowVersion();
            e.Property(x => x.DefaultValue).HasPrecision(29, 10);
            e.ToTable(t => t.HasCheckConstraint("CK_PayrollComponent_Type", "[Group] BETWEEN 0 AND 3 AND [Source] BETWEEN 0 AND 5 AND ([RoundingDigits] IS NULL OR [RoundingDigits] BETWEEN 0 AND 12)"));
        });
        builder.Entity<PayrollTemplate>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique(); e.Property(x => x.RowVersion).IsRowVersion();
        });
        builder.Entity<PayrollTemplateVersion>(e =>
        {
            e.HasOne(x => x.Template).WithMany(x => x.Versions).HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TemplateId, x.Number }).IsUnique();
            e.Property(x => x.ExcessFactor).HasPrecision(29, 10);
            e.ToTable(t=>t.HasCheckConstraint("CK_PayrollTemplateVersion_Policies","[ShortfallPolicy] BETWEEN 0 AND 3 AND [ExcessPolicy] BETWEEN 0 AND 3 AND [TotalRoundingDigits] BETWEEN 0 AND 12 AND ([ExcessFactor] IS NULL OR [ExcessFactor]>=0)"));
        });
        builder.Entity<PayrollTemplateComponent>(e =>
        {
            e.HasOne(x => x.TemplateVersion).WithMany(x => x.Components).HasForeignKey(x => x.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Component).WithMany().HasForeignKey(x => x.ComponentId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TemplateVersionId, x.Code }).IsUnique();
            e.Property(x => x.DefaultValue).HasPrecision(29, 10);
            e.ToTable(t => t.HasCheckConstraint("CK_PayrollTemplateComponent_Type", "[Group] BETWEEN 0 AND 3 AND [Source] BETWEEN 0 AND 5 AND ([RoundingDigits] IS NULL OR [RoundingDigits] BETWEEN 0 AND 12)"));
        });
        builder.Entity<EmployeeSalaryVersion>(e =>
        {
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TemplateVersion).WithMany().HasForeignKey(x => x.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.EmployeeId, x.EffectiveFrom }).IsUnique();
            e.HasIndex(x => new { x.EmployeeId, x.EffectiveFrom, x.EffectiveUntil });
            e.HasIndex(x => new { x.EmployeeId, x.RequestId }).IsUnique();
            e.Property(x => x.MonthlySalary).HasPrecision(28, 6); e.Property(x => x.RequiredDays).HasPrecision(29, 10);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.ToTable(t => t.HasCheckConstraint("CK_EmployeeSalaryVersion_Values", "[MonthlySalary] >= 0 AND [RequiredDays] > 0 AND ([EffectiveUntil] IS NULL OR [EffectiveUntil] >= [EffectiveFrom])"));
        });
        builder.Entity<EmployeeSalaryParameter>(e =>
        {
            e.HasKey(x => new { x.SalaryVersionId, x.Code });
            e.HasOne(x => x.SalaryVersion).WithMany(x => x.Parameters).HasForeignKey(x => x.SalaryVersionId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Value).HasPrecision(29, 10);
        });
    }

    private void ValidatePayrollHistory()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            if (entry.Entity is PayrollTemplateVersion or PayrollTemplateComponent or EmployeeSalaryParameter)
                throw new InvalidOperationException("Không được sửa hoặc xóa phiên bản cấu hình lương đã lưu.");
            if (entry.Entity is EmployeeSalaryVersion)
            {
                if (entry.State == EntityState.Deleted || entry.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(EmployeeSalaryVersion.EffectiveUntil)))
                    throw new InvalidOperationException("Thay đổi lương phải tạo phiên bản mới.");
                var oldEnd = entry.OriginalValues.GetValue<DateOnly?>(nameof(EmployeeSalaryVersion.EffectiveUntil));
                var newEnd = entry.CurrentValues.GetValue<DateOnly?>(nameof(EmployeeSalaryVersion.EffectiveUntil));
                if (oldEnd.HasValue || newEnd is null || newEnd < entry.CurrentValues.GetValue<DateOnly>(nameof(EmployeeSalaryVersion.EffectiveFrom)))
                    throw new InvalidOperationException("Chỉ được đóng khoảng hiệu lực đang mở khi thêm phiên bản kế tiếp.");
            }
        }
    }
}
