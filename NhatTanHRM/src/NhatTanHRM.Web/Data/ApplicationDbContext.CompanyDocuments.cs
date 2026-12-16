using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<CompanyDocumentFolder> CompanyDocumentFolders => Set<CompanyDocumentFolder>();
    public DbSet<CompanyDocument> CompanyDocuments => Set<CompanyDocument>();
    public DbSet<CompanyDocumentVersion> CompanyDocumentVersions => Set<CompanyDocumentVersion>();
    private static void ConfigureCompanyDocuments(ModelBuilder builder)
    {
        builder.Entity<CompanyDocumentFolder>(e =>
        {
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.BranchId, x.DepartmentId, x.IsArchived });
            e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OwnerEmployee).WithMany().HasForeignKey(x => x.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CompanyDocument>(e =>
        {
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.FolderId, x.IsArchived, x.UpdatedAt });
            e.HasOne(x => x.Folder).WithMany(x => x.Documents).HasForeignKey(x => x.FolderId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CompanyDocumentVersion>(e =>
        {
            e.HasIndex(x => new { x.DocumentId, x.Number }).IsUnique();
            e.HasIndex(x => x.StoredName).IsUnique();
            e.HasOne(x => x.Document).WithMany(x => x.Versions).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
