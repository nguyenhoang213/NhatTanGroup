using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NhatTanAccounting.Models;

namespace NhatTanAccounting.Data;
public class AccountingDbContext(DbContextOptions<AccountingDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Company> Companies => Set<Company>(); public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<AccountingPeriod> Periods => Set<AccountingPeriod>(); public DbSet<Account> Accounts => Set<Account>();
    public DbSet<CatalogItem> Catalog => Set<CatalogItem>(); public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentLine> DocumentLines => Set<DocumentLine>(); public DbSet<LedgerEntry> Ledger => Set<LedgerEntry>();
    public DbSet<StockMovement> Stock => Set<StockMovement>(); public DbSet<AccessGrant> Grants => Set<AccessGrant>();
    public DbSet<AuditLog> Audit => Set<AuditLog>(); public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<Asset> Assets => Set<Asset>(); public DbSet<AssetAllocation> Allocations => Set<AssetAllocation>();
    public DbSet<BankStatement> Statements => Set<BankStatement>(); public DbSet<IntegrationConfig> IntegrationConfigs => Set<IntegrationConfig>();
    public DbSet<IntegrationMapping> Mappings => Set<IntegrationMapping>(); public DbSet<SyncReceipt> Receipts => Set<SyncReceipt>();
    public DbSet<SyncLog> SyncLogs => Set<SyncLog>(); public DbSet<DefaultPosting> Defaults => Set<DefaultPosting>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public Task<int> LockCompany(int company) => Database.IsSqlServer()
        ? Database.ExecuteSqlInterpolatedAsync($"SELECT [Id] FROM [Companies] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={company}")
        : Task.FromResult(0); // Offline tests validate logic; database locking requires SQL Server acceptance.
    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken=default)
    {
        if(!Database.IsSqlServer())foreach(var e in ChangeTracker.Entries().Where(x=>x.State is EntityState.Added or EntityState.Modified))
            if(e.Metadata.FindProperty("RowVersion")!=null)e.Property("RowVersion").CurrentValue=System.Security.Cryptography.RandomNumberGenerator.GetBytes(8);
        return base.SaveChangesAsync(cancellationToken);
    }
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Document>().HasMany(x=>x.Lines).WithOne(x=>x.Document).HasForeignKey(x=>x.DocumentId);
        b.Entity<DocumentLine>().HasOne(x=>x.SettlesDocument).WithMany().HasForeignKey(x=>x.SettlesDocumentId);
        // Restrict all business relationships. Historic accounting records cannot cascade away.
        foreach (var e in b.Model.GetEntityTypes().Where(e => e.ClrType.Namespace == typeof(Company).Namespace && e.ClrType != typeof(AppUser)))
        {
            foreach (var fk in e.GetForeignKeys()) fk.DeleteBehavior = DeleteBehavior.Restrict;
            foreach (var p in e.GetProperties())
            {
                if (p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)) { p.SetPrecision(20); p.SetScale(4); }
                if (p.Name == "RowVersion") { p.IsConcurrencyToken = true; p.ValueGenerated = Database.IsSqlServer()?Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.OnAddOrUpdate:Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never; }
                if (p.ClrType == typeof(string) && p.GetMaxLength() is null && !p.IsKey() && !p.IsForeignKey()) p.SetMaxLength(p.GetContainingIndexes().Any()?100:2000);
            }
        }
        b.Entity<Company>().HasIndex(x=>x.Code).IsUnique();
        b.Entity<Branch>().HasIndex(x=>new{x.CompanyId,x.Code}).IsUnique();
        b.Entity<Account>().HasIndex(x=>new{x.CompanyId,x.Code}).IsUnique();
        b.Entity<CatalogItem>().HasIndex(x=>new{x.CompanyId,x.Kind,x.Code}).IsUnique();
        b.Entity<Document>().HasIndex(x=>new{x.CompanyId,x.Number}).IsUnique();
        b.Entity<Document>().HasIndex(x=>new{x.CompanyId,x.BranchId,x.PostingDate,x.Status});
        b.Entity<Document>().HasIndex(x=>x.ReversesId).IsUnique().HasFilter("[ReversesId] IS NOT NULL");
        b.Entity<LedgerEntry>().HasIndex(x=>new{x.DocumentLineId,x.IsDebit}).IsUnique();
        b.Entity<LedgerEntry>().HasIndex(x=>new{x.CompanyId,x.BranchId,x.Date,x.AccountId});
        b.Entity<LedgerEntry>().ToTable(t=>t.HasCheckConstraint("CK_Ledger_OneSide", "([IsDebit] = 1 AND [Debit] > 0 AND [Credit] = 0) OR ([IsDebit] = 0 AND [Credit] > 0 AND [Debit] = 0)"));
        b.Entity<DocumentLine>().ToTable(t=>t.HasCheckConstraint("CK_Line_Amount", "[Amount] > 0"));
        b.Entity<AccountingPeriod>().HasIndex(x=>new{x.CompanyId,x.Start}).IsUnique();
        b.Entity<AccountingPeriod>().ToTable(t=>t.HasCheckConstraint("CK_Period_Dates", "[Start] <= [End]"));
        b.Entity<StockMovement>().HasIndex(x=>x.DocumentLineId).IsUnique();
        b.Entity<Asset>().HasIndex(x=>new{x.CompanyId,x.Code}).IsUnique();
        b.Entity<AssetAllocation>().HasIndex(x=>new{x.AssetId,x.Month}).IsUnique();
        b.Entity<SyncReceipt>().HasIndex(x=>new{x.CompanyId,x.Provider,x.SourceReference}).IsUnique();
        b.Entity<IntegrationMapping>().HasIndex(x=>new{x.CompanyId,x.Provider,x.Kind,x.SourceCode}).IsUnique();
        b.Entity<IntegrationConfig>().HasIndex(x=>new{x.CompanyId,x.Provider}).IsUnique();
        b.Entity<BankStatement>().HasIndex(x=>new{x.CompanyId,x.BankId,x.Reference}).IsUnique();
        b.Entity<BankStatement>().HasIndex(x=>x.MatchedDocumentId).IsUnique().HasFilter("[MatchedDocumentId] IS NOT NULL");
        b.Entity<DefaultPosting>().HasIndex(x=>new{x.CompanyId,x.Operation}).IsUnique();
        foreach(var e in b.Model.GetEntityTypes().Where(e=>e.ClrType.Namespace==typeof(Company).Namespace&&e.ClrType!=typeof(AppUser)))
            foreach(var p in e.GetProperties().Where(p=>p.ClrType==typeof(string)&&!p.IsForeignKey()&&p.GetMaxLength()==2000&&p.GetContainingIndexes().Any()))p.SetMaxLength(100);
    }
}
