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
    public DbSet<DocumentChange> DocumentChanges => Set<DocumentChange>();
    public DbSet<DocumentLine> Lines => Set<DocumentLine>();
    public DbSet<CardRange> Ranges => Set<CardRange>();
    public DbSet<Movement> Movements => Set<Movement>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Audit> Audits => Set<Audit>();
    public DbSet<CompanySetting> Settings => Set<CompanySetting>();
    public DbSet<ElectronicPartner> ElectronicPartners => Set<ElectronicPartner>();
    public DbSet<ElectronicProduct> ElectronicProducts => Set<ElectronicProduct>();
    public DbSet<ElectronicRate> ElectronicRates => Set<ElectronicRate>();
    public DbSet<ElectronicTrade> ElectronicTrades => Set<ElectronicTrade>();
    public DbSet<ElectronicFund> ElectronicFunds => Set<ElectronicFund>();
    public DbSet<ElectronicAllocation> ElectronicAllocations => Set<ElectronicAllocation>();
    public DbSet<ElectronicDocument> ElectronicDocuments => Set<ElectronicDocument>();
    public DbSet<ElectronicDocumentChange> ElectronicDocumentChanges => Set<ElectronicDocumentChange>();
    public DbSet<ElectronicReturn> ElectronicReturns => Set<ElectronicReturn>();
    public DbSet<ElectronicAllocationReturn> ElectronicAllocationReturns => Set<ElectronicAllocationReturn>();
    public DbSet<CommissionPolicy> CommissionPolicies => Set<CommissionPolicy>();
    public DbSet<CommissionSettlement> CommissionSettlements => Set<CommissionSettlement>();
    public DbSet<CommissionAdjustment> CommissionAdjustments => Set<CommissionAdjustment>();
    public DbSet<CommissionPayment> CommissionPayments => Set<CommissionPayment>();

    public IQueryable<CardRange> OverlappingRanges(int carrier, int width, string start, string end) =>
        Ranges.Where(x => x.CarrierId == carrier && x.Width == width &&
            x.Start.CompareTo(end) <= 0 && x.End.CompareTo(start) >= 0);

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Movement>().HasQueryFilter(x => !x.Superseded);
        b.Entity<DocumentLine>().HasQueryFilter(x => !x.Superseded);
        b.Entity<ElectronicTrade>().HasQueryFilter(x => !x.Superseded);
        b.Entity<ElectronicAllocation>().HasQueryFilter(x => !x.Purchase.Superseded && !x.Sale.Superseded);
        b.Entity<ElectronicReturn>().HasQueryFilter(x => !x.Original.Superseded);
        b.Entity<ElectronicAllocationReturn>().HasQueryFilter(x => !x.Allocation.Purchase.Superseded && !x.Allocation.Sale.Superseded && !x.Return.Original.Superseded);
        b.Entity<DocumentChange>().HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<DocumentChange>().HasIndex(x => new { x.CompanyId, x.DocumentId, x.At });
        b.Entity<Partner>().Property(x => x.CardScope).HasDefaultValue(PartnerCardScope.Both).HasSentinel(PartnerCardScope.Both);
        b.Entity<Product>().Property(x => x.Active).HasDefaultValue(true).HasSentinel(true);
        b.Entity<Product>().HasOne<Company>().WithMany().HasForeignKey(x => x.ScopeCompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicProduct>().HasOne<Company>().WithMany().HasForeignKey(x => x.ScopeCompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicProduct>().Property(x => x.CatalogKey).HasDefaultValueSql("NEWID()");
        b.Entity<ElectronicProduct>().Property(x => x.TrackStock).HasDefaultValue(true).HasSentinel(true);
        b.Entity<ElectronicProduct>().HasIndex(x => new { x.CompanyId, x.CatalogKey }).IsUnique();
        b.Entity<ElectronicProduct>().HasIndex(x => new { x.CompanyId, x.Code }).IsUnique().HasFilter("[Code] IS NOT NULL");
        b.Entity<CommissionPolicy>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionPolicy>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionPolicy>().HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionPolicy>().HasOne(x => x.Carrier).WithMany().HasForeignKey(x => x.CarrierId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionPolicy>().HasIndex(x => new { x.CompanyId, x.From, x.To });
        b.Entity<CommissionSettlement>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionSettlement>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionSettlement>().HasIndex(x => new { x.CompanyId, x.CustomerId, x.From, x.To }).IsUnique();
        b.Entity<CommissionSettlement>().HasIndex(x => new { x.CompanyId, x.RequestKey }).IsUnique();
        b.Entity<CommissionAdjustment>().HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionAdjustment>().HasOne(x => x.SourceSettlement).WithMany().HasForeignKey(x => x.SourceSettlementId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionAdjustment>().HasOne(x => x.AppliedSettlement).WithMany().HasForeignKey(x => x.AppliedSettlementId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionAdjustment>().HasIndex(x => new { x.CompanyId, x.RequestKey }).IsUnique();
        b.Entity<CommissionPayment>().HasOne(x => x.Settlement).WithMany().HasForeignKey(x => x.SettlementId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionPayment>().HasOne(x => x.Fund).WithMany().HasForeignKey(x => x.FundId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<CommissionPayment>().HasIndex(x => new { x.CompanyId, x.RequestKey }).IsUnique();
        b.Entity<ElectronicProduct>().Ignore(x => x.Label);
        b.Entity<ElectronicTrade>().Property(x => x.Posted).HasDefaultValue(true).HasSentinel(true);
        b.Entity<ElectronicTrade>().Property(x => x.CostKnown).HasDefaultValue(true).HasSentinel(true);
        b.Entity<ElectronicRate>().Property(x => x.Active).HasDefaultValue(true).HasSentinel(true);
        b.Entity<ElectronicPartner>().HasOne(x => x.SharedPartner).WithMany().HasForeignKey(x => x.SharedPartnerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicPartner>().HasIndex(x => new { x.CompanyId, x.SharedPartnerId }).IsUnique().HasFilter("[SharedPartnerId] IS NOT NULL");
        b.Entity<ElectronicProduct>().HasOne(x => x.Network).WithMany().HasForeignKey(x => x.CarrierId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicDocument>().HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicDocument>().HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicDocument>().HasIndex(x => new { x.CompanyId, x.Number }).IsUnique();
        b.Entity<ElectronicDocument>().HasIndex(x => new { x.CompanyId, x.RequestKey }).IsUnique();
        b.Entity<ElectronicDocument>().HasIndex(x => new { x.CompanyId, x.DirectGroupKey, x.Outgoing }).IsUnique().HasFilter("[DirectGroupKey] IS NOT NULL");
        b.Entity<CommissionPolicy>().Property(x => x.ProductIdsJson).HasDefaultValue("[]");
        b.Entity<ElectronicDocument>().HasIndex(x => new { x.CompanyId, x.Outgoing, x.Date });
        b.Entity<ElectronicDocumentChange>().HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicDocumentChange>().HasIndex(x => new { x.CompanyId, x.DocumentId, x.At });
        b.Entity<ElectronicTrade>().HasOne(x => x.Document).WithMany(x => x.Lines).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicPartner>().HasIndex(x => new { x.CompanyId, x.Code }).IsUnique();
        b.Entity<ElectronicProduct>().HasIndex(x => new { x.CompanyId, x.Carrier, x.Kind, x.Face }).IsUnique();
        b.Entity<ElectronicRate>().HasIndex(x => new { x.CompanyId, x.PartnerId, x.ProductId, x.Outgoing, x.EffectiveFrom }).IsUnique();
        b.Entity<ElectronicTrade>().HasIndex(x => new { x.CompanyId, x.Date });
        b.Entity<ElectronicTrade>().HasIndex(x => new { x.CompanyId, x.RequestKey }).IsUnique();
        b.Entity<ElectronicFund>().HasIndex(x => new { x.CompanyId, x.Date });
        b.Entity<ElectronicFund>().HasIndex(x => new { x.CompanyId, x.RequestKey }).IsUnique();
        b.Entity<ElectronicFund>().HasIndex(x => new { x.CompanyId, x.PartnerId, x.Outgoing, x.Kind })
            .IsUnique().HasFilter("[Kind] = 1 AND [Voided] = 0");
        b.Entity<ElectronicPartner>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicProduct>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicRate>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicRate>().HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicRate>().HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicTrade>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicTrade>().HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicTrade>().HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicAllocation>().HasOne(x => x.Purchase).WithMany().HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicAllocation>().HasOne(x => x.Sale).WithMany().HasForeignKey(x => x.SaleId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicAllocation>().HasIndex(x => new { x.PurchaseId, x.SaleId }).IsUnique();
        b.Entity<ElectronicReturn>().HasOne(x => x.Original).WithMany().HasForeignKey(x => x.OriginalId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicReturn>().HasIndex(x => new { x.CompanyId, x.RequestKey }).IsUnique();
        b.Entity<ElectronicAllocationReturn>().HasOne(x => x.Allocation).WithMany().HasForeignKey(x => x.AllocationId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicAllocationReturn>().HasOne(x => x.Return).WithMany().HasForeignKey(x => x.ReturnId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicFund>().HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<ElectronicFund>().HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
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
        b.Entity<Discount>().Property(x => x.Rate).HasPrecision(28, 6);
        b.Entity<Discount>().Property(x => x.BaseRate).HasPrecision(28, 6);
        b.Entity<DocumentLine>().Property(x => x.CompensationRate).HasPrecision(28, 6);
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

