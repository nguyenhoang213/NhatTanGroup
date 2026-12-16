using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<WorkTaskTemplate> WorkTaskTemplates=>Set<WorkTaskTemplate>();
    public DbSet<WorkTaskTemplateVersion> WorkTaskTemplateVersions=>Set<WorkTaskTemplateVersion>();
    public DbSet<WorkRecurringSchedule> WorkRecurringSchedules=>Set<WorkRecurringSchedule>();
    public DbSet<WorkRecurringOccurrence> WorkRecurringOccurrences=>Set<WorkRecurringOccurrence>();
    public DbSet<WorkTaskSpawn> WorkTaskSpawns=>Set<WorkTaskSpawn>();
    public DbSet<WorkTaskRepeatAudit> WorkTaskRepeatAudits=>Set<WorkTaskRepeatAudit>();
    public DbSet<WorkRecurringTemplateFile> WorkRecurringTemplateFiles=>Set<WorkRecurringTemplateFile>();
    private static void ConfigureWorkTaskRepeating(ModelBuilder b)
    {
        b.Entity<WorkTask>().HasOne<WorkRecurringSchedule>().WithMany().HasForeignKey(t=>t.RecurringScheduleId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<WorkTask>().HasIndex(t=>new{t.RecurringScheduleId,t.RecurringPeriodUtc});
        b.Entity<WorkTask>().HasIndex(t=>t.AssignmentNoticeDueAtUtc).HasFilter("[AssignmentNoticeDueAtUtc] IS NOT NULL");
        b.Entity<WorkRecurringTemplateFile>(e=>{e.HasOne(f=>f.Schedule).WithMany().HasForeignKey(f=>f.ScheduleId).OnDelete(DeleteBehavior.Restrict);e.HasIndex(f=>new{f.ScheduleId,f.IsArchived});});
        b.Entity<WorkTaskTemplate>(e=>{
            e.HasOne(x=>x.SourceTask).WithMany().HasForeignKey(x=>x.SourceTaskId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(x=>x.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>new{x.OwnerUserId,x.CreationKey}).IsUnique();e.Property(x=>x.RowVersion).IsRowVersion();
            e.ToTable("WorkTaskTemplates",t=>t.HasCheckConstraint("CK_WorkTaskTemplate_Version","[CurrentVersion]>0"));
        });
        b.Entity<WorkTaskTemplateVersion>(e=>{
            e.HasOne(x=>x.Template).WithMany(x=>x.Versions).HasForeignKey(x=>x.TemplateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>new{x.TemplateId,x.Version}).IsUnique();
            e.ToTable("WorkTaskTemplateVersions",t=>t.HasCheckConstraint("CK_WorkTemplateVersion_Number","[Version]>0"));
        });
        b.Entity<WorkRecurringSchedule>(e=>{
            e.HasOne(x=>x.TemplateVersion).WithMany().HasForeignKey(x=>x.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.OwnerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.OwnerUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkWorkspace>().WithMany().HasForeignKey(x=>x.DestinationWorkspaceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkGroup>().WithMany().HasForeignKey(x=>x.WorkGroupId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.AssigneeEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.ReviewerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x=>x.RowVersion).IsRowVersion();
            e.Property(x=>x.CreationMode).HasDefaultValue(WorkRecurringCreationMode.Scheduled);
            e.Property(x=>x.IncludeChildren).HasDefaultValue(true);
            e.HasIndex(x=>new{x.OwnerUserId,x.CreationKey}).IsUnique();e.HasIndex(x=>new{x.IsPaused,x.IsArchived,x.NextRunAtUtc});
            e.ToTable("WorkRecurringSchedules",t=>{
                t.HasCheckConstraint("CK_WorkRecurringSchedule_Rule","[Frequency] BETWEEN 1 AND 6 AND [Interval] BETWEEN 1 AND 366 AND [Weekdays] BETWEEN 0 AND 127 AND ([Frequency]<>2 OR [Weekdays]>0) AND [CatchUp] BETWEEN 1 AND 3 AND [MissingDay] BETWEEN 1 AND 2 AND [GraceMinutes] BETWEEN 1 AND 1440");
                t.HasCheckConstraint("CK_WorkRecurringSchedule_Definition","([TemplateVersionId] IS NOT NULL OR [BlueprintJson] IS NOT NULL) AND [CreationMode] IN (1,2) AND ([MaxOccurrences] IS NULL OR [MaxOccurrences] BETWEEN 1 AND 10000)");
                t.HasCheckConstraint("CK_WorkRecurringSchedule_Dates","[EndsAtLocal] IS NULL OR [EndsAtLocal]>=[StartsAtLocal]");
                t.HasCheckConstraint("CK_WorkRecurringSchedule_Cursor","[NextIndex]>=0 AND [Privacy] BETWEEN 1 AND 3 AND ([DeadlineOffsetMinutes] IS NULL OR [DeadlineOffsetMinutes] BETWEEN 0 AND 525600)");
            });
        });
        b.Entity<WorkRecurringOccurrence>(e=>{
            e.HasOne<WorkTaskTemplateVersion>().WithMany().HasForeignKey(x=>x.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasKey(x=>new{x.ScheduleId,x.ScheduledAtUtc});
            e.HasOne(x=>x.Schedule).WithMany().HasForeignKey(x=>x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x=>x.RootTask).WithMany().HasForeignKey(x=>x.RootTaskId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>x.RootTaskId).IsUnique().HasFilter("[RootTaskId] IS NOT NULL");
            e.ToTable("WorkRecurringOccurrences",t=>{
                t.HasCheckConstraint("CK_WorkOccurrence_Status","([Status]=1 AND [RootTaskId] IS NOT NULL) OR ([Status]=2 AND [RootTaskId] IS NULL)");
                t.HasCheckConstraint("CK_WorkOccurrence_Index","[FromIndex]>=0 AND [ThroughIndex]>=[FromIndex]");
            });
        });
        b.Entity<WorkTaskSpawn>(e=>{
            e.HasKey(x=>x.RequestId);e.Property(x=>x.RequestId).ValueGeneratedNever();
            e.HasOne(x=>x.RootTask).WithMany().HasForeignKey(x=>x.RootTaskId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkTaskTemplateVersion>().WithMany().HasForeignKey(x=>x.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>x.RootTaskId).IsUnique();
        });
        b.Entity<WorkTaskRepeatAudit>(e=>{
            e.HasOne<WorkTaskTemplate>().WithMany().HasForeignKey(x=>x.TemplateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkRecurringSchedule>().WithMany().HasForeignKey(x=>x.ScheduleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkTaskTemplateVersion>().WithMany().HasForeignKey(x=>x.BeforeTemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<WorkTaskTemplateVersion>().WithMany().HasForeignKey(x=>x.AfterTemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(x=>x.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.ActorEmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x=>new{x.ScheduleId,x.CreatedAtUtc});e.HasIndex(x=>new{x.TemplateId,x.CreatedAtUtc});
            e.ToTable("WorkTaskRepeatAudits",t=>t.HasCheckConstraint("CK_WorkRepeatAudit_Target","([TemplateId] IS NOT NULL AND [ScheduleId] IS NULL) OR ([TemplateId] IS NULL AND [ScheduleId] IS NOT NULL)"));
        });
    }
}
