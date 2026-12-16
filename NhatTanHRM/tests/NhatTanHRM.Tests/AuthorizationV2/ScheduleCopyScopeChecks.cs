using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Data;
using NhatTanHRM.Models;
using NhatTanHRM.Models.AuthorizationV2;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services.AuthorizationV2;
using NhatTanHRM.Services.AuthorizationV2.Endpoints;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class ScheduleCopyScopeChecks
{
    public static async Task RunAsync(Action<string, bool> check)
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase("schedule-copy-scope-" + Guid.NewGuid()).Options, new HttpContextAccessor());
        db.Employees.AddRange(new Employee { EmployeeID = 11, EmployeeCode = "RAM11", FirstName = "Inside", LastName = "RAM", BranchID = 7, DepartmentID = 9, isActive = true },
            new Employee { EmployeeID = 22, EmployeeCode = "RAM22", FirstName = "Outside", LastName = "RAM", BranchID = 8, DepartmentID = 9, isActive = true });
        await db.SaveChangesAsync();
        var actor = new AccountStateV2("actor", true, null, 1, true, false, 11, true, 7, 9);
        var catalog = PermissionCatalogV2.All.ToDictionary(p => p.Code, p => new PermissionStateV2(p.Code, p.Category, true, true, p.Dependencies));
        var grants = new HashSet<string> { "Schedules.View", "Schedules.Plan" };
        var resolver = new EndpointResourceResolverV2(db);
        var endpoint = EndpointRegistryV2.Find("WorkSchedule", "Plan", "POST")!;
        async Task<(EndpointResolutionV2 Rule, bool Allowed)> Resolve(ScheduleCommand command, DataScopeV2 scope)
        {
            var state = new AuthorizationStateV2(actor, new(scope, 11, 7, 9, new HashSet<int>()), catalog, grants, new HashSet<string>(), new Dictionary<string, OverrideEffectV2>(), 1);
            var rule = await resolver.ResolveAsync(endpoint, new Dictionary<string, object?> { ["command"] = command }, actor);
            var decision = await new EndpointAuthorizationEvaluatorV2(new(new Store(state))).EvaluateAsync("actor", rule, 1);
            return (rule, decision.Allowed == true);
        }
        ScheduleCommand Copy(string target, int branch = 0, int? person = null, int? source = null) => new() { Operation = "copy", CopyTarget = target, BranchId = branch, TargetEmployeeId = person, SourceEmployeeId = source };
        check("Schedule copy all accepts the zero branch sentinel for All scope", (await Resolve(Copy("all"), DataScopeV2.All)).Allowed);
        check("Schedule copy all does not broaden an OwnBranch account", !(await Resolve(Copy("all"), DataScopeV2.OwnBranch)).Allowed);
        check("Schedule copy person accepts no branch filter within OwnBranch", (await Resolve(Copy("person", person: 11), DataScopeV2.OwnBranch)).Allowed);
        check("Schedule copy person rejects a target in another branch", !(await Resolve(Copy("person", person: 22), DataScopeV2.OwnBranch)).Allowed);
        check("Schedule copy rejects an out-of-scope source even with an in-scope target", !(await Resolve(Copy("person", person: 11, source: 22), DataScopeV2.OwnBranch)).Allowed);
        check("Schedule copy branch permits the assigned branch", (await Resolve(Copy("branch", 7), DataScopeV2.OwnBranch)).Allowed);
        check("Schedule copy branch rejects another branch", !(await Resolve(Copy("branch", 8), DataScopeV2.OwnBranch)).Allowed);
        check("Schedule copy keeps the OwnDepartment endpoint boundary", !(await Resolve(Copy("person", person: 11), DataScopeV2.OwnDepartment)).Allowed);
        check("Schedule copy branch still rejects zero as a real branch", !(await Resolve(Copy("branch"), DataScopeV2.All)).Allowed);
        check("Schedule copy still rejects negative branch identifiers", !(await Resolve(Copy("all", -1), DataScopeV2.All)).Allowed);
    }
    private sealed class Store(AuthorizationStateV2 state) : IAuthorizationStoreV2
    { public Task<AuthorizationStateV2?> LoadAsync(string id, CancellationToken ct = default) => Task.FromResult<AuthorizationStateV2?>(state); }
}
