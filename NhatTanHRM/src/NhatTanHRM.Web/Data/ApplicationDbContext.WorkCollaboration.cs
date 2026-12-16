using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
namespace NhatTanHRM.Data;
public partial class ApplicationDbContext
{
    public DbSet<WorkNotificationPreference> WorkNotificationPreferences=>Set<WorkNotificationPreference>();
    public DbSet<WorkWorkspaceDocument> WorkWorkspaceDocuments=>Set<WorkWorkspaceDocument>();
    public DbSet<WorkReminderCursor> WorkReminderCursors=>Set<WorkReminderCursor>();
    public DbSet<WorkPreferenceAudit> WorkPreferenceAudits=>Set<WorkPreferenceAudit>();
    private static void ConfigureWorkCollaboration(ModelBuilder b)
    {
        b.Entity<WorkNotificationPreference>(e=>{
            e.HasKey(p=>new{p.UserId,p.Kind}).IsClustered(false);e.Property(p=>p.RowVersion).IsRowVersion();
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(p=>p.UserId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable("WorkNotificationPreferences",t=>t.HasCheckConstraint("CK_WorkNoticePreference_Values","[Kind] BETWEEN 1 AND 6 AND [Mode] BETWEEN 0 AND 2 AND [LeadMinutes] BETWEEN 1 AND 10080"));
        });
        b.Entity<WorkWorkspaceDocument>(e=>{
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(d=>d.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(d=>d.UploadedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(d=>d.StoredName).IsUnique();e.HasIndex(d=>new{d.WorkspaceId,d.IsArchived,d.Id});e.Property(d=>d.RowVersion).IsRowVersion();
            e.ToTable("WorkWorkspaceDocuments",t=>t.HasCheckConstraint("CK_WorkWorkspaceDocument_Size","[Size] BETWEEN 1 AND 10485760"));
        });
        b.Entity<WorkReminderCursor>(e=>{e.Property(c=>c.Id).ValueGeneratedNever();e.Property(c=>c.RowVersion).IsRowVersion();e.ToTable("WorkReminderCursors",t=>t.HasCheckConstraint("CK_WorkReminderCursor_Singleton","[Id]=1 AND [LastTaskId]>=0"));});
        b.Entity<WorkPreferenceAudit>().HasOne<ApplicationUser>().WithMany().HasForeignKey(a=>a.UserId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<WorkPreferenceAudit>().HasIndex(a=>new{a.UserId,a.CreatedAtUtc});
    }
}
