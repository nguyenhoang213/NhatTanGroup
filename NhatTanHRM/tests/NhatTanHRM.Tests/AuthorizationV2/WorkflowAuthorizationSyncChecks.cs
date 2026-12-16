using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using NhatTanHRM.Controllers;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class WorkflowAuthorizationSyncChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        http.HttpContext.User = new(new ClaimsIdentity([new(ClaimTypes.NameIdentifier, "sync-super")], "RAM"));
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase("workflow-sync-" + Guid.NewGuid())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options, http);
        db.Roles.AddRange(new IdentityRole { Id = "super-role", Name = "SuperAdmin", NormalizedName = "SUPERADMIN" },
            new IdentityRole { Id = "review-role", Name = "Reviewer", NormalizedName = "REVIEWER" });
        db.Users.Add(new ApplicationUser { Id = "sync-super", UserName = "sync-super", isActive = true });
        db.UserRoles.Add(new() { UserId = "sync-super", RoleId = "super-role" });
        db.AuthV2SuperAdmin.Add(new() { Slot = 1, UserId = "sync-super" });
        db.AuthV2PolicyState.Add(new() { Slot = 1, Version = 10, ActorUserId = "sync-super" });
        db.Branches.AddRange(new Branch { BranchId = 1, BranchCode = "SYNC1", BranchName = "RAM 1" },
            new Branch { BranchId = 2, BranchCode = "SYNC2", BranchName = "RAM 2" });
        foreach (var id in new[] { 42, 43, 44 })
        {
            db.Employees.Add(new Employee { EmployeeID = id, EmployeeCode = "SYNC" + id, LastName = "Nhân viên", FirstName = id.ToString(), BranchID = 1, isActive = true });
            db.Users.Add(new ApplicationUser { Id = "sync-" + id, UserName = "sync-" + id, EmployeeID = id, isActive = true });
            db.UserRoles.Add(new() { UserId = "sync-" + id, RoleId = "review-role" });
            db.AuthV2UserScopes.Add(new() { UserId = "sync-" + id, Kind = DataScopeV2.All, ActorUserId = "sync-super" });
        }
        db.AuthV2Permissions.AddRange(PermissionCatalogV2.All.Select(p => new PermissionV2
        {
            Id = p.Id, Code = p.Code, CodeNormalized = p.Code.ToUpperInvariant(), Category = p.Category,
            ModuleCode = p.Code.Split('.')[0], ActionCode = p.Code.Split('.')[1], ActionType = p.ActionType, IsActive = true, DefaultEligible = true
        }));
        await db.SaveChangesAsync();
        var engine = new AuthorizationEngineV2(new RequestAuthorizationStoreV2(db));
        var permissions = new PermissionService(db, http, null!, engine);
        var workflow = new ApprovalWorkflowService(db, permissions);
        check("Reviewer initially has no inherited or direct review access", !await workflow.CanReviewAsync("sync-42", ApprovalRequestTypes.Find(ApprovalRequestTypes.Leave)!, default));
        var branch = new BranchController(db, workflow, permissions, new ConfigurationBuilder().Build())
        { ControllerContext = new ControllerContext { HttpContext = http.HttpContext } };
        var lookup = (JsonResult)await branch.SearchWorkflowApprovers(1, ApprovalRequestTypes.Leave, "SYNC42", default);
        var json = JsonSerializer.SerializeToElement(lookup.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        check("SuperAdmin can find an active reviewer before V2 rights are granted", json.GetArrayLength() == 1 && json[0].GetProperty("willGrantPermissions").GetBoolean());
        await workflow.SaveAsync(1, null, ApprovalRequestTypes.Leave, new([], [42]), "sync-super", default);
        check("Assigning a reviewer grants the required V2 review bundle", await workflow.CanReviewAsync("sync-42", ApprovalRequestTypes.Find(ApprovalRequestTypes.Leave)!, default));
        check("Grant synchronization invalidates the current request's prior denial", (await engine.CheckAsync("sync-42", "Leave.Approve")).Allowed);
        check("Automatic grants include view, approve, reject and evidence download", await db.AuthV2UserOverrides.CountAsync(o => o.UserId == "sync-42" && o.Effect == OverrideEffectV2.Allow) == 4);
        check("Grant synchronization records V2 audit and advances policy", await db.AuthV2AuditLogs.AnyAsync(a => a.EntityKey == "Overrides:sync-42") && (await db.AuthV2PolicyState.SingleAsync()).Version > 10);
        await workflow.SaveAsync(2, null, ApprovalRequestTypes.Leave, new([], [42]), "sync-super", default);
        await workflow.SaveAsync(1, null, ApprovalRequestTypes.Leave, new([], [43]), "sync-super", default);
        check("Removing one assignment keeps rights required by another branch", await workflow.CanReviewAsync("sync-42", ApprovalRequestTypes.Find(ApprovalRequestTypes.Leave)!, default));
        foreach (var code in new[] { "Leave.Approve", "Leave.Reject" })
            db.AuthV2RoleGrants.Add(new() { RoleId = "review-role", PermissionId = PermissionCatalogV2.Find(code)!.Id, ActorUserId = "sync-super" });
        await db.SaveChangesAsync();
        await workflow.SaveAsync(2, null, ApprovalRequestTypes.Leave, new([], [43]), "sync-super", default);
        check("Zero remaining assignments deny review even when the role still grants it", !(await engine.CheckAsync("sync-42", "Leave.Approve")).Allowed && !(await engine.CheckAsync("sync-42", "Leave.Reject")).Allowed);
        check("Revoking one user's review does not alter shared role grants", await db.AuthV2RoleGrants.CountAsync() == 2 && await workflow.CanReviewAsync("sync-43", ApprovalRequestTypes.Find(ApprovalRequestTypes.Leave)!, default));
        check("Only owned supporting grants are removed when review count reaches zero", await db.AuthV2UserOverrides.CountAsync(o => o.UserId == "sync-42") == 2);
        await workflow.SaveAsync(1, null, ApprovalRequestTypes.Overtime, new([], [43]), "sync-super", default);
        check("Multiple request types can grant rights within the same request", await workflow.CanReviewAsync("sync-43", ApprovalRequestTypes.Find(ApprovalRequestTypes.Overtime)!, default));
        await workflow.SaveAsync(1, 42, ApprovalRequestTypes.Leave, new([], [44]), "sync-super", default);
        await workflow.ResetAsync(1, 42, ApprovalRequestTypes.Leave, "sync-super", default);
        check("Resetting an employee override also revokes its last reviewer assignment", !(await engine.CheckAsync("sync-44", "Leave.Approve")).Allowed);
        await workflow.SaveAsync(1, null, ApprovalRequestTypes.Leave, new([], [42]), "sync-super", default);
        check("Assigning the same reviewer again replaces automatic Deny with Allow", (await engine.CheckAsync("sync-42", "Leave.Approve")).Allowed);
        var audits = await db.AuthV2AuditLogs.CountAsync();
        var invalid = false;
        try { await workflow.SaveAsync(1, null, ApprovalRequestTypes.Leave, new([42], [42]), "sync-super", default); }
        catch (RequestRuleException) { invalid = true; }
        check("Invalid duplicate assignments do not change V2 grants or audit", invalid && await db.AuthV2AuditLogs.CountAsync() == audits && await workflow.CanReviewAsync("sync-42", ApprovalRequestTypes.Find(ApprovalRequestTypes.Leave)!, default));
        db.AuthV2RoleGrants.Add(new() { RoleId = "review-role", PermissionId = PermissionCatalogV2.Find("ApprovalWorkflows.Edit")!.Id, ActorUserId = "sync-super" });
        await db.SaveChangesAsync();
        var versionBefore = (await db.AuthV2PolicyState.SingleAsync()).Version;
        var blocked = false;
        try { await workflow.SaveAsync(1, 44, ApprovalRequestTypes.ProfileChange, new([], [42]), "sync-43", default); }
        catch (RequestRuleException error) { blocked = error.Message.Contains("SuperAdmin"); }
        check("Workflow edit permission cannot bypass the fixed SuperAdmin V2 administration guard", blocked &&
            (await db.AuthV2PolicyState.SingleAsync()).Version == versionBefore && await db.AuthV2AuditLogs.CountAsync() == audits &&
            !await db.AuthV2UserOverrides.AnyAsync(o => o.UserId == "sync-42" && o.PermissionId == PermissionCatalogV2.Find("ProfileChanges.Approve")!.Id));
        check("Request type display order follows the requested business sequence", ApprovalRequestTypes.All.Select(type => type.Code).SequenceEqual([
            ApprovalRequestTypes.WorkSchedule, ApprovalRequestTypes.Leave, ApprovalRequestTypes.Overtime, ApprovalRequestTypes.AttendanceExplanation,
            ApprovalRequestTypes.ProfileChange, ApprovalRequestTypes.AttendanceClosing, ApprovalRequestTypes.Payroll]));
        check("Workflow authorization synchronization checks never open SQL", db.Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory");
    }
}
