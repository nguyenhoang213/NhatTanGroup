using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Data;

public partial class ApplicationDbContext
{
    public DbSet<PermissionV2> AuthV2Permissions => Set<PermissionV2>();
    public DbSet<PermissionDependencyV2> AuthV2PermissionDependencies => Set<PermissionDependencyV2>();
    public DbSet<DefaultPermissionV2> DefaultPermissions => Set<DefaultPermissionV2>();
    public DbSet<RoleGrantV2> AuthV2RoleGrants => Set<RoleGrantV2>();
    public DbSet<UserOverrideV2> AuthV2UserOverrides => Set<UserOverrideV2>();
    public DbSet<UserScopeV2> AuthV2UserScopes => Set<UserScopeV2>();
    public DbSet<UserScopeBranchV2> AuthV2UserScopeBranches => Set<UserScopeBranchV2>();
    public DbSet<SuperAdminV2> AuthV2SuperAdmin => Set<SuperAdminV2>();
    public DbSet<PolicyStateV2> AuthV2PolicyState => Set<PolicyStateV2>();
    public DbSet<AuthorizationAuditV2> AuthV2AuditLogs => Set<AuthorizationAuditV2>();
    public DbSet<BackfillBatchV2> AuthV2BackfillBatches => Set<BackfillBatchV2>();
    public DbSet<BackfillItemV2> AuthV2BackfillItems => Set<BackfillItemV2>();
}
