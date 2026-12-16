using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    private void ValidateAttendanceSnapshots()
    {
        foreach (var entry in ChangeTracker.Entries<AttendanceClosingPeriod>().Where(e => e.State == EntityState.Modified))
            if (entry.Entity.LatestVersion < entry.OriginalValues.GetValue<int>(nameof(AttendanceClosingPeriod.LatestVersion)))
                throw new InvalidOperationException("Không được lùi số phiên bản chốt công.");
        foreach (var entry in ChangeTracker.Entries<AttendanceClosingResult>().Where(e => e.State is EntityState.Modified or EntityState.Deleted))
            if (entry.OriginalValues.GetValue<long?>(nameof(AttendanceClosingResult.VersionId)).HasValue)
                throw new InvalidOperationException("Không được sửa hoặc xóa snapshot chốt công.");
    }
    public DbSet<AttendanceClosingPeriod> AttendanceClosingPeriods => Set<AttendanceClosingPeriod>();
    public DbSet<AttendanceClosingVersion> AttendanceClosingVersions => Set<AttendanceClosingVersion>();
    public DbSet<AttendanceClosingResult> AttendanceClosingResults => Set<AttendanceClosingResult>();
    public DbSet<AttendanceClosingConfirmation> AttendanceClosingConfirmations => Set<AttendanceClosingConfirmation>();
    public DbSet<AttendanceClosingRefresh> AttendanceClosingRefreshes => Set<AttendanceClosingRefresh>();
    public DbSet<AttendanceClosingSourceCursor> AttendanceClosingSourceCursors => Set<AttendanceClosingSourceCursor>();

    private static void ConfigureAttendanceClosing(ModelBuilder builder)
    {
        builder.Entity<AttendanceClosingPeriod>(e =>
        {
            e.HasIndex(x => new { x.BranchId, x.Month }).IsUnique();
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.ToTable(t => t.HasCheckConstraint("CK_AttendanceClosingPeriod_Month", "DAY([Month]) = 1"));
            e.ToTable(t => t.HasCheckConstraint("CK_AttendanceClosingPeriod_State", "[Status] BETWEEN 0 AND 6 AND [LatestVersion]>=0 AND ([OfficialVersion] IS NULL OR [OfficialVersion]<=[LatestVersion]) AND ([Status]<>5 OR [OfficialVersion]=[LatestVersion])"));
        });
        builder.Entity<AttendanceClosingVersion>(e =>
        {
            e.ToTable(t => t.UseSqlOutputClause(false));
            e.HasIndex(x => new { x.PeriodId, x.Number }).IsUnique();
            e.HasOne(x => x.Period).WithMany().HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        builder.Entity<AttendanceClosingResult>(e =>
        {
            e.ToTable(t => t.UseSqlOutputClause(false));
            e.HasIndex(x => new { x.PeriodId, x.EmployeeId }).IsUnique().HasFilter("[VersionId] IS NULL");
            e.HasIndex(x => new { x.VersionId, x.EmployeeId }).IsUnique().HasFilter("[VersionId] IS NOT NULL");
            e.HasIndex(x => new { x.PeriodId, x.VersionId });
            e.HasOne(x => x.Period).WithMany().HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Version).WithMany().HasForeignKey(x => x.VersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AttendanceClosingConfirmation>(e =>
        {
            e.HasIndex(x => new { x.PeriodId, x.EmployeeId, x.Day, x.Kind }).IsUnique();
            // One responsible branch per employee/day; transfers can split a month.
            e.HasIndex(x => new { x.EmployeeId, x.Day }).IsUnique().HasFilter("[Kind] = 1 AND [Eligible] = 1");
            e.HasOne(x => x.Period).WithMany().HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Credit).HasConversion<string>().HasMaxLength(64);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.ToTable(t => t.HasCheckConstraint("CK_AttendanceClosingConfirmation_Credit", "[Credit] IS NULL OR TRY_CONVERT(float, [Credit]) >= 0"));
        });
        builder.Entity<AttendanceClosingRefresh>(e =>
        {
            e.HasIndex(x => new { x.PeriodId, x.EmployeeId }).IsUnique().HasFilter(null);
            e.HasIndex(x => new { x.CompletedAt, x.RequestedAt });
            e.HasOne(x => x.Period).WithMany().HasForeignKey(x => x.PeriodId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        builder.Entity<AttendanceClosingSourceCursor>().Property(x => x.RowVersion).IsRowVersion();
    }
}
