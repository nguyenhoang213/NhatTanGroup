using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<PayrollBatch> PayrollBatches => Set<PayrollBatch>();
    public DbSet<PayrollBatchVersion> PayrollBatchVersions => Set<PayrollBatchVersion>();
    public DbSet<PayrollEmployeeResult> PayrollEmployeeResults => Set<PayrollEmployeeResult>();
    public DbSet<PayrollEmployeeValue> PayrollEmployeeValues => Set<PayrollEmployeeValue>();
    public DbSet<PayrollManualInput> PayrollManualInputs => Set<PayrollManualInput>();

    private void ValidatePayrollFrozen()
    {
        var changed = ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
        var versions = new HashSet<long>(); var unknownResults = new HashSet<long>();
        foreach (var entry in changed)
            switch (entry.Entity)
            {
                case PayrollEmployeeResult r: versions.Add(r.BatchVersionId); break;
                case PayrollManualInput m: versions.Add(m.BatchVersionId); break;
                case PayrollEmployeeValue v when v.Result is not null: versions.Add(v.Result.BatchVersionId); break;
                case PayrollEmployeeValue v: unknownResults.Add(v.ResultId); break;
            }
        if (unknownResults.Count > 0)
            foreach (var version in PayrollEmployeeResults.AsNoTracking().Where(r => unknownResults.Contains(r.Id)).Select(r => r.BatchVersionId).Distinct().ToArray()) versions.Add(version);
        if (versions.Count == 0) return;
        var tracked = ChangeTracker.Entries<PayrollBatchVersion>().Where(e => versions.Contains(e.Entity.Id)).ToArray();
        if (tracked.Any(e => e.Entity.FrozenAt != null)) throw new InvalidOperationException("Không được thay đổi dữ liệu snapshot lương đã gửi duyệt.");
        var known = tracked.Select(e => e.Entity.Id).ToHashSet(); var unknown = versions.Where(id => id > 0 && !known.Contains(id)).ToArray();
        if (unknown.Length > 0 && PayrollBatchVersions.AsNoTracking().Any(v => unknown.Contains(v.Id) && v.FrozenAt != null))
            throw new InvalidOperationException("Không được thay đổi dữ liệu snapshot lương đã gửi duyệt.");
    }

    private static void ConfigurePayrollBatches(ModelBuilder builder)
    {
        builder.Entity<PayrollBatch>(e =>
        {
            e.HasIndex(x => new { x.BranchId, x.Month }).IsUnique();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.ToTable(t => t.HasCheckConstraint("CK_PayrollBatch_Month", "DAY([Month])=1 AND [LatestVersion]>0 AND ([OfficialVersion] IS NULL OR [OfficialVersion]<=[LatestVersion])"));
        });
        builder.Entity<PayrollBatchVersion>(e =>
        {
            e.HasIndex(x => new { x.BatchId, x.Number }).IsUnique();
            e.HasOne(x => x.Batch).WithMany().HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AttendanceVersion).WithMany().HasForeignKey(x => x.AttendanceVersionId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.ToTable(t => t.HasCheckConstraint("CK_PayrollBatchVersion_Status", "[Status] BETWEEN 0 AND 4 AND [Number]>0"));
        });
        builder.Entity<PayrollEmployeeResult>(e =>
        {
            e.HasIndex(x => new { x.BatchVersionId, x.EmployeeId }).IsUnique();
            e.HasOne(x => x.BatchVersion).WithMany().HasForeignKey(x => x.BatchVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SalaryVersion).WithMany().HasForeignKey(x => x.SalaryVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TemplateVersion).WithMany().HasForeignKey(x => x.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.TotalIncome).HasPrecision(38, 18); e.Property(x => x.TotalDeductions).HasPrecision(38, 18); e.Property(x => x.Net).HasPrecision(38, 18);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        builder.Entity<PayrollEmployeeValue>(e =>
        {
            e.HasKey(x => new { x.ResultId, x.Code });
            e.HasOne(x => x.Result).WithMany(x => x.Values).HasForeignKey(x => x.ResultId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Value).HasPrecision(38, 18);
            e.HasIndex(x => new { x.Code, x.Group });
        });
        builder.Entity<PayrollManualInput>(e =>
        {
            e.HasKey(x => new { x.BatchVersionId, x.EmployeeId, x.Code });
            e.HasOne(x => x.BatchVersion).WithMany().HasForeignKey(x => x.BatchVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Value).HasPrecision(29, 10); e.Property(x => x.RowVersion).IsRowVersion();
            e.ToTable(t => t.HasCheckConstraint("CK_PayrollManualInput_Value", "[Value]>=0"));
        });
    }
}
