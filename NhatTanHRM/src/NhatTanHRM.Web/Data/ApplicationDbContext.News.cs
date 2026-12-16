using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<NewsArticle> NewsArticles => Set<NewsArticle>();
    public DbSet<NewsRecipient> NewsRecipients => Set<NewsRecipient>();
    public DbSet<NewsAttachment> NewsAttachments => Set<NewsAttachment>();
    private static void ConfigureNews(ModelBuilder builder)
    {
        builder.Entity<NewsArticle>().Property(x => x.RowVersion).IsRowVersion();
        builder.Entity<NewsArticle>().HasIndex(x => new { x.Status, x.PublishedAt });
        builder.Entity<NewsRecipient>(e =>
        {
            e.HasKey(x => new { x.ArticleId, x.EmployeeId });
            e.HasOne(x => x.Article).WithMany(x => x.Recipients).HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<NewsAttachment>().HasOne(x => x.Article).WithMany(x => x.Attachments).HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Cascade);
    }
}
