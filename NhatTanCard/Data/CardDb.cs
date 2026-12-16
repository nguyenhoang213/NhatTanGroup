using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NhatTanCard.Models;

namespace NhatTanCard.Data;

public class CardDb(DbContextOptions<CardDb> options) : IdentityDbContext<CardUser>(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<Carrier> Carriers => Set<Carrier>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Discount> Discounts => Set<Discount>();
    public DbSet<DiscountReconciliation> DiscountReconciliations => Set<DiscountReconciliation>();
    public DbSet<Grant> Grants => Set<Grant>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentLine> Lines => Set<DocumentLine>();
    public DbSet<CardRange> Ranges => Set<CardRange>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Audit> Audits => Set<Audit>();
    public DbSet<CompanySetting> Settings => Set<CompanySetting>();

    public IQueryable<CardRange> OverlappingRanges(int carrier, int width, string start, string end) =>
        Ranges.Where(x => x.CarrierId == carrier && x.Width == width &&
            x.Start.CompareTo(end) <= 0 && x.End.CompareTo(start) >= 0);

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Carrier>().HasIndex(x => x.Name).IsUnique();
        b.Entity<Carrier>().Property(x => x.Active).HasDefaultValue(true).HasSentinel(true);
        b.Entity<Carrier>().Property(x => x.SortOrder).HasDefaultValue(100).HasSentinel(100);
        b.Entity<Carrier>().HasData(new Carrier { Id = 1, Name = "Viettel" },
            new Carrier { Id = 2, Name = "VinaPhone" }, new Carrier { Id = 3, Name = "MobiFone" },
            new Carrier { Id = 4, Name = "Vietnamobile" });
        b.Entity<Product>().HasIndex(x => new { x.CarrierId, x.Face }).IsUnique();
        b.Entity<Product>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Partner>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Discount>().HasIndex(x => new { x.CompanyId, x.Outgoing, x.ProductId, x.PartnerId }).IsUnique().HasFilter(null);
        b.Entity<Discount>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId);
        b.Entity<Discount>().HasOne<Partner>().WithMany().HasForeignKey(x => x.PartnerId);
        b.Entity<Discount>().HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId);
        b.Entity<Grant>().HasKey(x => new { x.UserId, x.CompanyId, x.Permission });
        b.Entity<Grant>().Property(x => x.Permission).HasMaxLength(40);
        b.Entity<Grant>().HasOne<CardUser>().WithMany().HasForeignKey(x => x.UserId);
        b.Entity<Grant>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId);
        b.Entity<CompanySetting>().HasKey(x => x.CompanyId);
        b.Entity<CompanySetting>().Property(x => x.CompanyId).ValueGeneratedNever();
        b.Entity<CompanySetting>().HasOne<Company>().WithOne().HasForeignKey<CompanySetting>(x => x.CompanyId);
        b.Entity<Attachment>().HasKey(x => x.DocumentId);
        b.Entity<Attachment>().Property(x => x.DocumentId).ValueGeneratedNever();
        b.Entity<Attachment>().HasOne<Document>().WithOne().HasForeignKey<Attachment>(x => x.DocumentId);
        b.Entity<Document>().HasIndex(x => new { x.CompanyId, x.Number }).IsUnique();
        b.Entity<Document>().HasIndex(x => new { x.CompanyId, x.Kind, x.Date });
        b.Entity<Document>().HasIndex(x => x.OriginalId);
        b.Entity<Document>().HasOne<Company>().WithMany().HasForeignKey(x => x.ToCompanyId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Document>().HasOne(x => x.Original).WithMany().HasForeignKey(x => x.OriginalId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Document>().HasOne<Document>().WithMany().HasForeignKey(x => x.LinkedId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<DiscountReconciliation>().HasKey(x => x.DocumentId);
        b.Entity<DiscountReconciliation>().HasOne(x => x.Document).WithOne(x => x.DiscountReconciliation)
            .HasForeignKey<DiscountReconciliation>(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<CardRange>().HasIndex(x => new { x.CarrierId, x.Width, x.Start }).IsUnique();
        b.Entity<CardRange>().HasIndex(x => new { x.OwnerId, x.ProductId, x.Received });
        b.Entity<CardRange>().HasIndex(x => x.LastMovementId);
        b.Entity<Movement>().HasIndex(x => new { x.CarrierId, x.Width, x.Start });
        b.Entity<Movement>().HasIndex(x => new { x.FromId, x.SaleSign, x.DocumentId });
        b.Entity<Movement>().HasIndex(x => new { x.ToId, x.DocumentId });
        b.Entity<Movement>().HasOne(x => x.Root).WithMany().HasForeignKey(x => x.RootId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Audit>().HasIndex(x => new { x.CompanyId, x.At });
        foreach (var entity in new[] { b.Entity<CardRange>().Metadata, b.Entity<Movement>().Metadata })
        {
            foreach (var property in new[] { "Start", "End" })
                entity.FindProperty(property)!.SetCollation("Latin1_General_100_BIN2");
        }
        foreach (var property in b.Model.GetEntityTypes().SelectMany(x => x.GetProperties()).Where(x => x.ClrType == typeof(decimal)))
        {
            property.SetPrecision(28);
            property.SetScale(6);
        }
    }
}

