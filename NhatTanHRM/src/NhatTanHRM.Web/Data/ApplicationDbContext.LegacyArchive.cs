using Microsoft.EntityFrameworkCore;
namespace NhatTanHRM.Data;

// Retention data only. No authorization decision reads these rows.
public sealed class AuthorizationLegacyArchive
{
    public string SourceTable { get; set; } = "";
    public long RowCount { get; set; }
    public string PayloadJson { get; set; } = "";
    public byte[] PayloadSha256 { get; set; } = [];
    public DateTime CapturedAtUtc { get; set; }
}
public partial class ApplicationDbContext
{
    public DbSet<AuthorizationLegacyArchive> AuthV2LegacyArchives => Set<AuthorizationLegacyArchive>();
    private static void ConfigureLegacyArchive(ModelBuilder builder)
    {
        builder.Entity<AuthorizationLegacyArchive>(b => {
            b.ToTable("AuthV2LegacyArchives", t => t.UseSqlOutputClause(false));
            b.HasKey(a => a.SourceTable); b.Property(a => a.SourceTable).HasMaxLength(100);
            b.Property(a => a.PayloadJson).IsRequired(); b.Property(a => a.PayloadSha256).HasMaxLength(32).IsRequired();
        });
        builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>()
            .HasIndex(r => r.UserId).IsUnique().HasDatabaseName("UX_AuthV2_OneRole");
    }
}
