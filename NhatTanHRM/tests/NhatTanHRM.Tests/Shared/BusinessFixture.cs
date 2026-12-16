using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Services;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Models.AuthorizationV2;

namespace NhatTanHRM.Tests.Shared;

internal sealed class BusinessFixture(string connection) : IAsyncDisposable
{
    public static readonly string[] Defaults = ["PersonalDashboard.View","PersonalProfile.View","PersonalProfile.RequestChange","PersonalProfileChanges.View","PersonalSchedule.View","PersonalAttendance.View","PersonalContracts.View","PersonalContracts.Download","PersonalLeave.View","PersonalLeave.Create","PersonalLeave.Cancel","PersonalLeave.Download","PersonalOvertime.View","PersonalOvertime.Create","PersonalOvertime.Cancel","PersonalOvertime.Download","PersonalAttendanceExplanation.View","PersonalAttendanceExplanation.Create","PersonalAttendanceExplanation.Cancel","PersonalAttendanceExplanation.Download","PersonalNotifications.View","PersonalNotifications.Edit","PersonalNotifications.Subscribe","PersonalWorkGroups.View","PersonalWorkGroups.Create","PersonalWorkGroups.Edit","PersonalWorkGroups.Delete","PersonalWorkTasks.View","PersonalWorkTasks.Create","PersonalWorkTasks.Delete","PersonalWorkTasks.Progress","PersonalWorkTasks.Checklist","PersonalWorkTasks.Comment","PersonalWorkTasks.Attach","PersonalWorkTasks.Download","PersonalWorkTasks.SubmitResult","PersonalWorkTasks.SavePreference"];
    public string Connection { get; } = connection;
    public string Database => new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(Connection).InitialCatalog;
    public string Root { get; } = Path.GetFullPath(Path.Combine("artifacts/authorization-v2-phase9/fixtures", Guid.NewGuid().ToString("N")));
    public int BranchA, BranchB, LeaveType;
    public Dictionary<string, int> People { get; } = new();
    public ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(Connection).Options, new HttpContextAccessor());
    public static async Task<BusinessFixture> CreateAsync(string connection)
    {
        IntegrationDatabase.RequireExistingIsolatedDatabase(new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connection).InitialCatalog);
        var fixture = new BusinessFixture(connection);
        Directory.CreateDirectory(fixture.Root);
        await using var db = fixture.Db();
        if (!await db.Database.CanConnectAsync() || await db.Users.AnyAsync()) throw new InvalidOperationException("Fixture requires an explicitly supplied, existing empty integration database; no database is created.");
        var a = new Branch { BranchCode = "P4-A", BranchName = "Synthetic branch A" };
        var b = new Branch { BranchCode = "P4-B", BranchName = "Synthetic branch B" };
        db.AddRange(a, b);
        var roles = new[] { "SuperAdmin", "Admin", "Reviewer", "Employee" };
        db.Roles.AddRange(roles.Select(r => new IdentityRole { Id = r, Name = r, NormalizedName = r.ToUpperInvariant() }));
        await db.SaveChangesAsync(); fixture.BranchA = a.BranchId; fixture.BranchB = b.BranchId;
        foreach (var name in new[] { "super", "manager", "first", "second", "owner", "outsider" })
        {
            Employee? employee = name == "super" ? null : new Employee { EmployeeCode = "P4-" + name,
                FirstName = name, LastName = "Synthetic", BranchID = name is "first" or "outsider" ? b.BranchId : a.BranchId };
            if (employee is not null) { db.Add(employee); await db.SaveChangesAsync(); fixture.People.Add(name, employee.EmployeeID); }
            db.Users.Add(new ApplicationUser { Id = name, UserName = name, NormalizedUserName = name.ToUpperInvariant(),
                EmployeeID = employee?.EmployeeID, isActive = true, SecurityStamp = "synthetic-fixture" });
            var role = name switch { "super" => "SuperAdmin", "manager" => "Admin", "first" or "second" => "Reviewer", _ => "Employee" };
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = name, RoleId = role });
        }
        var leave = new LeaveType { Code = "P4", Name = "Synthetic unpaid", Unit = RequestUnit.Day, IsActive = true };
        db.Add(leave); await db.SaveChangesAsync(); fixture.LeaveType = leave.Id;
        db.AuthV2SuperAdmin.Add(new() { UserId = "super" });
        db.AuthV2PolicyState.Add(new() { Version = 1, ActorUserId = "super", UpdatedAt = DateTimeOffset.UtcNow });
        foreach(var user in await db.Users.Where(u => u.Id != "super").Select(u => u.Id).ToArrayAsync())
            db.AuthV2UserScopes.Add(new() { UserId=user, Kind=user=="first" ? DataScopeV2.OwnBranch : DataScopeV2.All, ActorUserId="super", UpdatedAt=DateTimeOffset.UtcNow });
        foreach(var role in new[]{"Admin","Reviewer"})
            db.AuthV2RoleGrants.AddRange(PermissionCatalogV2.All.Select(p=>new RoleGrantV2 { RoleId=role,PermissionId=p.Id,ActorUserId="super",UpdatedAt=DateTimeOffset.UtcNow }));
        foreach(var code in Defaults)
            db.DefaultPermissions.Add(new() { PermissionId=PermissionCatalogV2.Find(code)!.Id,ActorUserId="super",UpdatedAt=DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        return fixture;
    }
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}

