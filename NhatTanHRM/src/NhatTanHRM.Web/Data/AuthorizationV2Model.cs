using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Data;

public static class AuthorizationV2Model
{
    public static void Configure(ModelBuilder builder)
    {
        builder.Ignore<AuthorizationChangeV2>();
        var permission = builder.Entity<PermissionV2>();
        permission.ToTable("AuthV2Permissions", table =>
        {
            table.HasCheckConstraint("CK_AuthV2Permissions_Category", "[Category] IN (1,2)");
            table.HasCheckConstraint("CK_AuthV2Permissions_Action", "[ActionType] BETWEEN 1 AND 5");
            table.HasCheckConstraint("CK_AuthV2Permissions_Code", "LEN([Code]) > 0 AND [CodeNormalized] = UPPER([Code]) COLLATE Latin1_General_100_BIN2");
        });
        permission.HasKey(p => p.Id);
        permission.Property(p => p.Code).HasMaxLength(100).IsRequired();
        permission.Property(p => p.CodeNormalized).HasMaxLength(100).UseCollation("Latin1_General_100_BIN2").IsRequired();
        permission.Property(p => p.ModuleCode).HasMaxLength(80).IsRequired();
        permission.Property(p => p.ActionCode).HasMaxLength(80).IsRequired();
        permission.Property(p => p.Description).HasMaxLength(500).IsRequired();
        permission.Property(p => p.Category).HasConversion<byte>();
        permission.Property(p => p.ActionType).HasConversion<byte>();
        permission.Property(p => p.RowVersion).IsRowVersion();
        permission.HasIndex(p => p.CodeNormalized).IsUnique();
        permission.HasIndex(p => new { p.Category, p.ModuleCode, p.SortOrder });
        permission.HasData(PermissionCatalogV2.All.Select(p => new
        {
            p.Id, p.Code, CodeNormalized = p.Code.ToUpperInvariant(), p.Category,
            ModuleCode = p.Code.Split('.')[0], ActionCode = p.Code.Split('.')[1],
            p.ActionType, IsActive = true, DefaultEligible = !p.Code.StartsWith("Biometrics.") && !p.Code.StartsWith("ExecutiveDashboard.") && p.Code is not ("Accounts.ResetPassword" or "Accounts.ChangeOwnPassword") && !p.Code.EndsWith("Templates") && !p.Code.StartsWith("PersonalWorkspaces.") && p.Code != "Workspaces.AddMember" && p.Code is not ("PersonalWorkTasks.ManageReportForms" or "PersonalWorkTasks.Report" or "PersonalWorkTasks.Export" or "WorkReports.Export" or "PersonalWorkTasks.Restore" or "PersonalWorkTasks.Edit" or "PersonalWorkTasks.MoveSpace" or "PersonalWorkTasks.Accept" or "PersonalWorkTasks.RequestExtension" or "PersonalWorkTasks.DecideExtension" or "PersonalWorkTasks.RequestTransfer" or "PersonalWorkTasks.DecideTransfer" or "PersonalWorkTasks.RequestReopen" or "PersonalWorkTasks.DecideReopen"), SortOrder = p.Id,
            Description = $"{p.Code} ({(p.Category == PermissionCategoryV2.Personal ? "Cá nhân" : "Quản lý")})"
        }));
        var dependency = builder.Entity<PermissionDependencyV2>();
        dependency.ToTable("AuthV2PermissionDependencies", t => t.HasCheckConstraint(
            "CK_AuthV2Dependencies_NotSelf", "[PermissionId] <> [RequiredPermissionId]"));
        dependency.HasKey(p => new { p.PermissionId, p.RequiredPermissionId });
        dependency.HasOne<PermissionV2>().WithMany().HasForeignKey(p => p.PermissionId).OnDelete(DeleteBehavior.Restrict);
        dependency.HasOne<PermissionV2>().WithMany().HasForeignKey(p => p.RequiredPermissionId).OnDelete(DeleteBehavior.Restrict);
        dependency.HasIndex(p => p.RequiredPermissionId);
        dependency.HasData(PermissionCatalogV2.All.SelectMany(p => p.Dependencies.Select(code =>
            new { PermissionId = p.Id, RequiredPermissionId = PermissionCatalogV2.Find(code)!.Id })));

        var defaults = Change<DefaultPermissionV2>(builder, "DefaultPermissions");
        defaults.HasKey(p => p.PermissionId);
        defaults.HasOne<PermissionV2>().WithMany().HasForeignKey(p => p.PermissionId).OnDelete(DeleteBehavior.Restrict);
        defaults.HasIndex(p => p.UpdatedAt);
        var grant = Change<RoleGrantV2>(builder, "AuthV2RoleGrants");
        // nvarchar(450) + int exceeds SQL Server's 900-byte clustered key limit.
        grant.HasKey(p => new { p.RoleId, p.PermissionId }).IsClustered(false);
        grant.Property(p => p.RoleId).HasMaxLength(450);
        grant.HasOne<IdentityRole>().WithMany().HasForeignKey(p => p.RoleId).OnDelete(DeleteBehavior.Restrict);
        grant.HasOne<PermissionV2>().WithMany().HasForeignKey(p => p.PermissionId).OnDelete(DeleteBehavior.Restrict);
        grant.HasIndex(p => new { p.PermissionId, p.RoleId });
        var userOverride = Change<UserOverrideV2>(builder, "AuthV2UserOverrides");
        userOverride.ToTable(t => t.HasCheckConstraint("CK_AuthV2Overrides_Effect", "[Effect] IN (1,2)"));
        userOverride.HasKey(p => new { p.UserId, p.PermissionId }).IsClustered(false);
        userOverride.Property(p => p.UserId).HasMaxLength(450);
        userOverride.Property(p => p.Effect).HasConversion<byte>();
        userOverride.Property(p => p.Reason).HasMaxLength(1000).IsRequired();
        userOverride.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        userOverride.HasOne<PermissionV2>().WithMany().HasForeignKey(p => p.PermissionId).OnDelete(DeleteBehavior.Restrict);
        userOverride.HasIndex(p => new { p.PermissionId, p.UserId });
        var scope = Change<UserScopeV2>(builder, "AuthV2UserScopes");
        scope.ToTable(t => t.HasCheckConstraint("CK_AuthV2Scopes_Kind", "[Kind] BETWEEN 1 AND 5"));
        scope.HasKey(p => p.UserId);
        scope.Property(p => p.UserId).HasMaxLength(450);
        scope.Property(p => p.Kind).HasConversion<byte>();
        scope.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        var branch = builder.Entity<UserScopeBranchV2>();
        branch.ToTable("AuthV2UserScopeBranches");
        branch.HasKey(p => new { p.UserId, p.BranchId }).IsClustered(false);
        branch.Property(p => p.UserId).HasMaxLength(450);
        branch.HasOne<UserScopeV2>().WithMany(p => p.Branches).HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        branch.HasOne<Branch>().WithMany().HasForeignKey(p => p.BranchId).OnDelete(DeleteBehavior.Restrict);
        branch.HasIndex(p => new { p.BranchId, p.UserId });
        var super = builder.Entity<SuperAdminV2>();
        super.ToTable("AuthV2SuperAdmin", t => t.HasCheckConstraint("CK_AuthV2SuperAdmin_Slot", "[Slot] = 1"));
        super.HasKey(p => p.Slot);
        super.Property(p => p.Slot).ValueGeneratedNever();
        super.Property(p => p.UserId).HasMaxLength(450).IsRequired();
        super.Property(p => p.RowVersion).IsRowVersion();
        super.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Restrict);
        super.HasIndex(p => p.UserId).IsUnique();
        var state = Change<PolicyStateV2>(builder, "AuthV2PolicyState");
        state.ToTable(t =>
        {
            t.HasCheckConstraint("CK_AuthV2PolicyState_Slot", "[Slot] = 1");
            t.HasCheckConstraint("CK_AuthV2PolicyState_Version", "[Version] >= 1");
        });
        state.HasKey(p => p.Slot);
        state.Property(p => p.Slot).ValueGeneratedNever();
        var audit = builder.Entity<AuthorizationAuditV2>();
        audit.ToTable("AuthV2AuditLogs");
        audit.HasKey(p => p.Id);
        audit.Property(p => p.ActorUserId).HasMaxLength(450).IsRequired();
        audit.Property(p => p.EntityKey).HasMaxLength(200).IsRequired();
        audit.Property(p => p.Reason).HasMaxLength(1000).IsRequired();
        audit.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        audit.HasIndex(p => new { p.CreatedAt, p.Id });
        var batch = builder.Entity<BackfillBatchV2>();
        batch.ToTable("AuthV2BackfillBatches", t => t.HasCheckConstraint("CK_AuthV2Backfill_Count", "[ItemCount] >= 0"));
        batch.HasKey(p => p.Id);
        batch.Property(p => p.SourceChecksum).HasMaxLength(64).IsRequired();
        batch.Property(p => p.MappingVersion).HasMaxLength(80).IsRequired();
        batch.Property(p => p.Status).HasMaxLength(40).IsRequired();
        batch.Property(p => p.ActorUserId).HasMaxLength(450).IsRequired();
        batch.Property(p => p.RowVersion).IsRowVersion();
        batch.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        var item = builder.Entity<BackfillItemV2>();
        item.ToTable("AuthV2BackfillItems");
        item.HasKey(p => p.Id);
        item.Property(p => p.ItemKey).HasMaxLength(200).IsRequired();
        item.Property(p => p.Status).HasMaxLength(40).IsRequired();
        item.HasOne<BackfillBatchV2>().WithMany().HasForeignKey(p => p.BatchId).OnDelete(DeleteBehavior.Restrict);
        item.HasIndex(p => new { p.BatchId, p.ItemKey }).IsUnique();
        item.HasIndex(p => new { p.BatchId, p.Status });
    }

    private static EntityTypeBuilder<T> Change<T>(ModelBuilder builder, string table) where T : AuthorizationChangeV2
    {
        var entity = builder.Entity<T>();
        entity.ToTable(table);
        entity.Property(p => p.ActorUserId).HasMaxLength(450).IsRequired();
        entity.Property(p => p.RowVersion).IsRowVersion();
        entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(p => p.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        return entity;
    }
}
