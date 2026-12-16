using System.Data;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Services;

public sealed partial class ApprovalWorkflowService
{
    internal async Task<bool> CanProvisionReviewerAsync(string userId, string requestType, int branchId, CancellationToken ct)
    {
        var state = await new EfAuthorizationStoreV2(db).LoadAsync(userId, ct);
        if (state is null || !state.Account.Active || state.Account.RoleCount != 1 || !state.Account.RoleActive ||
            !state.Account.EmployeeActive || state.Account.LockoutEnd > DateTimeOffset.UtcNow) return false;
        return state.Account.VerifiedSuperAdmin || state.Scope?.IsValid == true &&
            (requestType != ApprovalRequestTypes.WorkSchedule || state.Scope.Allows(new(BranchId: branchId)));
    }

    public Task<ApprovalWorkflow> SaveAsync(int branchId, int? employeeId, string requestType,
        ApprovalWorkflowSelection selection, string actorUserId, CancellationToken ct, int? departmentId = null) =>
        ConfigurationTransactionAsync(branchId, actorUserId,
            () => SaveConfigurationCoreAsync(branchId, employeeId, requestType, selection, actorUserId, ct, departmentId), ct);

    public async Task ResetAsync(int branchId, int employeeId, string requestType,
        string actorUserId, CancellationToken ct, int? departmentId = null) =>
        await ConfigurationTransactionAsync(branchId, actorUserId, async () =>
        {
            await ResetConfigurationCoreAsync(branchId, employeeId, requestType, actorUserId, ct, departmentId);
            return true;
        }, ct);

    private async Task<T> ConfigurationTransactionAsync<T>(int branchId, string actorUserId, Func<Task<T>> change, CancellationToken ct)
    {
        await using var owned = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        try
        {
            // Same lock as V2 administration, acquired before workflow locks or writes.
            if (db.Database.IsSqlServer())
                await db.Database.ExecuteSqlRawAsync("DECLARE @result int; EXEC @result=sys.sp_getapplock @Resource=N'AuthorizationV2.Configuration', @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=10000; IF @result<0 THROW 51081, 'Cannot serialize V2 configuration.', 1;", ct);
            permissions.InvalidateAuthorizationV2(actorUserId);
            if (!await permissions.AllowsAsync(actorUserId, "ApprovalWorkflows.Edit", new(BranchId: branchId), ct))
                throw new RequestRuleException("Bạn không có quyền sửa quy trình duyệt của chi nhánh này.");
            var result = await change();
            if (owned is not null) await owned.CommitAsync(ct);
            return result;
        }
        catch
        {
            if (owned is not null)
            {
                await owned.RollbackAsync(CancellationToken.None);
                db.ChangeTracker.Clear();
            }
            throw;
        }
    }

    private async Task SynchronizeReviewerAuthorizationAsync(string actorUserId, string requestType, int[] employeeIds, CancellationToken ct)
    {
        var configuration = new AuthorizationConfigurationV2(db, new(new RequestAuthorizationStoreV2(db)));
        var changedUsers = await configuration.SynchronizeWorkflowReviewersAsync(actorUserId, requestType, employeeIds, ct);
        foreach (var userId in changedUsers) permissions.InvalidateAuthorizationV2(userId);
    }
}
