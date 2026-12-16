using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using NhatTanWebsite.Domain;

namespace NhatTanWebsite.Data;

public sealed class WebsiteDbContext(DbContextOptions<WebsiteDbContext> options, NhatTanWebsite.Services.PublicContentCache? cache = null) : IdentityDbContext<WebsiteUser>(options)
{
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken=default)
    {
        var changed=ChangeTracker.Entries<ContentItem>().Any(x=>x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted);
        var count=await base.SaveChangesAsync(cancellationToken);if(changed)cache?.Invalidate();return count;
    }
    public DbSet<ContentItem> Contents => Set<ContentItem>();
    public DbSet<ContentRevision> Revisions => Set<ContentRevision>();
    public DbSet<MediaAsset> Media => Set<MediaAsset>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<ActivityLog> Activity => Set<ActivityLog>();
    public DbSet<RedirectRule> Redirects => Set<RedirectRule>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<ContentItem>().HasIndex(x => new { x.Module, x.Language, x.Slug }).IsUnique();
        builder.Entity<ContentItem>().HasIndex(x => new { x.Module, x.Language, x.DraftSlug }).IsUnique();
        builder.Entity<ContentItem>().HasIndex(x => new { x.TranslationKey, x.Language }).IsUnique();
        builder.Entity<ContentItem>().HasIndex(x => new { x.Module, x.Language, x.PublishAt });
        builder.Entity<ContentRevision>().HasOne(x => x.ContentItem).WithMany().HasForeignKey(x => x.ContentItemId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<RedirectRule>().HasIndex(x => x.Source).IsUnique();
        builder.Entity<Submission>().HasIndex(x => new { x.Kind, x.CreatedAt });
    }
}
public static class WebsiteConnection
{
    public static string Validate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("Cấu hình ConnectionStrings:Website bằng user-secrets hoặc biến môi trường. Chỉ cho phép WEBSITE_DB.");
        var parsed = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(value);
        if (!string.Equals(parsed.InitialCatalog, "WEBSITE_DB", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("NhatTanWebsite chỉ được kết nối WEBSITE_DB.");
        if(!string.IsNullOrEmpty(parsed.AttachDBFilename)||parsed.UserInstance)throw new InvalidOperationException("Không cho phép attach tệp database hoặc UserInstance.");
        return value;
    }
}
public sealed class WebsiteDesignFactory : IDesignTimeDbContextFactory<WebsiteDbContext>
{
    public WebsiteDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<WebsiteDbContext>()
        .UseSqlServer(WebsiteConnection.Validate(Environment.GetEnvironmentVariable("ConnectionStrings__Website") ?? "Server=localhost;Database=WEBSITE_DB;Integrated Security=true;TrustServerCertificate=true")).Options);
}
