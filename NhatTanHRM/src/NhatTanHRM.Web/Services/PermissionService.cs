using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;

namespace NhatTanHRM.Services;

public sealed record PermissionResource(int? EmployeeId = null, int? BranchId = null, int? DepartmentId = null);
public sealed record EffectivePermission(string Code, string Module, string Name, PermissionScopeKind Scope,
    int? BranchId, int? DepartmentId, bool Allowed, string Source, string? RoleName);
public sealed record PermissionScopeSnapshot(bool Company, bool Self, IReadOnlySet<int> BranchIds,
    IReadOnlySet<int> DepartmentIds, bool DenyCompany, bool DenySelf, IReadOnlySet<int> DeniedBranchIds,
    IReadOnlySet<int> DeniedDepartmentIds)
{
    public AuthorizationV2.ScopeSnapshotV2? V2Scope { get; init; }
    public int? EmployeeId { get; init; }
    public int? OwnBranchId { get; init; }
    public int? OwnDepartmentId { get; init; }
    public bool SystemWorkObserver { get; init; }

    public bool Allows(int? employeeId, int? branchId, int? departmentId, int? targetEmployeeId = null)
    {
        return V2Scope?.Allows(new(targetEmployeeId, branchId, departmentId)) == true;
    }
}

// Compatibility facade for business callers; all decisions use the V2 engine.
public sealed partial class PermissionService
{
 private readonly ApplicationDbContext db;
 private readonly IHttpContextAccessor http;
 private readonly AuthorizationV2.AuthorizationEngineV2 engineV2;
 internal void InvalidateAuthorizationV2(string userId) => engineV2.Invalidate(userId);
 internal Task<bool> CanConfigureAuthorizationV2Async(string userId, CancellationToken ct) => engineV2.IsSuperAdminAsync(userId, ct);
 public PermissionService(ApplicationDbContext db, IHttpContextAccessor http, UserManager<ApplicationUser> users,
     AuthorizationV2.AuthorizationEngineV2? engineV2 = null)
 { this.db=db; this.http=http; this.engineV2=engineV2 ?? new(new AuthorizationV2.EfAuthorizationStoreV2(db)); _=users;  }
 public async Task<bool> AllowsAsync(string code, PermissionResource? resource=null, CancellationToken ct=default)
 { var id=http.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier); return id is not null && await AllowsAsync(id,code,resource,ct); }
 public async Task<bool> AllowsAsync(string userId,string code,PermissionResource? resource=null,CancellationToken ct=default)
 { var scope=await GetScopeAsync(userId,code,ct); return scope is not null && (resource is null || scope.Allows(scope.EmployeeId,resource.BranchId,resource.DepartmentId,resource.EmployeeId)); }
 public Task<PermissionScopeSnapshot?> GetScopeAsync(string userId,string code,CancellationToken ct=default) => GetV2ScopeAsync(userId,code,ct);
 public Task<IReadOnlyList<EffectivePermission>> GetEffectiveAsync(string userId,CancellationToken ct=default) => GetEffectiveV2Async(userId,ct);
}
