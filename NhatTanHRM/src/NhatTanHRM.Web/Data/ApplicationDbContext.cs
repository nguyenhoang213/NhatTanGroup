using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using System.Reflection.Emit;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;

namespace NhatTanHRM.Data
{
    public partial class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options,
            IHttpContextAccessor httpContextAccessor)
            : base(options)
                {
                    _httpContextAccessor = httpContextAccessor;
                }

        // Các bảng dữ liệu
        public DbSet<Employee> Employees { get; set; }
        public DbSet<CandidateApplicant> CandidateApplicants => Set<CandidateApplicant>();
        public DbSet<CandidateApplicantBranch> CandidateApplicantBranches => Set<CandidateApplicantBranch>();
        public DbSet<CandidateEducation> CandidateEducations => Set<CandidateEducation>();
        public DbSet<Branch> Branches { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Position> Positions { get; set; }

        // Hồ sơ nhân viên
        public DbSet<EmployeeProfile> EmployeeProfiles { get; set; }
        public DbSet<EmployeeEducation> EmployeeEducations { get; set; }
        public DbSet<EmployeeEmergencyContact> EmployeeEmergencyContacts { get; set; }
        public DbSet<EmployeeBankAccount> EmployeeBankAccounts { get; set; }
        public DbSet<EmployeeDocument> EmployeeDocuments { get; set; }
        public DbSet<WorkRequestAttachment> WorkRequestAttachments => Set<WorkRequestAttachment>();
        // Danh mục địa giới hành chính
        public DbSet<EmployeeChangeRequest> EmployeeChangeRequests { get; set; }
        public DbSet<EmployeeChangeRequestDetail> EmployeeChangeRequestDetails { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }

        // QUẢN LÝ HỢP ĐỒNG LAO ĐỘNG
        public DbSet<ContractType> ContractTypes { get; set; }
        public DbSet<EmployeeContract> EmployeeContracts { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<WorkShift> WorkShifts { get; set; }
        public DbSet<WorkSchedule> WorkSchedules { get; set; }
        public DbSet<WorkSchedulePattern> WorkSchedulePatterns { get; set; }
        public DbSet<WorkScheduleSeries> WorkScheduleSeries { get; set; }
        public DbSet<AttendanceDevice> AttendanceDevices => Set<AttendanceDevice>();
        public DbSet<AttendanceEmployeeMapping> AttendanceEmployeeMappings => Set<AttendanceEmployeeMapping>();
        public DbSet<AttendanceEvent> AttendanceEvents => Set<AttendanceEvent>();
        public DbSet<AttendanceEventResolution> AttendanceEventResolutions => Set<AttendanceEventResolution>();
        public DbSet<EmployeeSocialInsurance> EmployeeSocialInsurances => Set<EmployeeSocialInsurance>();
        public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
        public DbSet<OvertimeTypeLabel> OvertimeTypeLabels => Set<OvertimeTypeLabel>();
        public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
        public DbSet<WorkRequest> WorkRequests => Set<WorkRequest>();
        public DbSet<ApprovalWorkflow> ApprovalWorkflows => Set<ApprovalWorkflow>();
        public DbSet<ApprovalInstance> ApprovalInstances => Set<ApprovalInstance>();
        public DbSet<ApprovalActionLog> ApprovalActionLogs => Set<ApprovalActionLog>();

       
        public DbSet<WorkRequestHistory> WorkRequestHistory
            => Set<WorkRequestHistory>(); public DbSet<CompanyHoliday> CompanyHolidays => Set<CompanyHoliday>();
        public DbSet<OvertimeRateVersion> OvertimeRateVersions => Set<OvertimeRateVersion>();






        public DbSet<RoleMetadata> RoleMetadata => Set<RoleMetadata>();
        public DbSet<WorkProject> WorkProjects => Set<WorkProject>();
        public DbSet<WorkProjectMember> WorkProjectMembers => Set<WorkProjectMember>();
        public DbSet<WorkGroup> WorkGroups => Set<WorkGroup>();
        public DbSet<WorkTask> WorkTasks => Set<WorkTask>();
        public DbSet<WorkTaskParticipant> WorkTaskParticipants => Set<WorkTaskParticipant>();
        public DbSet<WorkPersonalGroup> WorkPersonalGroups => Set<WorkPersonalGroup>();
        public DbSet<WorkPersonalGroupTask> WorkPersonalGroupTasks => Set<WorkPersonalGroupTask>();
        public DbSet<WorkTaskChecklist> WorkTaskChecklists => Set<WorkTaskChecklist>();
        public DbSet<WorkTaskComment> WorkTaskComments => Set<WorkTaskComment>();
        public DbSet<WorkTaskHistory> WorkTaskHistories => Set<WorkTaskHistory>();
        public DbSet<WorkTaskProgressLog> WorkTaskProgressLogs => Set<WorkTaskProgressLog>();
        public DbSet<WorkTaskReview> WorkTaskReviews => Set<WorkTaskReview>();
        public DbSet<WorkTaskAttachment> WorkTaskAttachments => Set<WorkTaskAttachment>();
        public DbSet<WorkUserPreference> WorkUserPreferences => Set<WorkUserPreference>();

        private readonly IHttpContextAccessor _httpContextAccessor;

        private static readonly HashSet<string> AuditedEntities = new()
        {
            nameof(Employee),
            nameof(EmployeeProfile),
            nameof(EmployeeEducation),
            nameof(EmployeeEmergencyContact),
            nameof(EmployeeBankAccount),
            nameof(EmployeeDocument)
        };

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<Branch>().Property(b => b.SortOrder).HasDefaultValue(0);
            builder.Entity<Employee>().ToTable(table => {
                table.HasCheckConstraint("CK_Employees_EmploymentStage", "[EmploymentStage] >= 0 AND [EmploymentStage] <= 2 AND ([EmploymentStage] <> 1 OR [ProbationStartDate] IS NOT NULL) AND ([EmploymentStage] <> 2 OR [OfficialFromDate] IS NOT NULL)");
                table.HasCheckConstraint("CK_Employees_ProbationDates", "([ProbationEndDate] IS NULL OR ([ProbationStartDate] IS NOT NULL AND [ProbationEndDate] >= [ProbationStartDate])) AND ([OfficialFromDate] IS NULL OR ([ProbationStartDate] IS NOT NULL AND [OfficialFromDate] >= [ProbationStartDate]))");
            });

            // The SuperAdmin guard trigger is enabled on this Identity join table.
            // SQL Server rejects EF's bare OUTPUT clause on tables with enabled triggers.
            builder.Entity<Microsoft.AspNetCore.Identity.IdentityUserRole<string>>()
                .ToTable("AspNetUserRoles", table => table.UseSqlOutputClause(false));

            RoleMetadataModel.Configure(builder);
            ConfigureLegacyArchive(builder);
            AuthorizationV2Model.Configure(builder);
            ConfigureApprovalWorkflow(builder);
            ConfigureScheduleReviews(builder);
            ConfigureNews(builder);
            ConfigureCompanyDocuments(builder);
            ConfigureAttendanceClosing(builder);
            ConfigurePayroll(builder);
            ConfigurePayrollBatches(builder);
            ConfigurePayrollSettlement(builder);
            ConfigureWorkspaces(builder);
            ConfigureAuthorizationScopeModelV2(builder);
            ConfigureBiometrics(builder);

            builder.Entity<WorkProject>(entity =>
            {
                entity.HasIndex(x => x.Code).IsUnique();
                entity.Property(x => x.Progress).HasPrecision(5, 2);
                entity.Property(x => x.RowVersion).IsRowVersion();
                entity.HasOne(x => x.CreatedByEmployee).WithMany().HasForeignKey(x => x.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.ManagerEmployee).WithMany().HasForeignKey(x => x.ManagerEmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkProjectMember>(entity =>
            {
                entity.HasKey(x => new { x.WorkProjectId, x.EmployeeId });
                entity.HasOne(x => x.Project).WithMany(x => x.Members).HasForeignKey(x => x.WorkProjectId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkGroup>(entity =>
            {
                entity.HasIndex(x => new { x.BranchId, x.DepartmentId, x.IsArchived });
                entity.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.CreatedByEmployee).WithMany().HasForeignKey(x => x.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkPersonalGroup>(entity =>
            {
                entity.HasIndex(x => new { x.EmployeeId, x.Name }).IsUnique();
                entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkPersonalGroupTask>(entity =>
            {
                entity.HasKey(x => new { x.WorkPersonalGroupId, x.WorkTaskId });
                entity.HasOne(x => x.Group).WithMany(x => x.Tasks).HasForeignKey(x => x.WorkPersonalGroupId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Task).WithMany().HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
            });
            builder.Entity<WorkTask>(entity =>
            {
                entity.HasIndex(x => x.Code).IsUnique();
                entity.HasIndex(x => new { x.AssignedToEmployeeId, x.Status, x.DueAt });
                entity.HasIndex(x => new { x.ParentTaskId, x.CreatedAtUtc });
                entity.HasIndex(x => new { x.WorkProjectId, x.Status });
                entity.HasIndex(x => new { x.Visibility, x.BranchId, x.DepartmentId, x.DueAt });
                entity.Property(x => x.Progress).HasPrecision(5, 2);
                entity.Property(x => x.Weight).HasPrecision(10, 2);
                entity.Property(x => x.RowVersion).IsRowVersion();
                entity.HasOne(x => x.ParentTask).WithMany(x => x.Children).HasForeignKey(x => x.ParentTaskId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.Project).WithMany(x => x.Tasks).HasForeignKey(x => x.WorkProjectId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.Group).WithMany(x => x.Tasks).HasForeignKey(x => x.WorkGroupId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.CreatedByEmployee).WithMany().HasForeignKey(x => x.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.AssignedToEmployee).WithMany().HasForeignKey(x => x.AssignedToEmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.ReviewerEmployee).WithMany().HasForeignKey(x => x.ReviewerEmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkTaskParticipant>(entity =>
            {
                entity.HasIndex(x => new { x.WorkTaskId, x.EmployeeId, x.Role }).IsUnique();
                entity.HasOne(x => x.Task).WithMany(x => x.Participants).HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkTaskChecklist>(entity =>
            {
                entity.HasOne(x => x.Task).WithMany(x => x.Checklists).HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.CompletedByEmployee).WithMany().HasForeignKey(x => x.CompletedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkTaskComment>(entity =>
            {
                entity.HasOne(x => x.Task).WithMany(x => x.Comments).HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.ParentComment).WithMany(x => x.Replies).HasForeignKey(x => x.ParentCommentId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkTaskHistory>(entity =>
            {
                entity.HasIndex(x => new { x.WorkTaskId, x.CreatedAtUtc });
                entity.HasOne(x => x.Task).WithMany(x => x.History).HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.ActorEmployee).WithMany().HasForeignKey(x => x.ActorEmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkTaskProgressLog>(entity =>
            {
                entity.HasIndex(x => new { x.WorkTaskId, x.CreatedAtUtc });
                entity.Property(x => x.OldProgress).HasPrecision(5, 2);
                entity.Property(x => x.NewProgress).HasPrecision(5, 2);
                entity.HasOne(x => x.Task).WithMany(x => x.ProgressLogs).HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkTaskReview>(entity =>
            {
                entity.HasIndex(x => new { x.WorkTaskId, x.SubmittedAtUtc });
                entity.HasOne(x => x.Task).WithMany(x => x.Reviews).HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.SubmittedByEmployee).WithMany().HasForeignKey(x => x.SubmittedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.ReviewedByEmployee).WithMany().HasForeignKey(x => x.ReviewedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkTaskAttachment>(entity =>
            {
                entity.HasIndex(x => new { x.WorkTaskId, x.UploadedAtUtc });
                entity.HasIndex(x => x.StoredName).IsUnique();
                entity.HasOne(x => x.Task).WithMany(x => x.Attachments).HasForeignKey(x => x.WorkTaskId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.UploadedByEmployee).WithMany().HasForeignKey(x => x.UploadedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkUserPreference>(entity =>
            {
                entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<DepartmentRequestReviewer>(entity =>
            {
                entity.HasKey(row => new { row.DepartmentId, row.EmployeeId });
                entity.HasOne(row => row.Department).WithMany(row => row.RequestReviewers).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(row => row.Employee).WithMany().OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<CandidateApplicant>(entity =>
            {
                entity.HasIndex(row => row.CandidateCode).IsUnique();
                entity.HasIndex(row => new { row.Status, row.AppliedOn });
                entity.HasIndex(row => row.ProvinceCode);
                entity.HasIndex(row => row.WardCode);
                entity.HasIndex(row => row.ConvertedEmployeeId).IsUnique().HasFilter("[ConvertedEmployeeId] IS NOT NULL");
                entity.HasOne<Employee>().WithMany().HasForeignKey(row => row.ConvertedEmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(table => table.HasCheckConstraint("CK_CandidateApplicants_Status", "[Status] >= 0 AND [Status] <= 6"));
            });
            builder.Entity<CandidateApplicantBranch>(entity =>
            {
                entity.HasKey(row => new { row.CandidateApplicantId, row.BranchId });
                entity.HasOne(row => row.CandidateApplicant).WithMany(row => row.Branches)
                    .HasForeignKey(row => row.CandidateApplicantId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(row => row.Branch).WithMany().HasForeignKey(row => row.BranchId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<CandidateEducation>(entity =>
            {
                entity.HasIndex(row => row.CandidateApplicantId);
                entity.HasOne(row => row.CandidateApplicant).WithMany(row => row.Educations)
                    .HasForeignKey(row => row.CandidateApplicantId).OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<CompanyHoliday>(entity =>
            {
                entity.HasIndex(row => new { row.IsActive, row.StartsOn, row.EndsOn });
                entity.ToTable(table => table.HasCheckConstraint("CK_CompanyHolidays_Dates", "[EndsOn] >= [StartsOn]"));
            });
            builder.Entity<OvertimeRateVersion>(entity =>
            {
                entity.HasIndex(row => new { row.EffectiveFrom, row.Id });
                foreach (var name in Enum.GetNames<OvertimeBand>())
                    entity.Property<decimal>(name).HasPrecision(28, 8);
            });

            builder.Entity<OvertimeTypeLabel>().Property(item => item.DayType).ValueGeneratedNever();

            builder.Entity<LeaveType>().HasIndex(item => item.Code).IsUnique();
            builder.Entity<LeaveBalance>(entity =>
            {
                entity.HasIndex(item => new { item.EmployeeId, item.Year, item.Unit }).IsUnique();
                entity.HasOne(item => item.Employee).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.Property(item => item.Granted).HasPrecision(12, 4);
                entity.Property(item => item.Used).HasPrecision(12, 4);
            });
            builder.Entity<WorkRequest>(entity =>
            {
                entity.HasIndex(item => new { item.EmployeeId, item.StartsAt, item.EndsAt });
                entity.HasIndex(item => new { item.BranchId, item.Status, item.Kind, item.Id });
                entity.HasOne(item => item.Employee).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.Branch).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.LeaveType).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.Property(item => item.LeaveQuantity).HasPrecision(12, 4);
                entity.ToTable(table => table.HasCheckConstraint("CK_WorkRequests_Interval", "[EndsAt] > [StartsAt]"));
            });

            builder.Entity<AttendanceExplanation>(entity =>
            {
                entity.ToTable("AttendanceExplanations");

                entity.HasKey(item => item.Id);

                // Mỗi đơn chỉ có một chi tiết giải trình.
                entity.HasOne(item => item.WorkRequest)
                    .WithOne(item => item.AttendanceExplanation)
                    .HasForeignKey<AttendanceExplanation>(
                        item => item.WorkRequestId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(item => item.WorkRequestId)
                    .IsUnique();

                // Liên kết với lịch làm việc.
                entity.HasOne<WorkSchedule>()
                    .WithMany()
                    .HasForeignKey(item => item.WorkScheduleId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Hỗ trợ tìm kiếm giải trình theo từng khung giờ.
                entity.HasIndex(item => new
                {
                    item.WorkScheduleId,
                    item.PeriodIndex
                });

                entity.HasIndex(item => item.WorkDate);

                // Kiểm soát cập nhật đồng thời.
                entity.Property(item => item.Version)
                    .IsRowVersion();

                entity.Property(item => item.ReviewNote)
                    .HasMaxLength(500);

                entity.Property(item => item.ReviewedByUserId)
                    .HasMaxLength(450);

                // Ràng buộc dữ liệu.
                entity.ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_AttendanceExplanations_PeriodIndex",
                        "[PeriodIndex] >= 0");

                    table.HasCheckConstraint(
                        "CK_AttendanceExplanations_ExpectedInterval",
                        "[ExpectedEnd] > [ExpectedStart]");

                    table.HasCheckConstraint(
                        "CK_AttendanceExplanations_RequestedInterval",
                        "[RequestedCheckIn] IS NULL OR " +
                        "[RequestedCheckOut] IS NULL OR " +
                        "[RequestedCheckOut] > [RequestedCheckIn]");

                    table.HasCheckConstraint(
                        "CK_AttendanceExplanations_ApprovedInterval",
                        "[ApprovedCheckIn] IS NULL OR " +
                        "[ApprovedCheckOut] IS NULL OR " +
                        "[ApprovedCheckOut] > [ApprovedCheckIn]");
                });
            });

            builder.Entity<WorkRequestHistory>(entity =>
            {
                entity.HasOne(item => item.WorkRequest).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.LeaveBalance).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(item => item.LeaveType).WithMany().OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<AttendanceDevice>(entity =>
            {
                entity.HasIndex(device => device.Code).IsUnique();
                entity.HasIndex(device => device.IsupDeviceId).IsUnique().HasFilter("[IsupDeviceId] IS NOT NULL");
                entity.HasIndex(device => device.MacAddress);
                entity.HasIndex(device => device.SerialNumber);
                entity.HasOne(device => device.Branch).WithMany().OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<AttendanceEmployeeMapping>(entity =>
            {
                entity.Property(mapping => mapping.DeviceEmployeeCode).UseCollation("Latin1_General_100_BIN2");
                entity.HasIndex(mapping => new { mapping.DeviceEmployeeCode, mapping.EffectiveFrom });
                entity.HasOne(mapping => mapping.Employee).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.ToTable(table => table.HasCheckConstraint("CK_AttendanceEmployeeMapping_Period",
                    "[EffectiveTo] IS NULL OR [EffectiveTo] > [EffectiveFrom]"));
            });
            builder.Entity<AttendanceEvent>(entity =>
            {
                entity.HasIndex(record => new { record.DeviceId, record.DeduplicationKey }).IsUnique();
                entity.HasIndex(record => new { record.BranchId, record.ReceivedAt, record.Id });
                entity.HasIndex(record => new { record.Status, record.ReceivedAt, record.Id });
                entity.HasIndex(record => new { record.ReceivedAt, record.Id });
                entity.HasIndex(record => record.EmployeeId);
                entity.HasIndex(record => new { record.EmployeeId, record.Kind, record.OccurredAt })
                    .IncludeProperties(record => new { record.Status, record.BranchId })
                    .HasFilter("[EmployeeId] IS NOT NULL AND [OccurredAt] IS NOT NULL");
                entity.HasOne(record => record.Device).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(record => record.Branch).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(record => record.Employee).WithMany().OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<AttendanceEventResolution>(entity =>
            {
                entity.HasIndex(record => record.EventId).IsUnique();
                entity.HasOne(record => record.Event).WithMany().OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(record => record.Employee).WithMany().OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<WorkShift>().HasIndex(shift => shift.Code).IsUnique();
            builder.Entity<WorkShift>().Property(shift => shift.WasScheduled).IsConcurrencyToken();
            builder.Entity<WorkSchedule>(entity =>
            {
                entity.HasIndex(s => new { s.EmployeeId, s.WorkDate });
                entity.HasIndex(s => new { s.BranchId, s.WorkDate });
                entity.HasIndex(s => new { s.SeriesId, s.WorkDate });
                entity.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(s => s.Branch).WithMany().HasForeignKey(s => s.BranchId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<WorkShift>().WithMany().HasForeignKey(s => s.WorkShiftId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne<WorkScheduleSeries>().WithMany().HasForeignKey(s => s.SeriesId).OnDelete(DeleteBehavior.Restrict);
            });
            builder.Entity<WorkShiftBranch>(entity =>
            {
                entity.HasKey(link => new { link.WorkShiftId, link.BranchId });
                entity.HasOne(link => link.Branch).WithMany().HasForeignKey(link => link.BranchId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Notification>(entity =>
            {
                entity.Property(n => n.UserId).HasMaxLength(450);
                entity.Property(n => n.EventKey).HasMaxLength(120);
                entity.Property(n => n.Title).HasMaxLength(180);
                entity.Property(n => n.Message).HasMaxLength(500);
                entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(n => n.UserId);
                entity.HasIndex(n => new { n.UserId, n.EventKey }).IsUnique();
                entity.HasIndex(n => new { n.UserId, n.DeletedAtUtc, n.IsPinned, n.SentAtUtc, n.Id })
                    .IsDescending(false, false, true, true, true);
                entity.HasIndex(n => new { n.UserId, n.DeletedAtUtc, n.ReadAtUtc, n.Category });
            });

            // Employee - Department
            builder.Entity<Employee>()
                .HasOne(e => e.Department)
                .WithMany(d => d.Employees)
                .HasForeignKey(e => e.DepartmentID)
                .IsRequired(false);

            // Employee - Position
            builder.Entity<Employee>()
                .HasOne(e => e.Position)
                .WithMany(p => p.Employees)
                .HasForeignKey(e => e.PositionID)
                .IsRequired(false);

            // Employee - Branch
            builder.Entity<Employee>()
                .HasOne(e => e.Branch)
                .WithMany(b => b.Employees)
                .HasForeignKey(e => e.BranchID)
                .IsRequired(false);

            // Employee - ApplicationUser (1-1)
            builder.Entity<ApplicationUser>()
                .HasOne(u => u.Employee)
                .WithOne()
                .HasForeignKey<ApplicationUser>(u => u.EmployeeID);

            // Employee - EmployeeProfile (1-1)
            builder.Entity<Employee>()
                .HasOne(e => e.Profile)
                .WithOne(p => p.Employee)
                .HasForeignKey<EmployeeProfile>(p => p.EmployeeID)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<Employee>()
                .HasOne(e => e.SocialInsurance)
                .WithOne(item => item.Employee)
                .HasForeignKey<EmployeeSocialInsurance>(item => item.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<EmployeeSocialInsurance>()
                .HasIndex(item => item.SocialInsuranceNumber)
                .IsUnique()
                .HasFilter("[SocialInsuranceNumber] IS NOT NULL");

            // Employee - EmployeeEducation (1-n)
            builder.Entity<EmployeeEducation>()
                .HasOne(e => e.Employee)
                .WithMany(e => e.Educations)
                .HasForeignKey(e => e.EmployeeID)
                .OnDelete(DeleteBehavior.Cascade);

            // Employee - EmployeeEmergencyContact (1-n)
            builder.Entity<EmployeeEmergencyContact>()
                .HasOne(e => e.Employee)
                .WithMany(e => e.EmergencyContacts)
                .HasForeignKey(e => e.EmployeeID)
                .OnDelete(DeleteBehavior.Cascade);

            // Employee - EmployeeBankAccount (1-n)
            builder.Entity<EmployeeBankAccount>()
                .HasOne(b => b.Employee)
                .WithMany(e => e.BankAccounts)
                .HasForeignKey(b => b.EmployeeID)
                .OnDelete(DeleteBehavior.Cascade);

            // Employee - EmployeeDocument (1-n)
            builder.Entity<EmployeeDocument>()
                .HasOne(d => d.Employee)
                .WithMany(e => e.Documents)
                .HasForeignKey(d => d.EmployeeID)
                .OnDelete(DeleteBehavior.Cascade);

            // EmployeeChangeRequest - Employee
            builder.Entity<EmployeeChangeRequest>()
                .HasOne(r => r.Employee)
                .WithMany()
                .HasForeignKey(r => r.EmployeeID)
                .OnDelete(DeleteBehavior.Restrict);

            // EmployeeChangeRequest - EmployeeChangeRequestDetail
            builder.Entity<EmployeeChangeRequestDetail>()
                .HasOne(d => d.Request)
                .WithMany(r => r.Details)
                .HasForeignKey(d => d.RequestID)
                .OnDelete(DeleteBehavior.Cascade);
            // QUAN HỆ NHÂN VIÊN - HỢP ĐỒNG
            builder.Entity<EmployeeContract>()
                .HasOne(c => c.Employee)
                .WithMany(e => e.Contracts)
                .HasForeignKey(c => c.EmployeeID)
                .OnDelete(DeleteBehavior.Restrict);

            // QUAN HỆ LOẠI HỢP ĐỒNG - HỢP ĐỒNG
            builder.Entity<EmployeeContract>()
                .HasOne(c => c.ContractType)
                .WithMany(t => t.Contracts)
                .HasForeignKey(c => c.ContractTypeID)
                .OnDelete(DeleteBehavior.Restrict);

            // KHÔNG CHO PHÉP TRÙNG MÃ LOẠI HỢP ĐỒNG
            builder.Entity<ContractType>()
                .HasIndex(t => t.ContractTypeCode)
                .IsUnique();

            // KHÔNG CHO PHÉP TRÙNG MÃ HỢP ĐỒNG
            builder.Entity<EmployeeContract>()
                .HasIndex(c => c.ContractCode)
                .IsUnique();

            builder.Entity<WorkRequestAttachment>(entity =>
            {
                entity.ToTable("WorkRequestAttachments");

                entity.HasKey(row => row.Id);

                entity.HasOne(row => row.WorkRequest)
                    .WithMany(row => row.Attachments)
                    .HasForeignKey(row => row.WorkRequestId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(row => row.WorkRequestId);

                entity.HasIndex(row => row.StoragePath)
                    .IsUnique();

                entity.Property(row => row.FileName)
                    .HasMaxLength(255)
                    .IsRequired();

                entity.Property(row => row.StoragePath)
                    .HasMaxLength(500)
                    .IsRequired();

                entity.Property(row => row.ContentType)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(row => row.UploadedByUserId)
                    .HasMaxLength(450)
                    .IsRequired();

                entity.ToTable(table =>
                {
                    table.HasCheckConstraint(
                        "CK_WorkRequestAttachments_FileSize",
                        "[FileSize] > 0 AND [FileSize] <= 5242880");
                });
            });
        }

        // Dữ liệu tạm dùng để ghi lịch sử sau khi lưu dữ liệu chính
        private class PendingAudit
        {
            public EntityEntry Entry { get; set; } = null!;
            public string Action { get; set; } = string.Empty;
            public string EntityName { get; set; } = string.Empty;
            public string? EntityID { get; set; }
            public int? EmployeeID { get; set; }
            public string? OldValues { get; set; }
            public string? NewValues { get; set; }
        }

        // Danh sách các thuộc tính không được ghi vào lịch sử
        private static bool ShouldIgnoreProperty(string propertyName)
        {
            string[] excluded =
            {
        "Password",
        "PasswordHash",
        "SecurityStamp",
        "ConcurrencyStamp",
        "AuthenticatorKey",
        "RecoveryCodes",
        "Token",
        "AccessToken",
        "RefreshToken"
    };

            return excluded.Any(x =>
                propertyName.Contains(x, StringComparison.OrdinalIgnoreCase));
        }

        // Lấy dữ liệu thay đổi của một bản ghi
        private List<PendingAudit> PrepareAuditLogs()
        {
            ChangeTracker.DetectChanges();

            var pendingAudits = new List<PendingAudit>();

            foreach (var entry in ChangeTracker.Entries())
            {
                string entityName = entry.Metadata.ClrType.Name;

                // Chỉ theo dõi 6 đối tượng đã thống nhất
                if (!AuditedEntities.Contains(entityName))
                    continue;

                // Bỏ qua các trạng thái không có thay đổi
                if (entry.State != EntityState.Added &&
                    entry.State != EntityState.Modified &&
                    entry.State != EntityState.Deleted)
                    continue;

                string action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Modified => "Update",
                    EntityState.Deleted => "Delete",
                    _ => string.Empty
                };

                var oldValues = new Dictionary<string, object?>();
                var newValues = new Dictionary<string, object?>();

                foreach (var property in entry.Properties)
                {
                    string propertyName = property.Metadata.Name;

                    if (ShouldIgnoreProperty(propertyName))
                        continue;

                    // Không lưu dữ liệu nhị phân
                    if (property.CurrentValue is byte[] ||
                        property.OriginalValue is byte[])
                        continue;

                    if (entry.State == EntityState.Added)
                    {
                        newValues[propertyName] = property.CurrentValue;
                    }
                    else if (entry.State == EntityState.Deleted)
                    {
                        oldValues[propertyName] = property.OriginalValue;
                    }
                    else if (property.IsModified)
                    {
                        oldValues[propertyName] = property.OriginalValue;
                        newValues[propertyName] = property.CurrentValue;
                    }
                }

                // Lấy EmployeeID nếu đối tượng có khóa ngoại này
                int? employeeID = null;

                var employeeProperty = entry.Properties
                    .FirstOrDefault(p => p.Metadata.Name == "EmployeeID");

                if (employeeProperty?.CurrentValue != null)
                {
                    employeeID = Convert.ToInt32(employeeProperty.CurrentValue);
                }
                else if (entityName == nameof(Employee))
                {
                    var key = entry.Metadata.FindPrimaryKey();

                    if (key != null)
                    {
                        var keyProperty = entry.Property(key.Properties[0].Name);

                        if (keyProperty.CurrentValue != null)
                            employeeID = Convert.ToInt32(keyProperty.CurrentValue);
                    }
                }

                // Lấy ID bản ghi nếu đã có
                string? entityID = null;

                var primaryKey = entry.Metadata.FindPrimaryKey();

                if (primaryKey != null)
                {
                    var keyValue = entry.Property(
                        primaryKey.Properties[0].Name).CurrentValue;

                    if (keyValue != null)
                        entityID = keyValue.ToString();
                }

                pendingAudits.Add(new PendingAudit
                {
                    Entry = entry,
                    Action = action,
                    EntityName = entityName,
                    EntityID = entityID,
                    EmployeeID = employeeID,
                    OldValues = oldValues.Count > 0
                        ? JsonSerializer.Serialize(oldValues)
                        : null,
                    NewValues = newValues.Count > 0
                        ? JsonSerializer.Serialize(newValues)
                        : null
                });
            }

            return pendingAudits;
        }

        // Tạo bản ghi AuditLog sau khi dữ liệu chính đã được lưu
        private void AddAuditLogs(List<PendingAudit> pendingAudits)
        {
            var user = _httpContextAccessor.HttpContext?.User;

            string? userID = user?.FindFirstValue(
                ClaimTypes.NameIdentifier);

            string? userName = user?.Identity?.Name;

            var auditLogs = new List<AuditLog>();

            foreach (var item in pendingAudits)
            {
                // Đọc lại khóa chính sau khi SQL Server cấp ID
                var primaryKey = item.Entry.Metadata.FindPrimaryKey();

                if (primaryKey != null)
                {
                    var keyValue = item.Entry
                        .Property(primaryKey.Properties[0].Name)
                        .CurrentValue;

                    if (keyValue != null)
                        item.EntityID = keyValue.ToString();
                }

                // Đọc lại EmployeeID sau khi lưu
                var employeeProperty = item.Entry.Properties
                    .FirstOrDefault(p => p.Metadata.Name == "EmployeeID");

                if (employeeProperty?.CurrentValue != null)
                {
                    item.EmployeeID = Convert.ToInt32(
                        employeeProperty.CurrentValue);
                }
                else if (item.EntityName == nameof(Employee))
                {
                    item.EmployeeID = int.TryParse(
                        item.EntityID, out int id) ? id : null;
                }

                auditLogs.Add(new AuditLog
                {
                    EmployeeID = item.EmployeeID,
                    UserID = userID,
                    UserName = userName,
                    Action = item.Action,
                    EntityName = item.EntityName,
                    EntityID = item.EntityID,
                    OldValues = item.OldValues,
                    NewValues = item.NewValues,
                    Description = $"{item.Action} {item.EntityName}",
                    CreatedAt = DateTime.Now
                });
            }

            AuditLogs.AddRange(auditLogs);
        }

        // Ghi dữ liệu và lịch sử trong cùng giao dịch
        public override int SaveChanges()
        {
            ValidatePayrollHistory();
            ValidatePayrollFrozen();
            ValidatePayrollPayments();
            ValidateAttendanceSnapshots();
            var attendanceDirty = Database.IsSqlServer() ? AttendanceDirtyPayload() : null;
            var attendanceNewEmployees = Database.IsSqlServer() ? AttendanceNewEmployees() : [];
            using var guardTransaction = (AuthorizationScopeV2Enabled || attendanceDirty is not null || attendanceNewEmployees.Length > 0) && Database.CurrentTransaction is null
                ? Database.BeginTransaction(System.Data.IsolationLevel.Serializable) : null;
            ValidateAuthorizationWritesV2();
            var result = SaveChangesWithAudit();
            if (attendanceDirty is not null) QueueAttendancePayloadAsync(attendanceDirty, CancellationToken.None).GetAwaiter().GetResult();
            if (attendanceNewEmployees.Length > 0) QueueNewAttendanceEmployeesAsync(attendanceNewEmployees, CancellationToken.None).GetAwaiter().GetResult();
            guardTransaction?.Commit();
            return result;
        }

        private int SaveChangesWithAudit()
        {
            var pendingAudits = PrepareAuditLogs();

            if (pendingAudits.Count == 0)
                return base.SaveChanges();

            IDbContextTransaction? transaction = null;

            try
            {
                if (Database.IsRelational() &&
                    Database.CurrentTransaction == null)
                {
                    transaction = Database.BeginTransaction();
                }

                int result = base.SaveChanges();

                AddAuditLogs(pendingAudits);

                result += base.SaveChanges();

                transaction?.Commit();

                return result;
            }
            catch
            {
                transaction?.Rollback();
                throw;
            }
            finally
            {
                transaction?.Dispose();
            }
        }

        // Phiên bản bất đồng bộ
        public override async Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            ValidatePayrollHistory();
            ValidatePayrollFrozen();
            ValidatePayrollPayments();
            ValidateAttendanceSnapshots();
            var attendanceDirty = Database.IsSqlServer() ? AttendanceDirtyPayload() : null;
            var attendanceNewEmployees = Database.IsSqlServer() ? AttendanceNewEmployees() : [];
            await using var guardTransaction = (AuthorizationScopeV2Enabled || attendanceDirty is not null || attendanceNewEmployees.Length > 0) && Database.CurrentTransaction is null
                ? await Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken) : null;
            ValidateAuthorizationWritesV2();
            var result = await SaveChangesWithAuditAsync(cancellationToken);
            if (attendanceDirty is not null) await QueueAttendancePayloadAsync(attendanceDirty, cancellationToken);
            if (attendanceNewEmployees.Length > 0) await QueueNewAttendanceEmployeesAsync(attendanceNewEmployees, cancellationToken);
            if (guardTransaction is not null) await guardTransaction.CommitAsync(cancellationToken);
            return result;
        }

        private async Task<int> SaveChangesWithAuditAsync(CancellationToken cancellationToken)
        {
            var pendingAudits = PrepareAuditLogs();

            if (pendingAudits.Count == 0)
                return await base.SaveChangesAsync(cancellationToken);

            IDbContextTransaction? transaction = null;

            try
            {
                if (Database.IsRelational() &&
                    Database.CurrentTransaction == null)
                {
                    transaction = await Database.BeginTransactionAsync(
                        cancellationToken);
                }

                int result = await base.SaveChangesAsync(cancellationToken);

                AddAuditLogs(pendingAudits);

                result += await base.SaveChangesAsync(cancellationToken);

                if (transaction != null)
                    await transaction.CommitAsync(cancellationToken);

                return result;
            }
            catch
            {
                if (transaction != null)
                    await transaction.RollbackAsync(cancellationToken);

                throw;
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
            }
        }

    }
}
