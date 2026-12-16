using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;
public partial class ApplicationDbContext
{
    public DbSet<WorkTaskReportSchema> WorkTaskReportSchemas => Set<WorkTaskReportSchema>();
    public DbSet<WorkTaskReportSubmission> WorkTaskReportSubmissions => Set<WorkTaskReportSubmission>();
    private static void ConfigureWorkTaskReports(ModelBuilder b)
    {
        b.Entity<WorkTaskReportSchema>(e=>{
            e.HasKey(x=>x.WorkTaskId);
            e.HasOne(x=>x.Task).WithOne(x=>x.ReportSchema).HasForeignKey<WorkTaskReportSchema>(x=>x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<WorkTaskReportSubmission>(e=>{
            e.HasIndex(x=>new{x.WorkTaskId,x.Id});
            e.HasOne(x=>x.Task).WithMany().HasForeignKey(x=>x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Employee>().WithMany().HasForeignKey(x=>x.SubmittedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
