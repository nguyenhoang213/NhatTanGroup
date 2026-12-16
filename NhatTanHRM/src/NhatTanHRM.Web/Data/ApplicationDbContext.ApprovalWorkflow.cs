using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    private static void ConfigureApprovalWorkflow(ModelBuilder builder)
    {
        builder.Entity<ApprovalWorkflow>(entity =>
        {
            entity.HasIndex(x => new { x.BranchId, x.RequestTypeCode })
                .IsUnique().HasFilter("[EmployeeId] IS NULL AND [DepartmentId] IS NULL AND [IsActive] = 1");
            entity.HasIndex(x => new { x.BranchId, x.RequestTypeCode, x.DepartmentId })
                .IsUnique().HasFilter("[EmployeeId] IS NULL AND [DepartmentId] IS NOT NULL AND [IsActive] = 1");
            entity.HasIndex(x => new { x.BranchId, x.RequestTypeCode, x.EmployeeId })
                .IsUnique().HasFilter("[EmployeeId] IS NOT NULL AND [IsActive] = 1");
            entity.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.RowVersion).IsRowVersion();
            entity.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("CK_ApprovalWorkflow_Target",
                "[EmployeeId] IS NULL OR [DepartmentId] IS NULL"));
        });
        builder.Entity<ApprovalWorkflowStep>(entity =>
        {
            entity.HasIndex(x => new { x.WorkflowId, x.StepOrder }).IsUnique();
            entity.ToTable(table => table.HasCheckConstraint("CK_ApprovalWorkflowStep_Order", "[StepOrder] IN (1, 2)"));
            entity.HasOne(x => x.Workflow).WithMany(x => x.Steps).HasForeignKey(x => x.WorkflowId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ApprovalWorkflowApprover>(entity =>
        {
            entity.HasIndex(x => new { x.WorkflowStepId, x.EmployeeId }).IsUnique();
            entity.HasOne(x => x.WorkflowStep).WithMany(x => x.Approvers).HasForeignKey(x => x.WorkflowStepId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ApprovalInstance>(entity =>
        {
            entity.HasIndex(x => x.ScheduleReviewId).IsUnique().HasFilter("[ScheduleReviewId] IS NOT NULL");
            entity.HasOne(x => x.ScheduleReview).WithMany().HasForeignKey(x => x.ScheduleReviewId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.WorkRequestId).IsUnique().HasFilter("[WorkRequestId] IS NOT NULL");
            entity.HasIndex(x => x.EmployeeChangeRequestId).IsUnique()
                .HasFilter("[EmployeeChangeRequestId] IS NOT NULL");
            entity.HasIndex(x => x.AttendanceClosingVersionId).IsUnique().HasFilter("[AttendanceClosingVersionId] IS NOT NULL");
            entity.HasIndex(x => x.PayrollBatchVersionId).IsUnique().HasFilter("[PayrollBatchVersionId] IS NOT NULL");
            entity.HasIndex(x => new { x.Status, x.CurrentStep, x.BranchId });
            entity.ToTable(table => table.HasCheckConstraint("CK_ApprovalInstance_Request",
                "(CASE WHEN [WorkRequestId] IS NULL THEN 0 ELSE 1 END + " +
                "CASE WHEN [EmployeeChangeRequestId] IS NULL THEN 0 ELSE 1 END + " +
                "CASE WHEN [AttendanceClosingVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [PayrollBatchVersionId] IS NULL THEN 0 ELSE 1 END + CASE WHEN [ScheduleReviewId] IS NULL THEN 0 ELSE 1 END) = 1"));
            entity.HasOne(x => x.PayrollBatchVersion).WithMany().HasForeignKey(x => x.PayrollBatchVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.AttendanceClosingVersion).WithMany().HasForeignKey(x => x.AttendanceClosingVersionId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Workflow).WithMany().HasForeignKey(x => x.WorkflowId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.WorkRequest).WithMany().HasForeignKey(x => x.WorkRequestId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.EmployeeChangeRequest).WithMany().HasForeignKey(x => x.EmployeeChangeRequestId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Requester).WithMany().HasForeignKey(x => x.RequesterEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.RowVersion).IsRowVersion();
        });
        builder.Entity<ApprovalInstanceStep>(entity =>
        {
            entity.HasIndex(x => new { x.InstanceId, x.StepOrder }).IsUnique();
            entity.HasOne(x => x.Instance).WithMany(x => x.Steps).HasForeignKey(x => x.InstanceId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ApprovalInstanceApprover>(entity =>
        {
            entity.HasIndex(x => new { x.InstanceStepId, x.EmployeeId }).IsUnique();
            entity.HasIndex(x => new { x.UserId, x.InstanceStepId });
            entity.HasOne(x => x.InstanceStep).WithMany(x => x.Approvers).HasForeignKey(x => x.InstanceStepId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ApprovalActionLog>(entity =>
        {
            entity.HasIndex(x => new { x.InstanceId, x.CreatedAt });
            entity.HasOne(x => x.Instance).WithMany(x => x.ActionLogs).HasForeignKey(x => x.InstanceId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
