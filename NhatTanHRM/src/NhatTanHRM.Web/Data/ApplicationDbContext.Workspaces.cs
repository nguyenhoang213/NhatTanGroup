using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<WorkWorkspace> WorkWorkspaces => Set<WorkWorkspace>();
    public DbSet<WorkWorkspaceMember> WorkWorkspaceMembers => Set<WorkWorkspaceMember>();
    public DbSet<WorkWorkspaceSettings> WorkWorkspaceSettings => Set<WorkWorkspaceSettings>();
    public DbSet<WorkWorkspaceHistory> WorkWorkspaceHistories => Set<WorkWorkspaceHistory>();
    public DbSet<WorkWorkspaceUserPreference> WorkWorkspaceUserPreferences => Set<WorkWorkspaceUserPreference>();

    public DbSet<WorkTaskOperationalRequest> WorkTaskOperationalRequests => Set<WorkTaskOperationalRequest>();

    private static void ConfigureWorkspaces(ModelBuilder b)
    {
        ConfigureWorkTaskMetadata(b);
        ConfigureWorkTaskReports(b);
        ConfigureWorkTemplateLibrary(b);
        ConfigureWorkTaskRepeating(b);
        ConfigureWorkCollaboration(b);
        b.Entity<WorkTaskOperationalRequest>(e=>{
            e.HasOne(r=>r.Task).WithMany().HasForeignKey(r=>r.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(r=>r.RequestedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(r=>r.DecidedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(r=>r.ProposedAssigneeEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(r=>r.OriginalAssigneeEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(r=>r.RowVersion).IsRowVersion();
            e.HasIndex(r=>r.WorkTaskId).IsUnique().HasFilter("[Status] = 0");
            e.ToTable("WorkTaskOperationalRequests",t=>{
                t.HasCheckConstraint("CK_WorkOperational_Kind","[Kind] IN (1,2,3,4)");
                t.HasCheckConstraint("CK_WorkOperational_Status","[Status] IN (0,1,2,3)");
                t.HasCheckConstraint("CK_WorkOperational_Payload","([Kind]=1 AND [ProposedDueAt] IS NOT NULL AND [ProposedAssigneeEmployeeId] IS NULL) OR ([Kind]=2 AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NOT NULL) OR ([Kind] IN (3,4) AND [ProposedDueAt] IS NULL AND [ProposedAssigneeEmployeeId] IS NULL)");
                t.HasCheckConstraint("CK_WorkOperational_Decision","([Status]=0 AND [DecidedAtUtc] IS NULL AND [DecidedByEmployeeId] IS NULL) OR ([Status] IN (1,2,3) AND [DecidedAtUtc] IS NOT NULL AND [DecidedByEmployeeId] IS NOT NULL)");
            });
        });
        b.Entity<WorkTask>().ToTable("WorkTasks",t=>t.HasCheckConstraint("CK_WorkTask_Acceptance","[AcceptanceState] IN (0,1,2,3)"));
        b.Entity<WorkTaskReview>().ToTable("WorkTaskReviews",t=>t.HasCheckConstraint("CK_WorkTaskReview_Rating","[Rating] IS NULL OR [Rating] BETWEEN 1 AND 5"));
        b.Entity<WorkWorkspace>(e => {
            e.Property(x => x.Color).HasMaxLength(7);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x => x.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.OwnerEmployeeId, x.IsArchived });
            e.HasIndex(x => new { x.CreatedByEmployeeId, x.CreationKey }).IsUnique();
            e.HasIndex(x => x.CreatedByEmployeeId);
        });
        b.Entity<WorkWorkspaceMember>(e => {
            e.HasKey(x => new { x.WorkspaceId, x.EmployeeId });
            e.ToTable("WorkWorkspaceMembers", t => t.HasCheckConstraint("CK_WorkWorkspaceMember_Role", "[Role] IN (1,2)"));
            e.HasOne(x => x.Workspace).WithMany(x => x.Members).HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.EmployeeId, x.IsActive, x.WorkspaceId });
        });
        b.Entity<WorkWorkspaceSettings>(e => {
            e.HasKey(x => x.WorkspaceId);
            e.HasOne(x => x.Workspace).WithOne(x => x.Settings).HasForeignKey<WorkWorkspaceSettings>(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkWorkspaceHistory>(e => {
            e.HasOne(x => x.Workspace).WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.WorkspaceId, x.CreatedAtUtc });
        });
        b.Entity<WorkWorkspaceUserPreference>(e => {
            e.HasKey(x => new { x.UserId, x.WorkspaceId }).IsClustered(false);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne(x => x.Workspace).WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkTask>().HasOne(x => x.Workspace).WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<WorkTask>().HasIndex(x => new { x.WorkspaceId, x.IsArchived, x.Status, x.DueAt });
        b.Entity<WorkGroup>().HasOne(x => x.Workspace).WithMany().HasForeignKey(x => x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<WorkGroup>().Property(x => x.RowVersion).IsRowVersion();
        b.Entity<WorkGroup>().HasIndex(x => new { x.WorkspaceId, x.IsArchived, x.SortOrder });
        b.Entity<WorkPersonalGroup>().Property(x => x.RowVersion).IsRowVersion();
        b.Entity<WorkUserPreference>().Property(x => x.RowVersion).IsRowVersion();
        b.Entity<WorkTask>().ToTable("WorkTasks", t => t.HasCheckConstraint("CK_WorkTask_Privacy", "[Privacy] IS NULL OR [Privacy] IN (1,2,3)"));
        b.Entity<WorkWorkspaceSettings>().ToTable("WorkWorkspaceSettings", t => t.HasCheckConstraint("CK_WorkWorkspaceSettings_Privacy", "[DefaultPrivacy] IN (1,2,3)"));
    }
}
