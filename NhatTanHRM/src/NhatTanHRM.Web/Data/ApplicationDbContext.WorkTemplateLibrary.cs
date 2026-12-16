using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
namespace NhatTanHRM.Data;
public partial class ApplicationDbContext
{
    public DbSet<WorkLibraryTemplate> WorkLibraryTemplates => Set<WorkLibraryTemplate>();
    public DbSet<WorkLibraryVersion> WorkLibraryVersions => Set<WorkLibraryVersion>();
    public DbSet<WorkLibraryUsage> WorkLibraryUsages => Set<WorkLibraryUsage>();
    public DbSet<WorkLibraryDocument> WorkLibraryDocuments => Set<WorkLibraryDocument>();
    private static void ConfigureWorkTemplateLibrary(ModelBuilder b)
    {
        b.Entity<WorkLibraryTemplate>(e=>{
            e.Property(x=>x.RowVersion).IsRowVersion();
            e.HasIndex(x=>new{x.OwnerUserId,x.CreationKey}).IsUnique();
            e.HasIndex(x=>new{x.Kind,x.Scope,x.WorkspaceId,x.IsArchived});
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(x=>x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkLibraryVersion>(e=>{
            e.HasIndex(x=>new{x.TemplateId,x.Version}).IsUnique();
            e.HasOne(x=>x.Template).WithMany().HasForeignKey(x=>x.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkLibraryUsage>(e=>{
            e.HasIndex(x=>new{x.ActorEmployeeId,x.RequestId,x.Action}).IsUnique();
            e.HasIndex(x=>new{x.TemplateId,x.Id});
            e.HasOne<WorkLibraryTemplate>().WithMany().HasForeignKey(x=>x.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkLibraryDocument>(e=>{
            e.HasIndex(x=>x.StoredName).IsUnique();
            e.HasOne<WorkLibraryTemplate>().WithMany().HasForeignKey(x=>x.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
