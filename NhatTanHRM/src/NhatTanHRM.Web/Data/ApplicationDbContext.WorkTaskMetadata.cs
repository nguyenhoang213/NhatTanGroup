using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<WorkWorkspaceStatus> WorkWorkspaceStatuses=>Set<WorkWorkspaceStatus>();
    public DbSet<WorkWorkspacePriority> WorkWorkspacePriorities=>Set<WorkWorkspacePriority>();
    public DbSet<WorkWorkspaceLabel> WorkWorkspaceLabels=>Set<WorkWorkspaceLabel>();
    public DbSet<WorkTaskLabel> WorkTaskLabels=>Set<WorkTaskLabel>();
    public DbSet<WorkCustomFieldDefinition> WorkCustomFieldDefinitions=>Set<WorkCustomFieldDefinition>();
    public DbSet<WorkCustomFieldOption> WorkCustomFieldOptions=>Set<WorkCustomFieldOption>();
    public DbSet<WorkTaskFieldValue> WorkTaskFieldValues=>Set<WorkTaskFieldValue>();
    public DbSet<WorkTaskDependency> WorkTaskDependencies=>Set<WorkTaskDependency>();
    private static void ConfigureWorkTaskMetadata(ModelBuilder b)
    {
        b.Entity<WorkWorkspaceStatus>(e=>{
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(x=>x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>new{x.WorkspaceId,x.Name}).IsUnique();
            e.ToTable("WorkWorkspaceStatuses",t=>t.HasCheckConstraint("CK_WorkWorkspaceStatus_Status","[Status] BETWEEN 0 AND 6"));
        });
        b.Entity<WorkWorkspacePriority>(e=>{
            e.HasKey(x=>new{x.WorkspaceId,x.Priority});
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(x=>x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable("WorkWorkspacePriorities",t=>t.HasCheckConstraint("CK_WorkWorkspacePriority_Priority","[Priority] BETWEEN 0 AND 3"));
        });
        b.Entity<WorkWorkspaceLabel>(e=>{
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(x=>x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>new{x.WorkspaceId,x.Name}).IsUnique();
        });
        b.Entity<WorkTaskLabel>(e=>{
            e.HasKey(x=>new{x.WorkTaskId,x.LabelId});
            e.HasOne(x=>x.Task).WithMany().HasForeignKey(x=>x.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.Label).WithMany().HasForeignKey(x=>x.LabelId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkCustomFieldDefinition>(e=>{
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(x=>x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>new{x.WorkspaceId,x.Name}).IsUnique();
            e.ToTable("WorkCustomFieldDefinitions",t=>{
                t.HasCheckConstraint("CK_WorkCustomField_Type","[Type] BETWEEN 1 AND 11");
                t.HasCheckConstraint("CK_WorkCustomField_Version","[Version] > 0");
            });
        });
        b.Entity<WorkCustomFieldOption>(e=>{
            e.HasOne(x=>x.Field).WithMany(x=>x.Options).HasForeignKey(x=>x.FieldId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>new{x.FieldId,x.Name}).IsUnique();
        });
        b.Entity<WorkTaskFieldValue>(e=>{
            e.HasKey(x=>new{x.WorkTaskId,x.FieldId});
            e.HasOne(x=>x.Task).WithMany().HasForeignKey(x=>x.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.Field).WithMany().HasForeignKey(x=>x.FieldId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x=>x.NumberValue).HasPrecision(18,4);
            e.ToTable("WorkTaskFieldValues",t=>t.HasCheckConstraint("CK_WorkTaskFieldValue_OneType","(CASE WHEN [TextValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [NumberValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [DateValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [BooleanValue] IS NULL THEN 0 ELSE 1 END + CASE WHEN [EmployeeId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [OptionIdsJson] IS NULL THEN 0 ELSE 1 END) <= 1"));
        });
        b.Entity<WorkTaskDependency>(e=>{
            e.HasKey(x=>new{x.PredecessorId,x.SuccessorId});
            e.HasOne(x=>x.Predecessor).WithMany().HasForeignKey(x=>x.PredecessorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.Successor).WithMany().HasForeignKey(x=>x.SuccessorId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable("WorkTaskDependencies",t=>t.HasCheckConstraint("CK_WorkTaskDependency_Different","[PredecessorId] <> [SuccessorId]"));
        });
        b.Entity<WorkTask>().HasOne<WorkWorkspaceStatus>().WithMany().HasForeignKey(x=>x.CustomStatusId).OnDelete(DeleteBehavior.Restrict);
    }
}
