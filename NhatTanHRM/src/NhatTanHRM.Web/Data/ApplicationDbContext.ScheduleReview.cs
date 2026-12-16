using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<ScheduleReview> ScheduleReviews => Set<ScheduleReview>();
    public DbSet<ScheduleReviewItem> ScheduleReviewItems => Set<ScheduleReviewItem>();

    private static void ConfigureScheduleReviews(ModelBuilder builder)
    {
        builder.Entity<ScheduleReview>(e =>
        {
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.BranchId).IsUnique().HasFilter("[Status] IN (1, 2, 3)");
            e.Property(x => x.RowVersion).IsRowVersion();
        });
        builder.Entity<ScheduleReviewItem>(e =>
        {
            e.HasOne(x => x.Review).WithMany(x => x.Items).HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ReviewId, x.OriginalScheduleId }).IsUnique().HasFilter("[OriginalScheduleId] IS NOT NULL");
        });
    }
}
